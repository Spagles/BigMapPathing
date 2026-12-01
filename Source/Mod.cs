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
    public bool wildlifeLod = true;
    public int lodInterval = 4;
    public bool lodMoving = true;
    public bool profileMap = true;
    public bool profileStats = true;
    public bool profileDetail = false;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref fastReset, "fastReset", true);
        Scribe_Values.Look(ref writeStats, "writeStats", true);
        Scribe_Values.Look(ref profilePlants, "profilePlants", true);
        Scribe_Values.Look(ref profilePawns, "profilePawns", true);
        Scribe_Values.Look(ref fastListRemove, "fastListRemove", true);
        Scribe_Values.Look(ref fastSpawnedRemove, "fastSpawnedRemove", true);
        Scribe_Values.Look(ref fastSpawnedSearch, "fastSpawnedSearch", true);
        Scribe_Values.Look(ref wildlifeLod, "wildlifeLod", true);
        Scribe_Values.Look(ref lodInterval, "lodInterval", 4);
        Scribe_Values.Look(ref lodMoving, "lodMoving", true);
        Scribe_Values.Look(ref profileMap, "profileMap", true);
        Scribe_Values.Look(ref profileStats, "profileStats", true);
        Scribe_Values.Look(ref profileDetail, "profileDetail", false);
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
        try { MapProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Map profiler failed (fixes still active): {e}"); }
        try { StatProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Stat profiler failed (fixes still active): {e}"); }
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
        l.CheckboxLabeled("Wildlife LOD (idle off-screen wild animals update less often)", ref Settings.wildlifeLod,
            "Healthy, calm, still, off-screen wild animals get their full per-tick update once every N ticks. " +
            "On the other ticks their current job still runs exactly as vanilla; only movement, combat, health, effects and sounds are skipped (none of which apply to them). " +
            "Anything that happens to them makes them update normally again immediately. Needs, fleeing and other slower checks are not affected.");
        l.CheckboxLabeled("  Include walking animals (movement still updates every tick)", ref Settings.lodMoving);
        l.Label($"  Wildlife LOD interval: every {Settings.lodInterval} ticks");
        Settings.lodInterval = (int)System.Math.Round(l.Slider(Settings.lodInterval, 2f, 10f));
        l.CheckboxLabeled("Profile map systems (writes BigMapPathing/profile_map.csv, cheap)", ref Settings.profileMap);
        l.CheckboxLabeled("Profile stat lookups (writes BigMapPathing/profile_stats.csv, small overhead)", ref Settings.profileStats);
        l.CheckboxLabeled("Detailed profiling timers (restart required, slows the game while on)", ref Settings.profileDetail);
        l.CheckboxLabeled("Write stats to BigMapPathing/stats.csv every 5 seconds", ref Settings.writeStats);
        l.CheckboxLabeled("Profile plant ticks (writes BigMapPathing/profile_plants.csv, small overhead)", ref Settings.profilePlants);
        l.CheckboxLabeled("Profile pawn ticks (writes BigMapPathing/profile_pawns.csv, some overhead)", ref Settings.profilePawns);
        l.Gap();
        l.Label("Patch status: " + Patches.Status);
        l.Label("Plant profiler: " + PlantProfiler.Status);
        l.Label("Pawn profiler: " + PawnProfiler.Status);
        l.Label("Stats file: " + Stats.FilePath);
        l.Label($"Wildlife LOD: {WildlifeLod.LightTicks:N0} light ticks (still), {WildlifeLod.LightTicksMoving:N0} (walking), {WildlifeLod.FullTicks:N0} full ticks");
        l.Label($"Fast spawned-thing removals: {FastSpawnedRemove.FastRemovals:N0}");
        l.Label($"Fast removals: {FastListRemove.FastHits:N0}, index rebuilds: {FastListRemove.Rebuilds:N0}");
        l.Label($"Searches since launch: {Stats.LifetimeSearches:N0} (fast: {Stats.LifetimeFast:N0})");
        l.End();
    }
}
