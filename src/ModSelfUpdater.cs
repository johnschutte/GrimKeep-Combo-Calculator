using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GrimKeepComboCalculator;

/// <summary>
/// Downloads a newer release from GitHub, checks its SHA-256 checksum, and swaps
/// the mod DLL next to the running one. The running DLL cannot be overwritten,
/// so it is renamed to a backup file and the new DLL takes its place. The new
/// DLL loads on the next game start, and the backup is removed then.
/// </summary>
internal static class ModSelfUpdater
{
    internal const string DllEntryName = "BepInEx/plugins/GrimKeepComboCalculator.dll";
    private const string BackupSuffix = ".old";
    private const string IncomingSuffix = ".new";

    internal enum UpdateState
    {
        Idle = 0,
        Busy = 1,
        Done = 2,
        Failed = 3,
    }

    private static volatile int _state;
    private static volatile string _message = "";
    private static int _running;

    internal static UpdateState State
    {
        get { return (UpdateState)_state; }
    }

    internal static string Message
    {
        get { return _message; }
    }

    internal static string GetBackupPath(string targetPath)
    {
        return targetPath + BackupSuffix;
    }

    internal static string GetIncomingPath(string targetPath)
    {
        return targetPath + IncomingSuffix;
    }

    /// <summary>Removes leftover files from an earlier in-game update. Call at plugin load.</summary>
    internal static void Cleanup(string targetPath)
    {
        if (string.IsNullOrEmpty(targetPath))
        {
            return;
        }

        TryDelete(GetBackupPath(targetPath));
        TryDelete(GetIncomingPath(targetPath));
    }

    /// <summary>Starts the download, checksum check, and file swap on a background thread.</summary>
    internal static bool Start(string targetVersion, string targetPath, string zipUrl, string checksumUrl)
    {
        if (string.IsNullOrEmpty(targetVersion) || string.IsNullOrEmpty(targetPath) ||
            string.IsNullOrEmpty(zipUrl) || string.IsNullOrEmpty(checksumUrl))
        {
            _state = (int)UpdateState.Failed;
            _message = "The update information is incomplete.";
            return false;
        }

        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            return false;
        }

        _state = (int)UpdateState.Busy;
        _message = "Downloading update...";
        try
        {
            Task.Run(() => Run(targetVersion, targetPath, zipUrl, checksumUrl));
        }
        catch (Exception ex)
        {
            Finish(false, "Could not start the update (" + ex.GetType().Name + ").");
            return false;
        }

        return true;
    }

    private static void Run(string targetVersion, string targetPath, string zipUrl, string checksumUrl)
    {
        try
        {
            byte[] zipBytes = Download(zipUrl);
            string checksumText = Encoding.UTF8.GetString(Download(checksumUrl));
            if (!VerifyChecksum(zipBytes, checksumText))
            {
                Finish(false, "The downloaded update failed the checksum check.");
                return;
            }

            string error;
            byte[] newDll = ExtractDllFromZip(zipBytes, targetVersion, out error);
            if (newDll == null)
            {
                Finish(false, error);
                return;
            }

            if (!ApplyUpdate(targetPath, newDll, out error))
            {
                Finish(false, error);
                return;
            }

            Finish(true, $"Restart GrimKeep to finish updating to v{targetVersion}.");
        }
        catch (Exception ex)
        {
            ComboCalculatorPlugin.ModLog.LogDebug("In-game update error: " + ex);
            Finish(false, "The update failed (" + ex.GetType().Name + ").");
        }
    }

    private static void Finish(bool ok, string message)
    {
        _message = message;
        _state = (int)(ok ? UpdateState.Done : UpdateState.Failed);
        Interlocked.Exchange(ref _running, 0);
        try
        {
            if (ok)
            {
                ComboCalculatorPlugin.ModLog.LogInfo("In-game update: " + message);
            }
            else
            {
                ComboCalculatorPlugin.ModLog.LogInfo("In-game update failed: " + message);
            }
        }
        catch
        {
        }
    }

    private static byte[] Download(string url)
    {
        using (HttpClient client = new HttpClient())
        {
            client.Timeout = TimeSpan.FromSeconds(60);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "GrimKeepComboCalculator/" + ComboCalculatorPlugin.PluginVersion);
            return client.GetByteArrayAsync(url).GetAwaiter().GetResult();
        }
    }

    internal static bool VerifyChecksum(byte[] data, string checksumText)
    {
        if (data == null || data.Length == 0 || string.IsNullOrWhiteSpace(checksumText))
        {
            return false;
        }

        string[] parts = checksumText.Trim().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return false;
        }

        string expected = parts[0].ToLowerInvariant();
        if (expected.Length != 64)
        {
            return false;
        }

        foreach (char c in expected)
        {
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
            if (!hex)
            {
                return false;
            }
        }

        string actual;
        using (SHA256 sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(data);
            StringBuilder builder = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash)
            {
                builder.Append(b.ToString("x2"));
            }

            actual = builder.ToString();
        }

        return string.Equals(actual, expected, StringComparison.Ordinal);
    }

    internal static byte[] ExtractDllFromZip(byte[] zipBytes, string expectedVersion, out string error)
    {
        error = null;
        if (zipBytes == null || zipBytes.Length == 0)
        {
            error = "The downloaded update is empty.";
            return null;
        }

        try
        {
            using (MemoryStream stream = new MemoryStream(zipBytes))
            using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/').TrimStart('.', '/');
                    if (!string.Equals(name, DllEntryName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    using (Stream input = entry.Open())
                    using (MemoryStream output = new MemoryStream())
                    {
                        input.CopyTo(output);
                        byte[] dll = output.ToArray();
                        if (dll.Length == 0)
                        {
                            error = "The mod file in the update is empty.";
                            return null;
                        }

                        string actualVersion = ReadFileVersion(dll);
                        if (!VersionMatches(actualVersion, expectedVersion))
                        {
                            error = $"The update file is not version v{expectedVersion}.";
                            return null;
                        }

                        return dll;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            error = "Could not read the downloaded update (" + ex.GetType().Name + ").";
            return null;
        }

        error = "The downloaded update does not contain the mod file.";
        return null;
    }

    private static bool VersionMatches(string fileVersion, string expectedVersion)
    {
        if (string.IsNullOrEmpty(fileVersion) || string.IsNullOrEmpty(expectedVersion))
        {
            return false;
        }

        return string.Equals(fileVersion, expectedVersion, StringComparison.OrdinalIgnoreCase) ||
            fileVersion.StartsWith(expectedVersion + ".", StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadFileVersion(byte[] dll)
    {
        string tempFile = Path.Combine(Path.GetTempPath(), "GrimKeepComboCalculator-" + Guid.NewGuid().ToString("N") + ".dll");
        try
        {
            File.WriteAllBytes(tempFile, dll);
            FileVersionInfo info = FileVersionInfo.GetVersionInfo(tempFile);
            return info != null ? info.FileVersion : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            TryDelete(tempFile);
        }
    }

    /// <summary>
    /// Puts the new DLL in place of the target DLL. The old DLL is renamed to
    /// targetPath + ".old" first, because Windows does not let a running game
    /// overwrite its loaded DLL, but it does let a loaded DLL be renamed. If the
    /// new file cannot be put in place, the old file is renamed back.
    /// </summary>
    internal static bool ApplyUpdate(string targetPath, byte[] newDll, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(targetPath) || newDll == null || newDll.Length == 0)
        {
            error = "There is no update file to install.";
            return false;
        }

        string incoming = GetIncomingPath(targetPath);
        string backup = GetBackupPath(targetPath);

        try
        {
            File.WriteAllBytes(incoming, newDll);
        }
        catch (Exception ex)
        {
            TryDelete(incoming);
            error = "Could not write the new mod file. Check that the game folder can be written to (" + ex.GetType().Name + ").";
            return false;
        }

        bool movedOld = false;
        if (File.Exists(targetPath))
        {
            try
            {
                TryDelete(backup);
                File.Move(targetPath, backup);
                movedOld = true;
            }
            catch (Exception ex)
            {
                TryDelete(incoming);
                error = "Could not replace the mod file. Close GrimKeep, or check the folder permissions, and try again (" + ex.GetType().Name + ").";
                return false;
            }
        }

        try
        {
            File.Move(incoming, targetPath);
        }
        catch (Exception ex)
        {
            if (movedOld)
            {
                try
                {
                    if (!File.Exists(targetPath))
                    {
                        File.Move(backup, targetPath);
                    }
                }
                catch
                {
                }
            }

            TryDelete(incoming);
            error = "Could not put the new mod file in place. The old file was kept (" + ex.GetType().Name + ").";
            return false;
        }

        return true;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}
