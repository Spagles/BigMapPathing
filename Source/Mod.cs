using HarmonyLib;
using UnityEngine;
using Verse;

namespace BigMapPathing;

public class BigMapPathingSettings : ModSettings
{
    public bool fastReset = true;
    public bool writeStats = true;
    public bool profilePlants = true;
    public bool profilePawns = true;
    public bool fastListRemove = true;
    public bool fastSpawnedRemove = true;
    public bool fastSpawnedSearch = true;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref fastReset, "fastReset", true);
        Scribe_Values.Look(ref writeStats, "writeStats", true);
        Scribe_Values.Look(ref profilePlants, "profilePlants", true);
        Scribe_Values.Look(ref profilePawns, "profilePawns", true);
        Scribe_Values.Look(ref fastListRemove, "fastListRemove", true);
        Scribe_Values.Look(ref fastSpawnedRemove, "fastSpawnedRemove", true);
        Scribe_Values.Look(ref fastSpawnedSearch, "fastSpawnedSearch", true);
    }
}

public class BigMapPathingMod : Mod
{
    public static BigMapPathingSettings Settings = null!;

    public BigMapPathingMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<BigMapPathingSettings>();
        var harmony = new Harmony("gabri.bigmappathing");
        try { Patches.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Pathfinding patches failed: {e}"); }
        try { PlantProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Plant profiler failed (fixes still active): {e}"); }
        try { PawnProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Pawn profiler failed (fixes still active): {e}"); }
    }

    public override string SettingsCategory() => "Big Map Pathing";

    public override void DoSettingsWindowContents(Rect inRect)
    {
        var l = new Listing_Standard();
        l.Begin(inRect);
        l.CheckboxLabeled("Fast search reset (skip the full-map wipe before each path search)", ref Settings.fastReset,
            "Vanilla clears a node array the size of the whole map before every path search. " +
            "With this on, only the cells a search actually touches are reset. Paths are identical to vanilla. " +
            "Turn off to compare against vanilla.");
        l.CheckboxLabeled("Fast thing removal (instant removal from the map's big thing lists)", ref Settings.fastListRemove,
            "Vanilla searches lists of every thing / every plant on the map one by one whenever something is removed. " +
            "With this on, positions are indexed so removal is instant. Same result and order as vanilla. Turn off to compare.");
        l.CheckboxLabeled("Fast spawned-things search (faster removal from the map's list of every spawned thing)", ref Settings.fastSpawnedSearch,
            "Vanilla finds the thing with a slow generic equality search over every spawned thing on the map. " +
            "With this on, it uses a direct reference scan. Same result, same list order. Turn off to compare.");
        l.CheckboxLabeled("Write stats to BigMapPathing/stats.csv every 5 seconds", ref Settings.writeStats);
        l.CheckboxLabeled("Profile plant ticks (writes BigMapPathing/profile_plants.csv, small overhead)", ref Settings.profilePlants);
        l.CheckboxLabeled("Profile pawn ticks (writes BigMapPathing/profile_pawns.csv, some overhead)", ref Settings.profilePawns);
        l.Gap();
        l.Label("Patch status: " + Patches.Status);
        l.Label("Plant profiler: " + PlantProfiler.Status);
        l.Label("Pawn profiler: " + PawnProfiler.Status);
        l.Label("Stats file: " + Stats.FilePath);
        l.Label($"Fast spawned-thing removals: {FastSpawnedRemove.FastRemovals:N0}");
        l.Label($"Fast removals: {FastListRemove.FastHits:N0}, index rebuilds: {FastListRemove.Rebuilds:N0}");
        l.Label($"Searches since launch: {Stats.LifetimeSearches:N0} (fast: {Stats.LifetimeFast:N0})");
        l.End();
    }
}
