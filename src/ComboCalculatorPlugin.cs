using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace GrimKeepComboCalculator;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class ComboCalculatorPlugin : BasePlugin
{
    public const string PluginGuid = "grimkeep.combocalculator";
    public const string PluginName = "GrimKeep Combo Calculator";
    public const string PluginVersion = "1.10.3";

    internal static ManualLogSource ModLog { get; private set; }
    internal static ConfigFile ModConfig { get; private set; }
    internal static ConfigEntry<bool> ShowOverlay { get; private set; }
    internal static ConfigEntry<float> SavedX { get; private set; }
    internal static ConfigEntry<float> SavedY { get; private set; }
    internal static ConfigEntry<float> SavedWidth { get; private set; }
    internal static ConfigEntry<float> SavedHeight { get; private set; }
    internal static string PluginPath { get; private set; }

    public override void Load()
    {
        ModLog = Log;
        ModConfig = Config;

        ShowOverlay = Config.Bind(
            "General",
            "Enabled",
            true,
            "Show the live attack and defense overlay during your combat turn.");

        SavedX = Config.Bind(
            "General",
            "PanelX",
            -1f,
            "Saved overlay X position in screen pixels. -1 picks a default position.");

        SavedY = Config.Bind(
            "General",
            "PanelY",
            -1f,
            "Saved overlay Y position in screen pixels. -1 picks a default position.");

        SavedWidth = Config.Bind(
            "General",
            "PanelWidth",
            -1f,
            "Saved overlay width before screen scaling. -1 uses the default width. Drag the bottom-right corner to resize.");

        SavedHeight = Config.Bind(
            "General",
            "PanelHeight",
            -1f,
            "Saved overlay minimum height before screen scaling. -1 grows to fit the content. Drag the bottom-right corner to resize.");

        PluginPath = ResolvePluginPath();
        ModSelfUpdater.Cleanup(PluginPath);
        Log.LogInfo($"Plugin file: {PluginPath ?? "(unknown)"}");

        AddComponent<OverlayBehaviour>();
        UpdateChecker.Start();
        Log.LogInfo($"{PluginName} v{PluginVersion} loaded. Overlay reads live combat values and triggered item bonuses.");
    }

    private static string ResolvePluginPath()
    {
        try
        {
            string location = typeof(ComboCalculatorPlugin).Assembly.Location;
            if (!string.IsNullOrEmpty(location))
            {
                return location;
            }
        }
        catch
        {
        }

        return null;
    }

    internal static void SavePanelLayout(float x, float y, float width, float height)
    {
        SavedX.Value = (float)System.Math.Round(x);
        SavedY.Value = (float)System.Math.Round(y);
        SavedWidth.Value = (float)System.Math.Round(width);
        SavedHeight.Value = (float)System.Math.Round(height);
        if (ModConfig != null)
        {
            ModConfig.Save();
        }
    }
}
