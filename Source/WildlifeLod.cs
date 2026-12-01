using HarmonyLib;
using RimWorld;
using Verse;

namespace BigMapPathing;

/// <summary>
/// Wildlife level-of-detail for Pawn.Tick (v2, "light ticks").
///
/// In 1.7 every pawn runs Pawn.Tick() every game tick (only TickInterval is throttled).
/// On a 1000x1000 map that's ~750 wild animals, mostly standing, grazing in place or sleeping off-screen.
///
/// A wild animal is "dormant" when it is: spawned, alive, not downed, factionless, an animal,
/// off-screen, not selected, not moving, in a plain Stance_Mobile (not attacking, stunned or
/// staggered), completely healthy (no hediffs), not in a mental state, not burning, not flying.
/// With "walking animals too" on, moving animals also qualify; their light ticks additionally run
/// the path follower every tick, so movement is exactly vanilla.
///
/// Dormant animals get a full Tick() once every N ticks. On the other ticks they get a
/// "light tick": the job tracker still ticks (so the current job/toil runs exactly as vanilla:
/// countdowns, sleep, end/fail checks, tick actions), the 250-tick rare tick still runs on its
/// exact tick, and blood rain is still checked. What's skipped on light ticks is the rest of
/// Pawn.Tick: path follower (not moving), verbs/stance (not fighting), health (no hediffs),
/// equipment/inventory/abilities/genes, comps' per-tick work, sounds and visual effecters (off-screen).
/// TickInterval (needs, mind state, job expiry, fleeing/think checks) is never touched.
/// Eligibility is re-checked every tick: any change makes the animal tick normally again at once.
/// </summary>
public static class WildlifeLod
{
    public static long LightTicks, LightTicksMoving, FullTicks;
    public static Profiler.Slot? SlotLight, SlotLightMoving;

    // Why animals were not dormant (diagnostics, counted only for wild animals).
    public enum Reject { OnScreen, Moving, Stance, Hurt, MentalState, Selected, NotSpawnedOrDowned, Flying, Burning }
    public static readonly Profiler.Slot?[] RejectSlots = new Profiler.Slot?[System.Enum.GetValues(typeof(Reject)).Length];

    private static int viewRectTick = -1;
    private static Map? viewMap;
    private static CellRect viewRect;

    /// <summary>Is this cell inside the camera view (+4 cells) of the map the player is looking at? Cached per tick.</summary>
    public static bool IsOnScreen(Map? map, IntVec3 c)
    {
        int now = Find.TickManager.TicksGame;
        if (now != viewRectTick)
        {
            viewRectTick = now;
            viewMap = Find.CurrentMap;
            viewRect = viewMap != null ? Find.CameraDriver.CurrentViewRect.ExpandedBy(4) : default;
        }
        return map != null && map == viewMap && viewRect.Contains(c);
    }

    public static bool IsOnScreen(Pawn p) => IsOnScreen(p.Map, p.Position);

    private static bool OnScreen(Pawn p) => IsOnScreen(p);

    /// <summary>Returns null if dormant, otherwise why not. Non-wild-animals return NotSpawnedOrDowned without counting.</summary>
    private static Reject? Check(Pawn p, out bool isWildAnimal, out bool moving)
    {
        isWildAnimal = false;
        moving = false;
        if (p.Faction != null) return Reject.NotSpawnedOrDowned;
        var race = p.RaceProps;
        if (race == null || !race.Animal) return Reject.NotSpawnedOrDowned;
        isWildAnimal = true;
        if (!p.Spawned || p.Dead || p.Downed) return Reject.NotSpawnedOrDowned;
        if (p.pather == null) return Reject.Moving;
        if (p.pather.Moving)
        {
            if (!BigMapPathingMod.Settings.lodMoving) return Reject.Moving;
            moving = true;
        }
        var stances = p.stances;
        if (stances == null || stances.curStance == null || stances.curStance.GetType() != typeof(Stance_Mobile)
            || stances.stunner.Stunned || stances.stagger.Staggered) return Reject.Stance;
        // v0.16: hediffs no longer block light ticks (winter gives most wild animals hypothermia or
        // frostbite, which turned the LOD off for nearly all of them). Their hediffs still tick every
        // tick (HealthTick runs in the light tick too); only bleeding animals get full ticks.
        if (p.health.hediffSet.hediffs.Count != 0 && p.health.hediffSet.BleedRateTotal > 0f) return Reject.Hurt;
        if (p.InMentalState) return Reject.MentalState;
        if (p.Flying) return Reject.Flying;
        if (p.IsBurning()) return Reject.Burning;
        if (Find.Selector.IsSelected(p)) return Reject.Selected;
        if (OnScreen(p)) return Reject.OnScreen;
        return null;
    }

    // Harmony prefix on Pawn.Tick, runs before the profiler (priority 1000).
    public static bool Prefix(Pawn __instance, bool __runOriginal)
    {
        if (!__runOriginal) return false; // another mod already replaced this call
        if (!BigMapPathingMod.Settings.wildlifeLod) return true;
        Pawn p = __instance;

        Reject? reject;
        bool wild, moving;
        try { reject = Check(p, out wild, out moving); }
        catch { return true; }

        if (reject != null)
        {
            if (wild)
            {
                var slot = RejectSlots[(int)reject.Value];
                if (slot != null) Profiler.Record(slot, 0);
            }
            return true;
        }

        int n = BigMapPathingMod.Settings.lodInterval;
        if (n < 2) n = 2;
        if ((Find.TickManager.TicksGame + p.thingIDNumber) % n == 0)
        {
            FullTicks++;
            return true;
        }

        // Light tick: same order as in Pawn.Tick for the parts we keep.
        try
        {
            if (p.IsHashIntervalTick(250)) p.TickRare();
            if (moving) p.pather.PatherTick(); // walking stays exact: movement still advances every tick
            p.jobs?.JobTrackerTick();
            if (p.health.hediffSet.hediffs.Count != 0) p.health.HealthTick();
            if (p.Spawned && !p.Dead) BloodRainUtility.BloodRainTick(p);
        }
        catch (System.Exception e)
        {
            Log.ErrorOnce($"[BigMapPathing] Wildlife LOD light tick failed for {p}: {e}", p.thingIDNumber ^ 0x51D);
        }
        if (moving)
        {
            LightTicksMoving++;
            if (SlotLightMoving != null) Profiler.Record(SlotLightMoving, 0);
        }
        else
        {
            LightTicks++;
            if (SlotLight != null) Profiler.Record(SlotLight, 0);
        }
        return false;
    }
}
