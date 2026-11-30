using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using HarmonyLib;
using RimWorld;
using Verse;

namespace BigMapPathing;

/// <summary>
/// Measures what happens inside Plant.TickLong. Sub-steps are timed only while a
/// Plant.TickLong is running on the same thread, so UI/other callers don't pollute
/// the numbers. Times are inclusive (GrowthRate includes its factors, etc.).
/// </summary>
public static class PlantProfiler
{
    private sealed class Slot
    {
        public string Name = "";
        public int Depth;
        public long Calls, Ticks;
    }

    private static readonly List<Slot> slots = new();
    private static readonly Dictionary<MethodBase, Slot> byMethod = new();
    private static Slot total = null!;

    [ThreadStatic] private static int inPlant;
    [ThreadStatic] private static long plantStart;

    public static string Status = "not applied";

    public static bool Active => inPlant > 0;

    /// <summary>Manual timer slot for code we time ourselves (not via a Harmony patch).</summary>
    public sealed class ManualSlot { internal object slot = null!; }

    public static ManualSlot RegisterManual(string name, int depth)
    {
        var slot = new Slot { Name = new string(' ', 2 * (depth - 1)) + name, Depth = depth };
        slots.Add(slot);
        return new ManualSlot { slot = slot };
    }

    public static void Record(ManualSlot m, long ticks)
    {
        var s = (Slot)m.slot;
        Interlocked.Add(ref s.Ticks, ticks);
        Interlocked.Increment(ref s.Calls);
    }
    private static int lastGameTick = -1;
    private static bool headerWritten;

    public static string FilePath => Path.Combine(Path.GetDirectoryName(Stats.FilePath)!, "plants.csv");

    public static void Apply(Harmony harmony)
    {
        var ok = 0;
        var missing = new List<string>();
        total = new Slot { Name = "Plant.TickLong (total)", Depth = 0 };
        slots.Add(total);

        try
        {
            harmony.Patch(AccessTools.Method(typeof(Plant), nameof(Plant.TickLong)),
                prefix: new HarmonyMethod(typeof(PlantProfiler), nameof(Outer_Prefix)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(PlantProfiler), nameof(Outer_Finalizer)) { priority = Priority.Last });
            ok++;
        }
        catch (Exception e)
        {
            Log.Error($"[BigMapPathing] PlantProfiler: could not patch Plant.TickLong: {e}");
            Status = "FAILED";
            return;
        }

        var prefix = new HarmonyMethod(typeof(PlantProfiler), nameof(Inner_Prefix));
        var finalizer = new HarmonyMethod(typeof(PlantProfiler), nameof(Inner_Finalizer));

        void Add(string name, int depth, Func<MethodBase?> find)
        {
            try
            {
                MethodBase? m = find();
                if (m == null) { missing.Add(name); return; }
                var slot = new Slot { Name = name, Depth = depth };
                slots.Add(slot);
                byMethod[m] = slot;
                harmony.Patch(m, prefix: prefix, finalizer: finalizer);
                ok++;
            }
            catch (Exception e)
            {
                missing.Add(name);
                Log.Warning($"[BigMapPathing] PlantProfiler: could not patch {name}: {e.Message}");
            }
        }

        MethodBase? Getter(Type t, string prop) => AccessTools.PropertyGetter(t, prop);

        Add("CheckMakeLeafless", 1, () => AccessTools.Method(typeof(Plant), "CheckMakeLeafless"));
        Add("ThingWithComps.TickLong (comps)", 1, () => AccessTools.Method(typeof(ThingWithComps), nameof(ThingWithComps.TickLong)));
        foreach (var gs in typeof(PlantUtility).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(x => x.Name == nameof(PlantUtility.GrowthSeasonNow)))
        {
            var g = gs;
            Add("PlantUtility.GrowthSeasonNow(" + string.Join(", ", g.GetParameters().Select(p => p.ParameterType.Name)) + ")", 1, () => g);
        }
        Add("GrowthPerTick", 1, () => Getter(typeof(Plant), "GrowthPerTick"));
        Add("  GrowthRate", 2, () => Getter(typeof(Plant), nameof(Plant.GrowthRate)));
        Add("    Factor_Fertility", 3, () => Getter(typeof(Plant), nameof(Plant.GrowthRateFactor_Fertility)));
        Add("    Factor_Temperature", 3, () => Getter(typeof(Plant), nameof(Plant.GrowthRateFactor_Temperature)));
        Add("    Factor_Light", 3, () => Getter(typeof(Plant), nameof(Plant.GrowthRateFactor_Light)));
        Add("    Factor_NoxiousHaze", 3, () => Getter(typeof(Plant), nameof(Plant.GrowthRateFactor_NoxiousHaze)));
        Add("    Factor_Drought", 3, () => Getter(typeof(Plant), nameof(Plant.GrowthRateFactor_Drought)));
        Add("LifeStage", 1, () => Getter(typeof(Plant), nameof(Plant.LifeStage)));
        Add("CurrentlyCultivated", 1, () => AccessTools.Method(typeof(Plant), "CurrentlyCultivated"));
        Add("HasEnoughLightToGrow", 1, () => Getter(typeof(Plant), "HasEnoughLightToGrow"));
        Add("CurrentDyingDamagePerTick (Dying)", 1, () => Getter(typeof(Plant), nameof(Plant.CurrentDyingDamagePerTick)));
        Add("  DyingBecauseExposedToLight", 2, () => Getter(typeof(Plant), nameof(Plant.DyingBecauseExposedToLight)));
        Add("  DyingBecauseExposedToVacuum", 2, () => Getter(typeof(Plant), nameof(Plant.DyingBecauseExposedToVacuum)));
        Add("  DyingBecauseOfTerrainTags", 2, () => Getter(typeof(Plant), nameof(Plant.DyingBecauseOfTerrainTags)));
        Add("Thing.TakeDamage (rot)", 1, () => AccessTools.Method(typeof(Thing), nameof(Thing.TakeDamage)));
        // Every overload with this name declared on the type gets its own timer.
        void AddAll(int depth, Type type, string method, string? label = null)
        {
            var found = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(x => x.Name == method && !x.IsAbstract && !x.IsGenericMethodDefinition).ToList();
            if (found.Count == 0) { missing.Add(type.Name + "." + method); return; }
            foreach (var mi in found)
            {
                var m = mi;
                string sig = found.Count > 1 ? "(" + string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name)) + ")" : "";
                Add(new string(' ', 2 * (depth - 1)) + (label ?? (type.Name + "." + method)) + sig, depth, () => m);
            }
        }

        // ---- What a plant death costs: Destroy -> DeSpawn chain (from 1.7 source) ----
        AddAll(2, typeof(Thing), nameof(Thing.Destroy));
        AddAll(3, typeof(GenLeaving), nameof(GenLeaving.DoLeavingsFor));
        AddAll(3, typeof(Thing), "RemoveAllReservationsAndDesignationsOnThis");
        AddAll(3, typeof(QuestUtility), nameof(QuestUtility.SendQuestTargetSignals));
        AddAll(3, typeof(Plant), nameof(Plant.DeSpawn), "Plant.DeSpawn");
        AddAll(4, typeof(GridsUtility), nameof(GridsUtility.GetFirstBlight));
        AddAll(4, typeof(ThingWithComps), nameof(ThingWithComps.DeSpawn), "ThingWithComps.DeSpawn (incl. comps PostDeSpawn)");
        AddAll(5, typeof(Thing), nameof(Thing.DeSpawn), "Thing.DeSpawn");
        AddAll(6, typeof(OverlayDrawer), nameof(OverlayDrawer.DisposeHandle));
        AddAll(6, typeof(RegionListersUpdater), nameof(RegionListersUpdater.DeregisterInRegions));
        AddAll(6, typeof(ThingOwner<Thing>), "Remove", "ThingOwner.Remove (map.spawnedThings)");
        FastSpawnedRemove.SlotSearch = RegisterManual("search (LastIndexOf)", 7);
        FastSpawnedRemove.SlotRemoveAt = RegisterManual("RemoveAt (shift)", 7);
        FastSpawnedRemove.SlotNotify = RegisterManual("NotifyRemoved (+OnContentsChanged subscribers)", 7);
        AddAll(6, typeof(ListerThings), nameof(ListerThings.Remove), "ListerThings.Remove (all listers)");
        AddAll(6, typeof(ThingGrid), nameof(ThingGrid.Deregister));
        AddAll(6, typeof(CoverGrid), nameof(CoverGrid.DeRegister));
        AddAll(6, typeof(TooltipGiverList), nameof(TooltipGiverList.Notify_ThingDespawned));
        AddAll(6, typeof(Thing), nameof(Thing.DirtyMapMesh));
        AddAll(6, typeof(MapDrawer), nameof(MapDrawer.MapMeshDirty));
        AddAll(6, typeof(DynamicDrawManager), nameof(DynamicDrawManager.DeRegisterDrawable));
        AddAll(6, typeof(Room), nameof(Room.Notify_ContainedThingSpawnedOrDespawned));
        AddAll(6, typeof(RegionDirtyer), "Notify_ThingAffectingRegionsDespawned");
        AddAll(6, typeof(Verse.AI.Pathing), nameof(Verse.AI.Pathing.RecalculatePerceivedPathCostUnderThing));
        AddAll(6, typeof(Reachability), nameof(Reachability.ClearCache));
        AddAll(6, typeof(TickManager), nameof(TickManager.DeRegisterAllTickabilityFor));
        AddAll(6, typeof(Verse.AI.AttackTargetsCache), "Notify_ThingDespawned");
        AddAll(6, typeof(PhysicalInteractionReservationManager), nameof(PhysicalInteractionReservationManager.ReleaseAllForTarget));
        AddAll(6, typeof(StealAIDebugDrawer), nameof(StealAIDebugDrawer.Notify_ThingChanged));
        AddAll(6, typeof(MapEvents), nameof(MapEvents.Notify_ThingDespawned), "MapEvents.Notify_ThingDespawned (event subscribers)");
        AddAll(7, typeof(PathFinderMapData), "Notify_ThingSpawnedDespawned");
        foreach (var m in typeof(MoteMaker).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name == nameof(MoteMaker.MakeStaticMote)))
        {
            var mm = m;
            Add("MoteMaker.MakeStaticMote (leaves)" + (mm.GetParameters().Length > 0 ? $" [{mm.GetParameters()[0].ParameterType.Name}]" : ""), 1, () => mm);
        }

        Status = missing.Count == 0 ? $"{ok} timers OK" : $"{ok} timers OK, missing: {string.Join(", ", missing)}";
        Log.Message($"[BigMapPathing] PlantProfiler: {Status}. Output: {FilePath}");
    }

    public static void Outer_Prefix()
    {
        if (!BigMapPathingMod.Settings.profilePlants) return;
        if (inPlant++ == 0) plantStart = Stopwatch.GetTimestamp();
    }

    public static Exception? Outer_Finalizer(Exception? __exception)
    {
        if (inPlant > 0 && --inPlant == 0)
        {
            Interlocked.Add(ref total.Ticks, Stopwatch.GetTimestamp() - plantStart);
            Interlocked.Increment(ref total.Calls);
        }
        return __exception;
    }

    public static void Inner_Prefix(out long __state)
    {
        __state = inPlant > 0 ? Stopwatch.GetTimestamp() : 0;
    }

    public static Exception? Inner_Finalizer(MethodBase __originalMethod, long __state, Exception? __exception)
    {
        if (__state != 0 && byMethod.TryGetValue(__originalMethod, out var slot))
        {
            Interlocked.Add(ref slot.Ticks, Stopwatch.GetTimestamp() - __state);
            Interlocked.Increment(ref slot.Calls);
        }
        return __exception;
    }

    /// <summary>Called from Stats on each flush (main thread).</summary>
    public static void Flush(int gameTick)
    {
        if (total == null) return;
        if (lastGameTick < 0 || gameTick <= lastGameTick)
        {
            lastGameTick = gameTick;
            Reset();
            return;
        }
        int ticks = gameTick - lastGameTick;
        lastGameTick = gameTick;
        if (!BigMapPathingMod.Settings.profilePlants)
        {
            Reset();
            return;
        }

        var inv = CultureInfo.InvariantCulture;
        double totalMs = total.Ticks * 1000.0 / Stopwatch.Frequency;
        var sb = new StringBuilder();
        string now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", inv);
        foreach (var s in slots)
        {
            long calls = Interlocked.Exchange(ref s.Calls, 0);
            long t = Interlocked.Exchange(ref s.Ticks, 0);
            double ms = t * 1000.0 / Stopwatch.Frequency;
            sb.Append(string.Format(inv, "{0},{1},\"{2}\",{3:F1},{4:F2},{5:F3},{6:F1}\n",
                now, ticks, s.Name, calls / (double)ticks, calls > 0 ? ms * 1000.0 / calls : 0, ms / ticks,
                totalMs > 0 ? ms / totalMs * 100.0 : 0));
        }
        try
        {
            if (!headerWritten)
            {
                headerWritten = true;
                if (!File.Exists(FilePath))
                    File.AppendAllText(FilePath, "time,gameTicks,step,callsPerTick,avgUs,msPerTick,pctOfPlantTick\n");
                File.AppendAllText(FilePath, $"# session start {now}\n");
            }
            File.AppendAllText(FilePath, sb.ToString());
        }
        catch (Exception e)
        {
            Log.ErrorOnce($"[BigMapPathing] Could not write plants.csv: {e.Message}", 77140214);
        }
    }

    private static void Reset()
    {
        foreach (var s in slots) { Interlocked.Exchange(ref s.Calls, 0); Interlocked.Exchange(ref s.Ticks, 0); }
    }
}
