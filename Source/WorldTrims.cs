using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace BigMapPathing;

/// <summary>
/// v0.8 world-shrinking options and new ideas (all in settings):
///  - Wildlife population (%): scales the wild animal target the spawner aims for (it grows with map area).
///    Optional "remove excess now" button.
///  - Wild plant density (%): scales the wild plant density the regrowth system aims for.
///    Optional gradual thinning of existing wild plants down to the new target.
///  - Old corpse cleanup: wild animal corpses older than N days, off-screen, outside the home area
///    and not reserved by anyone are removed.
///  - Deep wildlife LOD: off-screen wild animals run their slower update (needs, mood, job expiry,
///    think checks) every N ticks instead of 15. These updates take a "delta", so rates stay the same.
/// </summary>
public static class WorldTrims
{
    // ---------------- Wildlife population ----------------
    public static void DesiredAnimalWeight_Postfix(ref float __result)
    {
        int pct = BigMapPathingMod.Settings.wildlifePct;
        if (pct < 100) __result *= pct / 100f;
    }

    private static float Weight(WildAnimalSpawner s, string prop) =>
        (float)(AccessTools.PropertyGetter(typeof(WildAnimalSpawner), prop).Invoke(s, null) ?? 0f);

    /// <summary>Removes off-screen wild animals farthest from the colony until the ecosystem is at its target.</summary>
    public static int RemoveExcessWildlife(Map map)
    {
        var spawner = map.wildAnimalSpawner;
        float desired = Weight(spawner, "DesiredTotalAnimalWeight");
        float current = Weight(spawner, "CurrentTotalAnimalWeight");
        if (current <= desired) return 0;

        var colony = map.mapPawns.FreeColonistsSpawned.Select(p => p.Position).ToList();
        float Dist(Pawn p) => colony.Count == 0 ? 0f : colony.Min(c => (float)(c - p.Position).LengthHorizontalSquared);

        var candidates = map.mapPawns.AllPawnsSpawned
            .Where(p => p.Faction == null && p.RaceProps.Animal && !p.Dead && !p.InMentalState && !WildlifeLod.IsOnScreen(p)
                        && !Find.Selector.IsSelected(p) && !map.reservationManager.IsReservedByAnyoneOf(p, Faction.OfPlayer)
                        && !map.designationManager.HasMapDesignationOn(p))
            .OrderByDescending(Dist)
            .ToList();
        int removed = 0;
        foreach (var p in candidates)
        {
            if (current <= desired) break;
            current -= p.kindDef.ecoSystemWeight;
            p.Destroy(DestroyMode.Vanish);
            removed++;
        }
        return removed;
    }

    // ---------------- Wild plant density ----------------
    public static void PlantDensity_Postfix(ref float __result)
    {
        int pct = BigMapPathingMod.Settings.plantPct;
        if (pct < 100) __result *= pct / 100f;
    }

    private sealed class ThinState { public int cursor; public int lastCheckTick = -99999; public bool active; }
    private static readonly Dictionary<int, ThinState> thin = new();
    public static long PlantsThinned;
    public static string ThinStatus = "idle";

    private static bool IsWildPlant(Plant p, Map map)
    {
        if (p.sown) return false;
        if (map.zoneManager.ZoneAt(p.Position) is Zone_Growing) return false;
        if (map.areaManager.Home[p.Position]) return false;
        return true;
    }

    /// <summary>Called once per map tick. Removes a few wild plants per tick while the map is above its plant target.</summary>
    private static void ThinTick(Map map)
    {
        var s = BigMapPathingMod.Settings;
        if (!s.thinExistingPlants || s.plantPct >= 100) return;
        if (!thin.TryGetValue(map.uniqueID, out var st)) thin[map.uniqueID] = st = new ThinState();

        int now = Find.TickManager.TicksGame;
        if (now - st.lastCheckTick >= 600)
        {
            st.lastCheckTick = now;
            float desired = map.wildPlantSpawner.CurrentWholeMapNumDesiredPlants;
            int have = map.listerThings.ThingsInGroup(ThingRequestGroup.Plant).Count;
            st.active = desired > 0 && have > desired * 1.05f;
            ThinStatus = st.active ? $"thinning: {have:N0} plants, target ~{desired:N0}" : $"at target: {have:N0} plants, target ~{desired:N0}";
        }
        if (!st.active) return;

        float removeChance = 1f - s.plantPct / 100f;
        int area = map.Area;
        int removed = 0, budget = s.thinPerTick;
        for (int i = 0; i < 400 && removed < budget; i++)
        {
            if (st.cursor >= area) st.cursor = 0;
            IntVec3 c = map.cellsInRandomOrder.Get(st.cursor++);
            Plant? plant = c.GetPlant(map);
            if (plant == null || !IsWildPlant(plant, map) || WildlifeLod.IsOnScreen(map, c)) continue;
            if (map.reservationManager.IsReservedByAnyoneOf(plant, Faction.OfPlayer) || map.designationManager.HasMapDesignationOn(plant)) continue;
            if (!Rand.Chance(removeChance)) continue;
            plant.Destroy(DestroyMode.Vanish);
            removed++;
        }
        PlantsThinned += removed;
    }

    // ---------------- Old corpse cleanup ----------------
    public static long CorpsesRemoved;

    private static void CorpseTick(Map map)
    {
        int days = BigMapPathingMod.Settings.corpseCleanupDays;
        if (days <= 0) return;
        if ((Find.TickManager.TicksGame + map.uniqueID) % 2500 != 0) return;
        int minAge = days * GenDate.TicksPerDay;
        var corpses = map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse);
        var doomed = new List<Thing>();
        for (int i = 0; i < corpses.Count; i++)
        {
            if (corpses[i] is not Corpse corpse || !corpse.Spawned) continue;
            Pawn inner = corpse.InnerPawn;
            if (inner == null || !inner.RaceProps.Animal || inner.Faction != null) continue;
            if (corpse.Age < minAge) continue;
            if (map.areaManager.Home[corpse.Position] || WildlifeLod.IsOnScreen(map, corpse.Position)) continue;
            if (map.reservationManager.IsReservedByAnyoneOf(corpse, Faction.OfPlayer) || map.designationManager.HasMapDesignationOn(corpse)) continue;
            if (corpse.holdingOwner != null && corpse.ParentHolder is not Map) continue;
            doomed.Add(corpse);
        }
        foreach (var t in doomed) t.Destroy(DestroyMode.Vanish);
        CorpsesRemoved += doomed.Count;
    }

    public static void MapPostTick_Postfix(Map __instance)
    {
        try { ThinTick(__instance); }
        catch (Exception e) { Log.ErrorOnce($"[BigMapPathing] Plant thinning failed: {e}", 77140301); }
        try { CorpseTick(__instance); }
        catch (Exception e) { Log.ErrorOnce($"[BigMapPathing] Corpse cleanup failed: {e}", 77140302); }
    }

    // ---------------- Deep wildlife LOD (slower TickInterval off-screen) ----------------
    private static bool DeepEligible(Pawn p)
    {
        if (!p.Spawned || p.InMentalState || p.Downed) return false;
        var s = BigMapPathingMod.Settings;
        var f = p.Faction;
        if (f == null)
        {
            if (!p.RaceProps.Animal) return false;
        }
        else if (f.IsPlayer)
        {
            // Colony animals (opt-in). Never colonists, mechs or anything drafted.
            if (!s.deepColonyAnimals || !p.RaceProps.Animal || p.Drafted) return false;
        }
        else
        {
            // Visitors, traders, allied/neutral factions (opt-in). Never anyone hostile to the player.
            if (!s.deepOthers || f.HostileTo(Faction.OfPlayer) || p.IsPrisoner || p.HostFaction != null) return false;
        }
        return !WildlifeLod.IsOnScreen(p);
    }

    // Pawn.UpdateRateTicks (animals: 15) decides how often TickInterval runs; MaxTickIntervalRate caps it (15).
    public static void UpdateRate_Postfix(Pawn __instance, ref int __result)
    {
        int deep = BigMapPathingMod.Settings.deepWildInterval;
        if (deep > __result && DeepEligible(__instance)) __result = deep;
    }

    public static void MaxRate_Postfix(Thing __instance, ref int __result)
    {
        int deep = BigMapPathingMod.Settings.deepWildInterval;
        if (deep > __result && __instance is Pawn p && DeepEligible(p)) __result = deep;
    }
}
