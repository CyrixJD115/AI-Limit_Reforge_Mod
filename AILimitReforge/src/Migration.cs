using System;
using System.IO;
using System.Linq;
using MelonLoader;

namespace AILimitReforge;

/// <summary>
/// Up to 2.x these features were part of Difficulty Scaling. On the first launch of Reforge
/// their settings and per-save data are taken over from it:
///  - module switches and options from UserData/DifficultyScaling.toml (or the copy
///    Difficulty Scaling 3 keeps as DifficultyScaling.v2.toml before it drops them);
///  - Blood Moon kill lists, lives and death counts: DifficultyScaling.state is renamed
///    AILimitReforge.state.
/// </summary>
internal static class Migration
{
    private static readonly string[] Sections =
        { "modules", "backstab", "blood_moon", "master_mode", "death_penalty", "hardcore", "randomizer" };

    public static bool ImportFromDifficultyScaling(string userDataDir)
    {
        foreach (var name in new[] { "DifficultyScaling.toml", "DifficultyScaling.v2.toml" })
        {
            var path = Path.Combine(userDataDir, name);
            if (!File.Exists(path)) continue;
            try
            {
                var all = TomlConfig.ParseAll(path);
                bool hasModules = TomlConfig.Section(all, "modules").Keys.Any(k => Settings.Modules.Any(m => m.Key.Equals(k, StringComparison.OrdinalIgnoreCase)))
                                  || Sections.Skip(1).Any(s => TomlConfig.Section(all, s).Count > 0);
                if (!hasModules) continue;
                Settings.ReadModules(all);
                var root = TomlConfig.Section(all, "");
                Settings.Notifications = TomlConfig.GetBool(root, "notifications", true);
                MelonLogger.Msg($"{Settings.LOG} Took over {Settings.Describe()} from {name}");
                return true;
            }
            catch (Exception ex)
            {
                MelonLogger.Warning($"{Settings.LOG} Could not read {name} ({ex.Message})");
            }
        }
        return false;
    }

    /// <summary>Per-save data (kill lists, lives) moves with the features.</summary>
    public static void MoveStateFile(string userDataDir)
    {
        try
        {
            var ours = Path.Combine(userDataDir, "AILimitReforge.state");
            var old = Path.Combine(userDataDir, "DifficultyScaling.state");
            if (File.Exists(ours) || !File.Exists(old)) return;
            File.Move(old, ours);
            MelonLogger.Msg($"{Settings.LOG} Moved DifficultyScaling.state to AILimitReforge.state (Blood Moon kills, lives)");
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"{Settings.LOG} Could not take over DifficultyScaling.state ({ex.Message})");
        }
    }
}
