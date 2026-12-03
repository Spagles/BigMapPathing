using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace BigMapPathing;

/// <summary>
/// v0.15 turret / combat profile (scope "combat" → profile_combat.csv). Off by default: tick
/// "Profile turrets and combat" and restart, then play through a fight.
/// Roots: every turret's Tick (vanilla and modded turret classes). Inner: target searches, line-of-sight and
/// hit checks, so we can see what a turret spends its time on.
/// </summary>
public static class CombatProfiler
{
    public static Profiler.Scope? Scope;

    public static void Apply(Harmony h)
    {
        var s = Scope = Profiler.NewScope("combat", "profile_combat.csv", () => BigMapPathingMod.Settings.profileCombat);
        Profiler.AddRoot(h, s, "Building_TurretGun.Tick (vanilla turrets)", AccessTools.Method(typeof(Building_TurretGun), "Tick"));
        Type? ce = AccessTools.TypeByName("CombatExtended.Building_TurretGunCE");
        if (ce != null) Profiler.AddRoot(h, s, "Building_TurretGunCE.Tick", AccessTools.Method(ce, "Tick"));
        // Other turret classes from mods (anything deriving from Building_Turret with its own Tick)
        foreach (Type t in typeof(Building_Turret).AllSubclassesNonAbstract().OrderBy(t => t.FullName))
        {
            if (t == typeof(Building_TurretGun) || t == ce) continue;
            var m = t.GetMethod("Tick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
            if (m != null) Profiler.AddRoot(h, s, $"{t.Name}.Tick [{t.Assembly.GetName().Name}]", m);
        }
        void All(string type, string method, string? label = null) => Profiler.AddAll(h, s, 1, type, method, label ?? $"{type}.{method}");
        All("Building_TurretGun", "TryStartShootSomething");
        All("Building_TurretGun", "TryFindNewTarget");
        All("CombatExtended.Building_TurretGunCE", "TryStartShootSomething", "Building_TurretGunCE.TryStartShootSomething");
        All("CombatExtended.Building_TurretGunCE", "TryFindNewTarget", "Building_TurretGunCE.TryFindNewTarget");
        All("CombatExtended.Building_TurretGunCE", "TryOrderReload", "Building_TurretGunCE.TryOrderReload");
        All("CombatExtended.Building_TurretGunCE", "TryReloadViaAutoLoader", "Building_TurretGunCE.TryReloadViaAutoLoader");
        All("AttackTargetFinder", "BestShootTargetFromCurrentPosition");
        All("AttackTargetFinder", "BestAttackTarget");
        All("CombatExtended.NonSnapAttackTargetFinder", "BestShootTargetFromCurrentPosition", "NonSnapAttackTargetFinder.BestShootTargetFromCurrentPosition");
        All("AttackTargetsCache", "GetPotentialTargetsFor");
        All("Verb", "CanHitTarget");
        All("Verb", "TryFindShootLineFromTo");
        All("CombatExtended.Verb_LaunchProjectileCE", "CanHitTargetFrom", "Verb_LaunchProjectileCE.CanHitTargetFrom");
        All("CombatExtended.Verb_LaunchProjectileCE", "TryFindCEShootLineFromTo", "Verb_LaunchProjectileCE.TryFindCEShootLineFromTo");
        All("GenSight", "LineOfSight");
        All("GenSight", "LineOfSightToThing");
        All("VerbTracker", "VerbsTick");
        All("TurretTop", "TurretTopTick");
        Profiler.Finish(s);
    }
}
