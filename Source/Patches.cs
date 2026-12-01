using System;
using System.Collections.Generic;
using System.Diagnostics;
using HarmonyLib;
using Verse;

namespace BigMapPathing;

public static class Patches
{
    public static string Status = "not applied";

    private static AccessTools.FieldRef<PathFinder, List<PathRequest>>? tmpCurrentWorkRef;

    public static void Apply(Harmony harmony)
    {
        var ok = new List<string>();
        var failed = new List<string>();

        void Try(string label, Action patch)
        {
            try { patch(); ok.Add(label); }
            catch (Exception e) { failed.Add(label); Log.Error($"[BigMapPathing] Failed to patch {label}: {e}"); }
        }

        Try("PathFinderJob.Execute", () => harmony.Patch(
            AccessTools.Method(typeof(PathFinderJob), nameof(PathFinderJob.Execute)),
            prefix: new HarmonyMethod(typeof(Patches), nameof(Execute_Prefix)),
            postfix: new HarmonyMethod(typeof(Patches), nameof(Execute_Postfix))));

        Try("PathFinder.PathFinderTick", () => harmony.Patch(
            AccessTools.Method(typeof(PathFinder), nameof(PathFinder.PathFinderTick)),
            prefix: new HarmonyMethod(typeof(Patches), nameof(Tick_Prefix)),
            postfix: new HarmonyMethod(typeof(Patches), nameof(Tick_Postfix))));

        Try("PathFinder.ScheduleBatchedPathJobs", () =>
        {
            tmpCurrentWorkRef = AccessTools.FieldRefAccess<PathFinder, List<PathRequest>>("tmpCurrentWork");
            harmony.Patch(AccessTools.Method(typeof(PathFinder), "ScheduleBatchedPathJobs"),
                prefix: new HarmonyMethod(typeof(Patches), nameof(Schedule_Prefix)));
        });

        Try("PathFinder.ScheduleGridJob", () => harmony.Patch(
            AccessTools.Method(typeof(PathFinder), "ScheduleGridJob"),
            prefix: new HarmonyMethod(typeof(Patches), nameof(GridJob_Prefix))));

        Try("PathFinderMapData.GatherData", () => harmony.Patch(
            AccessTools.Method(typeof(PathFinderMapData), nameof(PathFinderMapData.GatherData)),
            prefix: new HarmonyMethod(typeof(Patches), nameof(Gather_Prefix)),
            postfix: new HarmonyMethod(typeof(Patches), nameof(Gather_Postfix))));

        Try("ListerThings.RemoveSwap", () => harmony.Patch(
            AccessTools.Method(typeof(ListerThings), "RemoveSwap"),
            prefix: new HarmonyMethod(typeof(FastListRemove), nameof(FastListRemove.Prefix))));

        Try("ThingOwner<Thing>.Remove", () =>
        {
            FastSpawnedRemove.Init();
            harmony.Patch(
                AccessTools.Method(typeof(ThingOwner<Thing>), "Remove", new[] { typeof(Thing) }),
                prefix: new HarmonyMethod(typeof(FastSpawnedRemove), nameof(FastSpawnedRemove.Prefix)) { priority = Priority.Low });
        });

        Try("Pawn.Tick (wildlife LOD)", () =>
        {
            WildlifeLod.Init();
            harmony.Patch(AccessTools.Method(typeof(Pawn), "Tick"),
                prefix: new HarmonyMethod(typeof(WildlifeLod), nameof(WildlifeLod.Prefix)) { priority = 1000 });
        });

        Status = failed.Count == 0 ? $"all {ok.Count} patches OK" : $"{ok.Count} OK, FAILED: {string.Join(", ", failed)}";
        Log.Message($"[BigMapPathing] v0.6.0 loaded. {Status}. Fast reset: {BigMapPathingMod.Settings.fastReset}. Fast list removal: {BigMapPathingMod.Settings.fastListRemove}. Fast spawned search: {BigMapPathingMod.Settings.fastSpawnedSearch}. Wildlife LOD: {BigMapPathingMod.Settings.wildlifeLod} (every {BigMapPathingMod.Settings.lodInterval}). Stats: {Stats.FilePath}");
    }

    // Runs on job worker threads.
    public static bool Execute_Prefix(ref PathFinderJob __instance, out long __state)
    {
        __state = Stopwatch.GetTimestamp();
        if (!BigMapPathingMod.Settings.fastReset)
        {
            return true; // run vanilla, still timed by the postfix
        }
        int expanded = FastSearch.Execute(ref __instance);
        Stats.AddExpanded(expanded);
        return false;
    }

    public static void Execute_Postfix(ref PathFinderJob __instance, long __state)
    {
        long elapsed = Stopwatch.GetTimestamp() - __state;
        Stats.AddSearch(elapsed, __instance.path.Length, BigMapPathingMod.Settings.fastReset);
    }

    // Main thread.
    public static void Tick_Prefix(out long __state) => __state = Stopwatch.GetTimestamp();

    public static void Tick_Postfix(long __state)
    {
        Stats.AddMainThread(Stopwatch.GetTimestamp() - __state);
        Stats.MaybeFlush();
    }

    public static void Schedule_Prefix(PathFinder __instance)
    {
        if (tmpCurrentWorkRef != null)
        {
            Stats.AddRequests(tmpCurrentWorkRef(__instance).Count);
        }
    }

    public static void GridJob_Prefix() => Stats.AddGridJob();

    public static void Gather_Prefix(out long __state) => __state = Stopwatch.GetTimestamp();

    public static void Gather_Postfix(long __state) => Stats.AddGather(Stopwatch.GetTimestamp() - __state);
}
