using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MelonLoader;

namespace AILimitReforge;

/// <summary>
/// All runtime settings, stored in ONE file: UserData/AILimitReforge.toml.
/// Every feature is a <see cref="Module"/>: an on/off switch in [modules] plus its options
/// in its own section. Everything is editable by hand or from the in-game
/// Settings &gt; Reforge tab, and in-game changes are written back (debounced, atomic).
/// </summary>
public static class Settings
{
    public const string LOG = "[Reforge]";
    public const string FileName = "AILimitReforge.toml";

    public static string ConfigPath { get; private set; }

    public static bool Debug;
    public static bool Notifications = true;
    public static bool SettingsTabEnabled = true;

    // ------------------------------------------------------------------ modules

    public static readonly Module BackstabModule = new("always_backstab", "Always Backstab", false,
        "Elden Ring style backstabs: get behind any normal enemy and press attack to backstab it, " +
        "even after it has noticed you. Bosses and mini-bosses can never be backstabbed.")
        { Section = "backstab" };
    public static readonly BoolOpt BackstabElites = BackstabModule.Add(new BoolOpt("elites", "Include Elite Enemies", true,
        "Elite enemies (stronger named variants) can be backstabbed as well. Bosses never can."));
    public static readonly BoolOpt BackstabAnyEnemy = BackstabModule.Add(new BoolOpt("any_enemy", "Ignore No-Backstab Flag", true,
        "Also enemies the game normally never lets you backstab, as long as they have a backstab animation. " +
        "Off = only enemies the game allows, but at any time."));
    public static readonly BoolOpt BackstabForce = BackstabModule.Add(new BoolOpt("force_all", "Large Enemies (Experimental)", false,
        "Experimental: also large enemies and enemies without a backstab animation. Animations may look wrong."));
    public static readonly FloatOpt BackstabRange = BackstabModule.Add(new FloatOpt("range", "Backstab Range", 2.5f, 1f, 5f, 0.25f,
        v => FloatOpt.Num(v, " m"), "How close behind the enemy you must be, in metres. The game's own value is about 2 m."));
    public static readonly FloatOpt BackstabAngle = BackstabModule.Add(new FloatOpt("angle", "Backstab Angle", 40f, 10f, 90f, 5f,
        v => FloatOpt.Num(v, "°"), "How far from straight behind the enemy you may stand, in degrees."));

    public static readonly Module BloodMoonModule = new("blood_moon", "Blood Moon", false,
        "Enemies you kill stay dead when you rest or die, until the Blood Moon rises after a set amount of play time " +
        "and brings every fallen enemy back. Bosses are not affected. The kill list is kept per save slot.");
    public static readonly FloatOpt BloodMoonInterval = BloodMoonModule.Add(new FloatOpt("interval_minutes", "Blood Moon Interval", 60f, 10f, 240f, 5f,
        v => FloatOpt.Num(v, " min"), "Minutes of play time (menus and loading excluded) between two Blood Moons."));
    public static readonly FloatOpt BloodMoonNight = BloodMoonModule.Add(new FloatOpt("night_minutes", "Blood Moon Night", 5f, 0f, 30f, 1f,
        v => v <= 0.0001f ? "Off" : FloatOpt.Num(v, " min"), "Minutes of play after the Blood Moon rises during which enemies hit harder. Off = no empowered night."));
    public static readonly FloatOpt BloodMoonFury = BloodMoonModule.Add(new FloatOpt("night_damage", "Night Enemy Damage", 0.25f, 0f, 1f, 0.05f,
        v => "+" + FloatOpt.Pct(v), "Extra damage enemies deal during a Blood Moon Night, on top of everything else."));

    public static readonly Module MasterModeModule = new("master_mode", "Master Mode", false,
        "Enemies slowly regenerate health when they have not been hit for a few seconds, like Master Mode in " +
        "Breath of the Wild. Keep up the pressure or lose your progress.");
    public static readonly FloatOpt RegenDelay = MasterModeModule.Add(new FloatOpt("delay_seconds", "Regen Delay", 6f, 1f, 30f, 1f,
        v => FloatOpt.Num(v, " s"), "Seconds an enemy must go without being hit before it starts to heal."));
    public static readonly FloatOpt RegenRate = MasterModeModule.Add(new FloatOpt("regen_percent", "Regen Speed", 0.02f, 0.005f, 0.1f, 0.005f,
        v => (v * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "% / s", "Share of its max HP an enemy heals per second while regenerating."));
    public static readonly BoolOpt RegenBosses = MasterModeModule.Add(new BoolOpt("bosses", "Bosses Regenerate", false,
        "Bosses and mini-bosses regenerate too. Very hard."));

    public static readonly Module DeathPenaltyModule = new("death_penalty", "Death Penalty", false,
        "Dying costs more: extra crystals, a share of your max HP until you rest at a save point, " +
        "and (with Blood Moon on) the next Blood Moon comes sooner.");
    public static readonly FloatOpt PenaltyCrystals = DeathPenaltyModule.Add(new FloatOpt("crystal_loss", "Extra Crystal Loss", 0.25f, 0f, 1f, 0.05f,
        v => v <= 0.0001f ? "Off" : FloatOpt.Pct(v), "Share of the crystals you carry that is lost on death, on top of what the game itself takes."));
    public static readonly FloatOpt PenaltyMaxHp = DeathPenaltyModule.Add(new FloatOpt("max_hp_loss", "Max HP Loss per Death", 0.1f, 0f, 0.25f, 0.05f,
        v => v <= 0.0001f ? "Off" : "-" + FloatOpt.Pct(v), "Every death lowers your max HP by this much (down to half). Resting at a save point restores it."));
    public static readonly FloatOpt PenaltyMoon = DeathPenaltyModule.Add(new FloatOpt("blood_moon_minutes", "Blood Moon Closer", 5f, 0f, 30f, 1f,
        v => v <= 0.0001f ? "Off" : "-" + FloatOpt.Num(v, " min"), "With the Blood Moon module on, every death brings the next Blood Moon this many minutes closer."));

    public static readonly Module HardcoreModule = new("hardcore", "Hardcore Lives", false,
        "Each save has a limited number of lives. When the last one is lost the run is over and you return to the " +
        "title screen; the save then stays locked while this module is on. Nothing is deleted: raise Lives or turn " +
        "the module off to continue.");
    public static readonly FloatOpt Lives = HardcoreModule.Add(new FloatOpt("lives", "Lives", 3f, 1f, 20f, 1f,
        v => FloatOpt.Num(v, ""), "How many deaths a save can take. The run ends on the last one."));
    public static readonly BoolOpt BossLives = HardcoreModule.Add(new BoolOpt("boss_lives", "Bosses Grant a Life", true,
        "Defeating a boss or mini-boss gives back one lost life."));

    public static readonly Module RandomizerModule = new("randomizer", "Enemy Randomizer", false,
        "Every enemy rolls its own damage and toughness, so no two fights are the same. Some become Champions: much " +
        "stronger, announced with a message. Enemies roll again when they respawn.");
    public static readonly FloatOpt RandVariation = RandomizerModule.Add(new FloatOpt("variation", "Stat Variation", 0.25f, 0f, 0.5f, 0.05f,
        v => v <= 0.0001f ? "Off" : "±" + FloatOpt.Pct(v), "How far an enemy's damage and toughness may differ from normal, either way."));
    public static readonly FloatOpt ChampionChance = RandomizerModule.Add(new FloatOpt("champion_chance", "Champion Chance", 0.1f, 0f, 0.5f, 0.05f,
        v => v <= 0.0001f ? "Off" : FloatOpt.Pct(v), "Chance that an enemy is a Champion."));
    public static readonly FloatOpt ChampionPower = RandomizerModule.Add(new FloatOpt("champion_power", "Champion Strength", 0.5f, 0.25f, 2f, 0.25f,
        v => "+" + FloatOpt.Pct(v), "Extra damage and toughness of a Champion."));
    public static readonly BoolOpt RandBosses = RandomizerModule.Add(new BoolOpt("bosses", "Randomize Bosses", false,
        "Bosses and mini-bosses roll too (they never become Champions)."));

    public static readonly List<Module> Modules = new()
        { BackstabModule, BloodMoonModule, MasterModeModule, DeathPenaltyModule, HardcoreModule, RandomizerModule };

    public static bool BackstabEnabled => BackstabModule.Enabled;

    /// <summary>
    /// Troubleshooting only (not written unless present): [advanced] disable = "token,token".
    /// A hook whose label contains a token is skipped; "*" skips all hooks, "update" the per-frame work.
    /// </summary>
    public static string[] DisabledTokens = Array.Empty<string>();
    public static bool IsDisabled(string label) =>
        DisabledTokens.Any(t => t == "*" || label.Contains(t, StringComparison.OrdinalIgnoreCase));

    private static List<string> _advanced = new();

    /// <summary>Raised after any value changes (from the menu or a reload).</summary>
    public static event Action Changed;
    /// <summary>Raised after the file was (re)read; every displayed value may differ.</summary>
    public static event Action Reloaded;

    private static bool _dirty;
    private static float _dirtyAt = -1f;

    // ------------------------------------------------------------------ load

    public static void Load(string userDataDir)
    {
        ConfigPath = Path.Combine(userDataDir, FileName);
        if (File.Exists(ConfigPath)) { Reload(); return; }

        // First launch: take over the feature settings Difficulty Scaling 2.x kept in its own file.
        Debug = false; Notifications = true; SettingsTabEnabled = true;
        foreach (var m in Modules) { m.Enabled.Reset(); m.ResetOptions(); }
        if (Migration.ImportFromDifficultyScaling(userDataDir))
            MelonLogger.Msg($"{LOG} Imported your module settings from Difficulty Scaling 2.x");
        else
            MelonLogger.Msg($"{LOG} Creating {ConfigPath}");
        Write();
        Reload();
    }

    /// <summary>Read module switches and options from a parsed file (ours, or Difficulty Scaling 2.x's).</summary>
    public static void ReadModules(Dictionary<string, Dictionary<string, string>> all)
    {
        var mods = TomlConfig.Section(all, "modules");
        foreach (var m in Modules)
        {
            var sec = TomlConfig.Section(all, m.Section);
            m.Enabled.Read(mods);
            // Difficulty Scaling 2.0 pre-release files kept the switch inside the module's own section.
            if (!mods.ContainsKey(m.Key) && sec.ContainsKey("enabled")) m.Enabled.Value = TomlConfig.GetBool(sec, "enabled", m.Enabled.Default);
            foreach (var o in m.Options) o.Read(sec);
        }
    }

    public static void Reload()
    {
        var all = TomlConfig.ParseAll(ConfigPath);
        var root = TomlConfig.Section(all, "");
        Debug = TomlConfig.GetBool(root, "debug", false);
        Notifications = TomlConfig.GetBool(root, "notifications", true);
        ReadModules(all);

        SettingsTabEnabled = TomlConfig.GetBool(TomlConfig.Section(all, "ui"), "settings_tab", true);
        _advanced = TomlConfig.RawSection(ConfigPath, "advanced");
        DisabledTokens = TomlConfig.GetString(TomlConfig.Section(all, "advanced"), "disable", "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (DisabledTokens.Length > 0) MelonLogger.Warning($"{LOG} Troubleshooting: disabled = {string.Join(", ", DisabledTokens)}");

        Changed?.Invoke();
        Reloaded?.Invoke();

        MelonLogger.Msg($"{LOG} Config: {ConfigPath}");
        MelonLogger.Msg($"{LOG} Modules: {Describe()}");
    }

    public static string Describe() => string.Join(", ", Modules.Select(m => m.Name + (m.Enabled ? " on" : " off")));

    // ------------------------------------------------------------------ mutate

    public static void Set(BoolOpt o, bool v)
    {
        if (o.Value == v) return;
        o.Value = v;
        MelonLogger.Msg($"{LOG} {o.Label} -> {(v ? "on" : "off")}");
        MarkDirty();
    }

    public static void Set(FloatOpt o, float v)
    {
        if (Math.Abs(o.Value - v) < 1e-5f) return;
        o.Value = v;
        if (Debug) MelonLogger.Msg($"{LOG} {o.Label} -> {o.Format(v)}");
        MarkDirty();
    }
    public static void SetDebug(bool value) { Debug = value; MarkDirty(); }
    public static void SetNotifications(bool value) { Notifications = value; MarkDirty(); }

    /// <summary>Reset a module page: its options back to defaults (the on/off switch is kept).</summary>
    public static void ResetModule(Module m) { m.ResetOptions(); MarkDirty(); }

    public static void MarkDirty()
    {
        _dirty = true;
        _dirtyAt = UnityEngine.Time.realtimeSinceStartup;
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ save

    /// <summary>Called every frame; writes pending changes once edits settle.</summary>
    public static void Tick()
    {
        if (!_dirty) { WatchFile(); return; }
        if (UnityEngine.Time.realtimeSinceStartup - _dirtyAt < 0.75f) return;
        Flush();
    }

    public static void Flush()
    {
        if (!_dirty) return;
        _dirty = false;
        try
        {
            Write();
            if (Debug) MelonLogger.Msg($"{LOG} Saved {ConfigPath}");
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"{LOG} Failed to save settings: {ex.Message}");
        }
    }

    private static DateTime _knownWrite;
    private static float _nextWatch;

    /// <summary>Pick up hand edits to the file while the game is running.</summary>
    private static void WatchFile()
    {
        float now = UnityEngine.Time.realtimeSinceStartup;
        if (now < _nextWatch || ConfigPath == null) return;
        _nextWatch = now + 2f;
        try
        {
            var t = File.GetLastWriteTimeUtc(ConfigPath);
            if (_knownWrite == default) { _knownWrite = t; return; }
            if (t == _knownWrite) return;
            _knownWrite = t;
            MelonLogger.Msg($"{LOG} {FileName} changed on disk, reloading");
            Reload();
        }
        catch { }
    }

    private static void Write()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# AI Limit Reforge");
        sb.AppendLine("# Edit this file, or change everything in-game: Settings > Reforge.");
        sb.AppendLine("# Changes made in-game are saved here automatically.");
        sb.AppendLine();
        sb.AppendLine("# Verbose logging in the MelonLoader console");
        sb.AppendLine($"debug = {TomlConfig.B(Debug)}");
        sb.AppendLine("# On-screen messages (e.g. \"The Blood Moon rises\")");
        sb.AppendLine($"notifications = {TomlConfig.B(Notifications)}");
        sb.AppendLine();
        sb.AppendLine("# Switch whole features on or off. Each one's options are in its own section below.");
        sb.AppendLine("[modules]");
        foreach (var m in Modules) Line(sb, $"{m.Key} = {TomlConfig.B(m.Enabled)}", m.Name);
        sb.AppendLine();
        foreach (var m in Modules)
        {
            if (m.Options.Count == 0) continue;
            sb.AppendLine($"# {m.Name}");
            sb.AppendLine($"[{m.Section}]");
            foreach (var o in m.Options) o.AppendToml(sb);
            sb.AppendLine();
        }
        sb.AppendLine("[ui]");
        Line(sb, $"settings_tab = {TomlConfig.B(SettingsTabEnabled)}", "Reforge tab in the game's Settings menu");
        if (_advanced.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("[advanced]");
            foreach (var l in _advanced) sb.AppendLine(l);
        }
        TomlConfig.WriteAtomic(ConfigPath, sb.ToString());
        try { _knownWrite = File.GetLastWriteTimeUtc(ConfigPath); } catch { }
    }

    private static void Line(StringBuilder sb, string kv, string comment) => sb.AppendLine(kv.PadRight(40) + "# " + comment);
}
