using System;
using System.Reflection;
using Il2Cpp;
using MelonLoader;

namespace AILimitReforge;

/// <summary>
/// The damage changes of Reforge's modules: Enemy Randomizer rolls, the Blood Moon Night
/// and the Death Penalty max HP loss.
///
/// Hits are scaled the way Difficulty Scaling does it, by multiplying BaseGetHit.DamageRate
/// for the duration of the hit, so the game's own lethal/knockdown check sees the final
/// number. Both mods may scale the same hit: Difficulty Scaling's prefix runs first and its
/// postfix last (Harmony priorities), so each restores exactly the value it found.
/// </summary>
internal static class Combat
{
    private static int _playerHitDepth, _monsterHitDepth;
    // >0 while player backstab / execution / status damage is being applied to a monster.
    private static int _monsterScaleDepth;

    private static BaseGetHit _scaledHit;
    private static float _scaledHitOriginalRate, _scaledHitRate;

    public struct HitState
    {
        public byte Side;      // 0 none, 1 player, 2 monster
        public bool Scaled;
        public float Original;
    }

    public static void Install()
    {
        // --- hit pipeline ---------------------------------------------------------------
        var hitPost = Patcher.Hook(nameof(HitPostfix));
        foreach (var m in Patcher.Find(typeof(BaseGetHit), m => m.Name is "GetHit" or "CommomGethit" or "BaseGetHitThroughShield" or "SpecialGetHit" or "SpecialGetHitByDefinedAttacker"))
            Patcher.Patch($"BaseGetHit.{m.Name}", m, HitPrefixFor(m), hitPost);
        Type[] all;
        try { all = typeof(BaseGetHit).Assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { all = e.Types; }
        foreach (var t in all)
        {
            if (t == null || t == typeof(BaseGetHit)) continue;
            try { if (!typeof(BaseGetHit).IsAssignableFrom(t)) continue; } catch { continue; }
            foreach (var m in Patcher.Find(t, m => m.Name is "GetHit" or "SpecialGetHit" or "SpecialGetHitByDefinedAttacker"))
                Patcher.Patch($"{t.Name}.{m.Name}", m, HitPrefixFor(m), hitPost);
        }

        // --- player damage to monsters outside the hit pipeline (Randomizer toughness) ---
        var dt = new[] { typeof(float), typeof(ActorDefine.DeadType), typeof(bool), typeof(bool), typeof(bool) };
        Patcher.Patch("Monster.DecreaseHp", typeof(Monster).GetMethod("DecreaseHp", dt), Patcher.Hook(nameof(MonsterDecreaseHpPrefix)));
        var mPre = Patcher.Hook(nameof(MonsterScalePrefix));
        var mPost = Patcher.Hook(nameof(MonsterScalePostfix));
        int extra = 0;
        foreach (var t in all)
        {
            if (t == null) continue;
            bool isGroup;
            try { isGroup = typeof(MonsterActionGroupParent).IsAssignableFrom(t); } catch { continue; }
            if (!isGroup) continue;
            foreach (var m in Patcher.Find(t, m => m.Name is "ChangeBeBackStabHpHP" or "ChangeBeExecutedHP"))
                if (Patcher.Patch($"{t.Name}.{m.Name}", m, mPre, mPost)) extra++;
            foreach (var m in Patcher.FindLambdas(t, "PlayerExcuteAction"))
                if (Patcher.Patch($"{t.Name} execute", m, mPre, mPost)) extra++;
        }
        foreach (var t in new[] { typeof(BuffPoison), typeof(BuffPuncture), typeof(BuffInfect) })
            foreach (var m in Patcher.Find(t, m => m.Name is "OnFixedRefresh" or "OnEnter"))
                if (Patcher.Patch($"{t.Name}.{m.Name}", m, mPre, mPost)) extra++;
        if (Settings.Debug) MelonLogger.Msg($"{Settings.LOG} {extra} backstab/execute/status damage hooks");

        // --- max HP (Death Penalty) -----------------------------------------------------------
        Patcher.Patch("Player.GetHpMaxAttribute",
            typeof(Player).GetMethod("GetHpMaxAttribute", Type.EmptyTypes), postfix: Patcher.Hook(nameof(HpMaxPostfix)));
        var pDef = Patcher.Hook(nameof(PlayerDefensePostfix));
        Patcher.Patch("Player.GetDefenseInfo", typeof(Player).GetMethod("GetDefenseInfo", new[] { typeof(bool) }), postfix: pDef);
        var rogue = typeof(PlayerRogueLike).GetMethod("GetDefenseInfo", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new[] { typeof(bool) }, null);
        Patcher.Patch("PlayerRogueLike.GetDefenseInfo", rogue, postfix: pDef, required: false);
    }

    // ------------------------------------------------------------------ hit pipeline

    /// <summary>
    /// The prefix variant that can see the attacker: GetHit gets it as an IActor, CommomGethit and
    /// SpecialGetHitByDefinedAttacker as a Transform (first parameter in all of them).
    /// </summary>
    private static MethodInfo HitPrefixFor(MethodInfo m)
    {
        var p = m.GetParameters();
        if (p.Length > 0 && p[0].ParameterType == typeof(IActor)) return Patcher.Hook(nameof(HitPrefixActor));
        if (p.Length > 0 && p[0].ParameterType == typeof(UnityEngine.Transform)) return Patcher.Hook(nameof(HitPrefixTransform));
        return Patcher.Hook(nameof(HitPrefix));
    }

    private static void HitPrefixActor(BaseGetHit __instance, IActor __0, out HitState __state) =>
        HitCore(__instance, __0, null, out __state);

    private static void HitPrefixTransform(BaseGetHit __instance, UnityEngine.Transform __0, out HitState __state) =>
        HitCore(__instance, null, __0, out __state);

    private static void HitPrefix(BaseGetHit __instance, out HitState __state) =>
        HitCore(__instance, null, null, out __state);

    private static bool Active => Settings.RandomizerModule.Enabled || BloodMoon.NightActive;

    private static void HitCore(BaseGetHit __instance, IActor attacker, UnityEngine.Transform attackerTransform, out HitState __state)
    {
        __state = default;
        if (!Active && _playerHitDepth == 0 && _monsterHitDepth == 0) return;
        try
        {
            var owner = __instance?.GetOwner();
            if (owner == null) return;
            if (owner.TryCast<Player>() != null) __state.Side = 1;
            else if (owner.TryCast<Monster>() != null) __state.Side = 2;
            else return;

            int depth = __state.Side == 1 ? _playerHitDepth++ : _monsterHitDepth++;
            if (depth != 0) return; // nested call (GetHit -> CommomGethit); already scaled

            float mult = 1f;
            if (__state.Side == 1)
            {
                mult *= BloodMoon.EnemyDamageBoost;
                if (Settings.RandomizerModule.Enabled)
                {
                    var mon = Randomizer.FromActor(attacker) ?? Randomizer.FromTransform(attackerTransform);
                    if (mon != null && mon.TryCast<Player>() == null) mult *= Randomizer.DamageOf(mon);
                }
            }
            else if (Settings.RandomizerModule.Enabled) mult *= Randomizer.TakenBy(owner.TryCast<Monster>());
            if (Math.Abs(mult - 1f) < 0.0001f) return;

            __state.Original = __instance.DamageRate;
            __state.Scaled = true;
            __instance.DamageRate = __state.Original * mult;
            _scaledHit = __instance;
            _scaledHitOriginalRate = __state.Original;
            _scaledHitRate = __instance.DamageRate;
            if (Settings.Debug)
                MelonLogger.Msg($"{Settings.LOG} hit on {(__state.Side == 1 ? "player" : "monster")}: DamageRate {__state.Original} -> {__instance.DamageRate}");
        }
        catch (Exception ex)
        {
            if (Settings.Debug) MelonLogger.Warning($"{Settings.LOG} HitPrefix: {ex.Message}");
        }
    }

    private static void HitPostfix(BaseGetHit __instance, HitState __state)
    {
        if (__state.Side == 1) _playerHitDepth = Math.Max(0, _playerHitDepth - 1);
        else if (__state.Side == 2) _monsterHitDepth = Math.Max(0, _monsterHitDepth - 1);
        if (!__state.Scaled) return;
        try { __instance.DamageRate = __state.Original; } catch { }
        if (_scaledHit != null && __instance != null && _scaledHit.Pointer == __instance.Pointer) _scaledHit = null;
    }

    /// <summary>Safety net, called once per frame: no hit can still be in flight here.</summary>
    public static void FrameReset()
    {
        if (_playerHitDepth == 0 && _monsterHitDepth == 0 && _monsterScaleDepth == 0 && _scaledHit == null) return;
        if (_scaledHit != null)
        {
            // Only undo our own change: Difficulty Scaling may already have restored the base value.
            try { if (Math.Abs(_scaledHit.DamageRate - _scaledHitRate) < 1e-6f) _scaledHit.DamageRate = _scaledHitOriginalRate; } catch { }
            _scaledHit = null;
        }
        if (Settings.Debug) MelonLogger.Warning($"{Settings.LOG} Recovered unbalanced hit state ({_playerHitDepth}/{_monsterHitDepth}/{_monsterScaleDepth})");
        _playerHitDepth = _monsterHitDepth = _monsterScaleDepth = 0;
    }

    private static void MonsterScalePrefix() => _monsterScaleDepth++;
    private static void MonsterScalePostfix() => _monsterScaleDepth = Math.Max(0, _monsterScaleDepth - 1);

    private static void MonsterDecreaseHpPrefix(Monster __instance, ref float value)
    {
        // Only damage that comes from the player outside a hit (backstabs, executions, status ticks).
        if (_monsterScaleDepth <= 0 || _monsterHitDepth > 0 || !Settings.RandomizerModule.Enabled) return;
        float mult = Randomizer.TakenBy(__instance);
        if (Math.Abs(mult - 1f) < 0.0001f) return;
        if (Settings.Debug) MelonLogger.Msg($"{Settings.LOG} monster damage {value} -> {value * mult} (backstab/execute)");
        value *= mult;
    }

    // ------------------------------------------------------------------ max HP

    private static void HpMaxPostfix(ref float __result) => __result *= Challenge.HpFactor;

    private static void PlayerDefensePostfix(ref DefenseInfo __result) => __result.MaxHp *= Challenge.HpFactor;

    // ------------------------------------------------------------------ live max HP

    private static float _appliedHp = float.NaN;
    private static float _hpChangedAt = -1f;

    /// <summary>Re-applies the max HP once the Death Penalty factor changes (keeps the same share of the bar).</summary>
    public static void Tick()
    {
        float mult = Challenge.HpFactor;
        if (float.IsNaN(_appliedHp)) { _appliedHp = mult; return; }
        if (Math.Abs(mult - _appliedHp) < 0.0001f) { _hpChangedAt = -1f; return; }

        float now = UnityEngine.Time.realtimeSinceStartup;
        if (_hpChangedAt < 0f) { _hpChangedAt = now; return; }
        if (now - _hpChangedAt < 0.35f) return;
        _hpChangedAt = -1f;

        try
        {
            var player = ProcedureMonoSingleton<LocalPlayerController>.Instance?.MainActor;
            if (player == null) { _appliedHp = mult; return; }

            float hp = player.GetHp();
            if (hp <= 0f) { _hpChangedAt = now; return; } // dead: recalculate once the player is back up
            float oldMax = player.GetHPMax();
            player.CalculateAllAttr();
            float newMax = player.GetHPMax();
            _appliedHp = mult;
            if (oldMax <= 0f || newMax <= 0f) return;

            float target = Math.Clamp(hp / oldMax * newMax, 1f, newMax);
            float delta = target - player.GetHp();
            if (delta > 0.5f) player.IncreaseHp(delta);
            else if (delta < -0.5f) DecreaseUnscaled(player, -delta);

            if (Settings.Debug) MelonLogger.Msg($"{Settings.LOG} max HP {oldMax:0} -> {newMax:0}, HP {hp:0} -> {player.GetHp():0}");
        }
        catch (Exception ex)
        {
            _appliedHp = mult;
            if (Settings.Debug) MelonLogger.Warning($"{Settings.LOG} HP refresh failed: {ex.Message}");
        }
    }

    private static MethodInfo _dsUnscaled;
    private static bool _dsLooked;

    /// <summary>
    /// Lower HP without Difficulty Scaling treating it as enemy damage (it scales direct HP loss
    /// outside hits): run it inside its Scaling.Unscaled when that mod is loaded.
    /// </summary>
    private static void DecreaseUnscaled(Player player, float amount)
    {
        Action a = () => player.DecreaseHp(amount, ActorDefine.DeadType.PlayDeadAnimation, false, false, false);
        if (!_dsLooked)
        {
            _dsLooked = true;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    if (asm.GetName().Name == "DifficultyScaling")
                        _dsUnscaled = asm.GetType("DifficultyScaling.Scaling")?.GetMethod("Unscaled", BindingFlags.Public | BindingFlags.Static);
            }
            catch { }
        }
        if (_dsUnscaled != null)
        {
            try { _dsUnscaled.Invoke(null, new object[] { a }); return; } catch { }
        }
        a();
    }
}
