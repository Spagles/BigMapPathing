using HarmonyLib;
using UnityEngine;
using Verse;

namespace BigMapPathing;

public class BigMapPathingSettings : ModSettings
{
    public bool fastReset = true;
    public bool writeStats = true;
    public bool profilePlants = true;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref fastReset, "fastReset", true);
        Scribe_Values.Look(ref writeStats, "writeStats", true);
        Scribe_Values.Look(ref profilePlants, "profilePlants", true);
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
        catch (System.Exception e) { PlantProfiler.Status = "FAILED"; Log.Error($"[BigMapPathing] Plant profiler failed (pathfinding fix still active): {e}"); }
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
        l.CheckboxLabeled("Write stats to BigMapPathing/stats.csv every 5 seconds", ref Settings.writeStats);
        l.CheckboxLabeled("Profile plant ticks (writes BigMapPathing/plants.csv, small overhead)", ref Settings.profilePlants);
        l.Gap();
        l.Label("Patch status: " + Patches.Status);
        l.Label("Plant profiler: " + PlantProfiler.Status);
        l.Label("Stats file: " + Stats.FilePath);
        l.Label($"Searches since launch: {Stats.LifetimeSearches:N0} (fast: {Stats.LifetimeFast:N0})");
        l.End();
    }
}
