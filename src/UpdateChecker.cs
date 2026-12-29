using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace GrimKeepComboCalculator;

/// <summary>
/// Checks the latest GitHub release of this mod without blocking the game.
/// The check runs on a background thread and never throws into the game.
/// </summary>
internal static class UpdateChecker
{
    internal const string ReleasePageUrl = "https://github.com/johnschutte/GrimKeep-Combo-Calculator/releases/latest";
    private const string ReleaseApiUrl = "https://api.github.com/repos/johnschutte/GrimKeep-Combo-Calculator/releases/latest";

    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(30);

    private static readonly object Gate = new object();
    private static DateTime _nextCheckUtc = DateTime.MaxValue;
    private static volatile string _latestVersion;
    private static volatile string _status;
    private static int _checkRunning;

    /// <summary>Enables periodic checks. The first check starts on the first Poll call.</summary>
    internal static void Start()
    {
        lock (Gate)
        {
            _nextCheckUtc = DateTime.UtcNow;
        }
    }

    /// <summary>Starts a background check when one is due. Call this from the main thread.</summary>
    internal static void Poll()
    {
        lock (Gate)
        {
            if (DateTime.UtcNow < _nextCheckUtc)
            {
                return;
            }

            // Block another start until this check ends.
            _nextCheckUtc = DateTime.MaxValue;
        }

        if (Interlocked.CompareExchange(ref _checkRunning, 1, 0) != 0)
        {
            return;
        }

        Task.Run(() =>
        {
            bool ok = false;
            try
            {
                ok = RunCheck();
                if (!ok)
                {
                    _status = "error:the GitHub release has an unexpected format";
                }
            }
            catch (Exception ex)
            {
                _status = "error:" + ex.GetType().Name;
            }
            finally
            {
                lock (Gate)
                {
                    _nextCheckUtc = DateTime.UtcNow + (ok ? CheckInterval : RetryInterval);
                }

                Interlocked.Exchange(ref _checkRunning, 0);
            }
        });
    }

    /// <summary>
    /// Last check result: "ok:&lt;version&gt;", "error:&lt;reason&gt;", or null before the first check ends.
    /// </summary>
    internal static string GetStatus()
    {
        return _status;
    }

    /// <summary>True when the latest known GitHub release is newer than this build.</summary>
    internal static bool IsUpdateAvailable(out string latestVersion)
    {
        latestVersion = _latestVersion;
        if (string.IsNullOrEmpty(latestVersion))
        {
            return false;
        }

        Version current;
        Version latest;
        if (!TryParseVersion(ComboCalculatorPlugin.PluginVersion, out current) || !TryParseVersion(latestVersion, out latest))
        {
            return false;
        }

        return latest > current;
    }

    private static bool RunCheck()
    {
        using (HttpClient client = new HttpClient())
        {
            client.Timeout = TimeSpan.FromSeconds(8);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "GrimKeepComboCalculator/" + ComboCalculatorPlugin.PluginVersion);
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");

            string json = client.GetStringAsync(ReleaseApiUrl).GetAwaiter().GetResult();
            string tag = ExtractTagName(json);
            Version latest;
            if (!TryParseVersion(tag, out latest))
            {
                return false;
            }

            _latestVersion = latest.ToString();
            _status = "ok:" + latest.ToString();
            return true;
        }
    }

    private static string ExtractTagName(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        int key = json.IndexOf("\"tag_name\"", StringComparison.Ordinal);
        if (key < 0)
        {
            return null;
        }

        int colon = json.IndexOf(':', key + 10);
        if (colon < 0)
        {
            return null;
        }

        int open = json.IndexOf('"', colon + 1);
        if (open < 0)
        {
            return null;
        }

        int close = json.IndexOf('"', open + 1);
        if (close < 0)
        {
            return null;
        }

        return json.Substring(open + 1, close - open - 1);
    }

    private static bool TryParseVersion(string text, out Version version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string clean = text.Trim();
        if (clean.StartsWith("v", StringComparison.OrdinalIgnoreCase))
        {
            clean = clean.Substring(1);
        }

        Version parsed;
        if (!Version.TryParse(clean, out parsed))
        {
            return false;
        }

        version = new Version(
            Math.Max(parsed.Major, 0),
            Math.Max(parsed.Minor, 0),
            Math.Max(parsed.Build, 0));
        return true;
    }
}
