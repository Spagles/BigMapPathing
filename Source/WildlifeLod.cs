using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace BigMapPathing;

/// <summary>
/// Wildlife level-of-detail for Pawn.Tick.
///
/// In 1.7 every pawn runs Pawn.Tick() every game tick (only TickInterval is throttled).
/// On a 1000x1000 map that's ~750 wild animals, most of them standing around off-screen.
///
/// A wild animal is "dormant" when it is: spawned, not dead/downed, factionless, an animal,
/// off-screen, not selected, not moving, in a plain Stance_Mobile (not attacking, stunned or
/// staggered), completely healthy (no hediffs), not in a mental state, not burning, not flying,
/// and its current toil is a pure "wait N ticks" toil (Delay mode, no tick/pre-tick actions,
/// no pending toil switch, no job mote).
///
/// Dormant animals run their full Tick() once every N ticks instead of every tick. When a tick
/// is skipped, the job driver's toil countdown would have gone down by one; we add those skipped
/// ticks back to the countdown right before the next real Tick (only if it's still the same
/// driver and toil), so waits end at almost the same time as vanilla (at most N-1 ticks late).
/// Rare ticks (every 250) and blood rain still run on their exact tick even when skipped.
/// TickInterval (needs, mind state, job overrides/fleeing checks) is never touched.
/// Eligibility is re-checked every tick: any change makes the animal tick normally again at once.
/// </summary>
public static class WildlifeLod
{
    private sealed class State
    {
        public JobDriver? driver;
        public int toilIndex;
        public int skipped;
    }

    private static readonly Dictionary<Pawn, State> states = new(ReferenceEqualityComparer.Instance);

    private static AccessTools.FieldRef<JobDriver, int>? curToilIndexRef;
    private static AccessTools.FieldRef<JobDriver, bool>? wantBeginNextToilRef;
    private static AccessTools.FieldRef<JobDriver, List<Toil>>? toilsRef;

    public static long SkippedTicks, RealTicks;
    public static Profiler.Slot? SlotSkipped;

    private static int viewRectTick = -1;
    private static Map? viewMap;
    private static CellRect viewRect;

    public static void Init()
    {
        curToilIndexRef = AccessTools.FieldRefAccess<JobDriver, int>("curToilIndex");
        wantBeginNextToilRef = AccessTools.FieldRefAccess<JobDriver, bool>("wantBeginNextToil");
        toilsRef = AccessTools.FieldRefAccess<JobDriver, List<Toil>>("toils");
    }

    private static bool OnScreen(Pawn p)
    {
        int now = Find.TickManager.TicksGame;
        if (now != viewRectTick)
        {
            viewRectTick = now;
            viewMap = Find.CurrentMap;
            viewRect = viewMap != null ? Find.CameraDriver.CurrentViewRect.ExpandedBy(4) : default;
        }
        return p.Map == viewMap && viewRect.Contains(p.Position);
    }

    private static Toil? CurToil(JobDriver d, Pawn p)
    {
        int i = curToilIndexRef!(d);
        List<Toil> toils = toilsRef!(d);
        if (i < 0 || d.job == null || p.CurJob != d.job || toils == null || i >= toils.Count) return null;
        return toils[i];
    }

    public static bool Dormant(Pawn p)
    {
        if (!p.Spawned || p.Dead || p.Downed || p.Faction != null) return false;
        var race = p.RaceProps;
        if (race == null || !race.Animal) return false;
        if (p.pather == null || p.pather.Moving) return false;
        var stances = p.stances;
        if (stances == null || stances.curStance == null || stances.curStance.GetType() != typeof(Stance_Mobile)) return false;
        if (stances.stunner.Stunned || stances.stagger.Staggered) return false;
        if (p.health.hediffSet.hediffs.Count != 0) return false;
        if (p.InMentalState || p.Flying || p.IsBurning()) return false;
        var d = p.jobs?.curDriver;
        if (d == null || p.CurJob == null || p.CurJob.mote != null) return false;
        if (wantBeginNextToilRef!(d)) return false;
        Toil? t = CurToil(d, p);
        if (t == null || t.defaultCompleteMode != ToilCompleteMode.Delay || t.tickAction != null) return false;
        if (t.preTickActions != null && t.preTickActions.Count != 0) return false;
        if (Find.Selector.IsSelected(p)) return false;
        if (OnScreen(p)) return false;
        return true;
    }

    private static void Compensate(Pawn p, State st)
    {
        if (st.skipped > 0)
        {
            var d = p.jobs?.curDriver;
            if (d != null && ReferenceEquals(d, st.driver) && curToilIndexRef!(d) == st.toilIndex)
            {
                d.ticksLeftThisToil -= st.skipped;
                d.debugTicksSpentThisToil += st.skipped;
            }
        }
        st.skipped = 0;
        st.driver = null;
    }

    // Harmony prefix on Pawn.Tick, runs before the profiler (priority 1000).
    public static bool Prefix(Pawn __instance)
    {
        if (!BigMapPathingMod.Settings.wildlifeLod || curToilIndexRef == null) return true;
        Pawn p = __instance;
        states.TryGetValue(p, out var st);

        bool dormant;
        try { dormant = Dormant(p); }
        catch { dormant = false; }

        if (!dormant)
        {
            if (st != null) { Compensate(p, st); states.Remove(p); }
            RealTicks++;
            return true;
        }

        int n = BigMapPathingMod.Settings.lodInterval;
        if (n < 2) n = 2;
        if ((Find.TickManager.TicksGame + p.thingIDNumber) % n == 0)
        {
            if (st != null) Compensate(p, st);
            RealTicks++;
            return true;
        }

        // Skip this tick.
        st ??= states[p] = new State();
        var d = p.jobs.curDriver;
        int toil = curToilIndexRef(d);
        if (st.skipped > 0 && (!ReferenceEquals(st.driver, d) || st.toilIndex != toil)) st.skipped = 0;
        st.driver = d;
        st.toilIndex = toil;
        st.skipped++;

        // Keep the parts of Pawn.Tick that must happen on an exact tick.
        if (p.IsHashIntervalTick(250)) p.TickRare();
        BloodRainUtility.BloodRainTick(p);

        SkippedTicks++;
        if (SlotSkipped != null) Profiler.Record(SlotSkipped, 0);
        return false;
    }

    /// <summary>Forget animals that despawned (called occasionally).</summary>
    public static void Cleanup()
    {
        if (states.Count == 0) return;
        var dead = new List<Pawn>();
        foreach (var kv in states) if (!kv.Key.Spawned) dead.Add(kv.Key);
        foreach (var p in dead) states.Remove(p);
    }
}
