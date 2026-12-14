using System;
using MelonLoader;
using MelonLoader.Utils;

[assembly: MelonInfo(typeof(AILimitReforge.ModMain), "AI Limit Reforge", "1.0.0", "CyrixJD115")]
[assembly: MelonGame("SenseGames", "AILIMIT")]

namespace AILimitReforge;

/// <summary>
/// Entry point. A collection of gameplay modules, each switched on and off on its own:
///   Settings.cs     - modules + the single config file UserData/AILimitReforge.toml
///   Options.cs      - module / option definitions (config keys, menu rows, help texts)
///   Backstab.cs     - "Always Backstab": Elden Ring style backstabs, never on bosses
///   BloodMoon.cs    - "Blood Moon": kills stay dead until the Blood Moon rises (+ Blood Moon Night)
///   MasterMode.cs   - "Master Mode": enemies regenerate when left alone
///   Challenge.cs    - "Death Penalty" and "Hardcore Lives"
///   Randomizer.cs   - "Enemy Randomizer": per-enemy damage / toughness rolls and Champions
///   Combat.cs       - the damage and max HP changes of those modules
///   SaveSlot.cs     - per-save data (UserData/AILimitReforge.state)
///   Notify.cs       - on-screen messages through the game's HUD banner
///   SettingsTab.cs  - native "Reforge" tab inside the game's Settings menu
///   Migration.cs    - takes over these features' settings from Difficulty Scaling 2.x
///   Trace.cs        - crash-safe diagnostics log (UserData/AILimitReforge.log)
/// Difficulty presets and multipliers are the separate Difficulty Scaling mod; both work together.
/// </summary>
public class ModMain : MelonMod
{
    private bool _updateFailed;
    private int _frames;
    private bool _noUpdate;

    public override void OnInitializeMelon()
    {
        Trace.Init(MelonEnvironment.UserDataDirectory);
        try
        {
            Migration.MoveStateFile(MelonEnvironment.UserDataDirectory);
            Settings.Load(MelonEnvironment.UserDataDirectory);
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"{Settings.LOG} Failed to load settings, every module stays off: {ex}");
            Trace.Write("settings load failed: " + ex);
        }
    }

    public override void OnLateInitializeMelon()
    {
        Patcher.Init(HarmonyInstance);
        Install("combat", Combat.Install);
        Install("backstab", Backstab.Install);
        Install("blood moon", () => BloodMoon.Install(MelonEnvironment.UserDataDirectory));
        Install("challenge", Challenge.Install);
        Install("settings tab", SettingsTab.Install);
        Patcher.Summary();
        _noUpdate = Settings.IsDisabled("update");
        Trace.Write("late init done");
    }

    private static void Install(string what, Action install)
    {
        Trace.Write("installing " + what);
        try { install(); }
        catch (Exception ex)
        {
            MelonLogger.Error($"{Settings.LOG} Failed to install {what}: {ex}");
            Trace.Write($"install {what} failed: {ex}");
        }
    }

    public override void OnUpdate()
    {
        if (_frames < 3) Trace.Write($"OnUpdate frame {_frames} begin");
        try
        {
            if (!_noUpdate)
            {
                Combat.FrameReset();
                Combat.Tick();
                BloodMoon.Tick();
                MasterMode.Tick();
                Challenge.Tick();
                Randomizer.Tick();
                Notify.Tick();
                SettingsTab.Tick();
            }
            Settings.Tick();
        }
        catch (Exception ex)
        {
            if (_updateFailed) return; // report once, keep the game running
            _updateFailed = true;
            MelonLogger.Error($"{Settings.LOG} Update error: {ex}");
            Trace.Write("update error: " + ex);
        }
        if (_frames < 3) Trace.Write($"OnUpdate frame {_frames++} end");
    }

    public override void OnApplicationQuit()
    {
        Settings.Flush();
        BloodMoon.Save();
    }
}
