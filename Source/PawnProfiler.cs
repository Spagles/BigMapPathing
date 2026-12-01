using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace BigMapPathing;

/// <summary>
/// Pawn tick profile (scope "pawns" → profile_pawns.csv). Root totals are split by
/// who the pawn is (colonist, wild animal, ...); inner steps are summed over all pawns.
/// Steps follow Pawn.Tick / TickInterval / TickRare in the 1.7 source.
/// </summary>
public static class PawnProfiler
{
    public static Profiler.Scope Scope = null!;
    public static string Status => Scope?.Status ?? "not applied";

    public static string Category(object? o)
    {
        if (o is not Pawn p) return "?";
        var race = p.RaceProps;
        bool player = p.Faction != null && p.Faction.IsPlayer;
        if (race.Humanlike) return player ? "colonist" : (p.Faction == null ? "factionless humanlike" : "other humanlike");
        if (race.Animal) return player ? "colony animal" : (p.Faction == null ? "wild animal" : "other-faction animal");
        if (race.IsMechanoid) return player ? "colony mech" : "other mech";
        return player ? "colony other" : "other";
    }

    public static void Apply(Harmony h)
    {
        var s = Scope = Profiler.NewScope("pawns", "profile_pawns.csv", () => BigMapPathingMod.Settings.profilePawns);
        void All(int d, string type, string method, string? label = null) => Profiler.AddAll(h, s, d, type, method, label);

        // Roots, split by pawn category.
        // With detailed profiling on, inner timers measure colonists only (that's what we're looking into).
        Func<object?, bool>? colonistsOnly = BigMapPathingMod.Settings.profileDetail ? (o => o is Pawn p && p.IsColonist) : null;
        Profiler.AddRoot(h, s, "Pawn.Tick", AccessTools.Method(typeof(Pawn), "Tick"), Category, colonistsOnly);
        Profiler.AddRoot(h, s, "Pawn.TickInterval", AccessTools.Method(typeof(Pawn), "TickInterval"), Category, colonistsOnly);
        Profiler.AddRoot(h, s, "Pawn.TickRare", AccessTools.Method(typeof(Pawn), nameof(Pawn.TickRare)), Category, colonistsOnly);

        WildlifeLod.SlotLight = Profiler.Manual(s, 1, "Wildlife LOD: light ticks (full Pawn.Tick skipped)");
        WildlifeLod.SlotLightMoving = Profiler.Manual(s, 1, "Wildlife LOD: light ticks while walking");
        WildlifeLod.SlotHostile = Profiler.Manual(s, 1, "Hostile LOD: light ticks (far-away hostiles)");
        foreach (WildlifeLod.Reject r in System.Enum.GetValues(typeof(WildlifeLod.Reject)))
            WildlifeLod.RejectSlots[(int)r] = Profiler.Manual(s, 2, "LOD not applied (wild animal): " + r);

        // v0.11: always-on timers for the systems other performance mods (Overclock, WOWGAG) speed up,
        // to see which of those ideas would pay off on this save. Cheap: each is called a few times per tick.
        All(1, "RegionListersUpdater", "DeregisterInRegions", "[idea] RegionListersUpdater.DeregisterInRegions (pawn moves)");
        All(1, "RegionListersUpdater", "RegisterInRegions", "[idea] RegionListersUpdater.RegisterInRegions (pawn moves)");
        All(1, "ReservationManager", "CanReserve", "[idea] ReservationManager.CanReserve");
        All(1, "ReservationManager", "IsReservedByAnyoneOf", "[idea] ReservationManager.IsReservedByAnyoneOf");
        All(1, "ReservationManager", "FirstRespectedReserver", "[idea] ReservationManager.FirstRespectedReserver");
        All(1, "JobGiver_Work", "TryIssueJobPackage", "[idea] JobGiver_Work.TryIssueJobPackage (work search)");
        All(1, "Need_Beauty", "CurrentInstantBeauty", "[idea] Need_Beauty.CurrentInstantBeauty");
        All(1, "StoreUtility", "TryFindBestBetterStoreCellFor", "[idea] StoreUtility.TryFindBestBetterStoreCellFor (hauling)");
        All(1, "SituationalThoughtHandler", "UpdateAllMoodThoughts", "[idea] SituationalThoughtHandler.UpdateAllMoodThoughts");
        All(1, "RCellFinder", "TryFindBestExitSpot", "[idea] RCellFinder.TryFindBestExitSpot (pawns leaving)");
        All(1, "CellFinder", "TryFindRandomReachableCellNearPosition", "[idea] CellFinder.TryFindRandomReachableCellNearPosition (swarms)");

        if (!BigMapPathingMod.Settings.profileDetail)
        {
            Profiler.Finish(s);
            return; // roots only: cheap enough to leave on
        }

        // ---- Pawn.Tick (every tick) ----
        All(1, "ThingWithComps", "Tick", "ThingWithComps.Tick (comps)");
        All(1, "Pawn_PathFollower", "PatherTick");
        All(2, "Pawn_PathFollower", "TryEnterNextPathCell");
        All(2, "Pawn_PathFollower", "SetupMoveIntoNextCell");
        All(2, "Pawn_PathFollower", "NeedNewPath");
        All(2, "Pawn_PathFollower", "TrySetNewPath");
        All(2, "Pawn_PathFollower", "GenerateNewPathRequest");
        All(1, "VerbTracker", "VerbsTick");
        All(1, "Pawn_RopeTracker", "RopingTick");
        All(1, "Pawn_FlightTracker", "FlightTick");
        All(1, "Pawn_NativeVerbs", "NativeVerbsTick");
        All(1, "Pawn_StanceTracker", "StanceTrackerTick");
        All(1, "Pawn_JobTracker", "JobTrackerTick");
        All(2, "JobDriver", "DriverTick");
        All(2, "Pawn_JobTracker", "TryFindAndStartJob");
        All(3, "Pawn_JobTracker", "DetermineNextJob");
        All(2, "Pawn_JobTracker", "CheckForJobOverride");
        All(1, "Pawn_HealthTracker", "HealthTick");
        All(1, "Pawn_EquipmentTracker", "EquipmentTrackerTick");
        All(1, "Pawn_AbilityTracker", "AbilitiesTick");
        All(1, "Pawn_InventoryTracker", "InventoryTrackerTick");
        All(1, "Pawn_GeneTracker", "GeneTrackerTick");
        All(1, "Pawn_MutantTracker", "MutantTrackerTick");
        All(1, "BloodRainUtility", "BloodRainTick");
        All(1, "Sustainer", "Maintain", "Sustainer.Maintain (sounds)");
        All(1, "PawnRenderer", "EffectersTick");

        // ---- Pawn.TickInterval (every few ticks, animals every 15) ----
        All(1, "ThingWithComps", "TickInterval", "ThingWithComps.TickInterval (comps)");
        All(1, "Pawn_JobTracker", "JobTrackerTickInterval");
        All(1, "Pawn_HealthTracker", "HealthTickInterval");
        All(1, "Pawn_MindState", "MindStateTickInterval");
        All(1, "Pawn_CarryTracker", "CarryHandsTickInterval");
        All(1, "Pawn_NeedsTracker", "NeedsTrackerTickInterval");
        All(1, "Pawn_ApparelTracker", "ApparelTrackerTickInterval");
        All(1, "Pawn_InteractionsTracker", "InteractionsTrackerTickInterval");
        All(1, "Pawn_CallTracker", "CallTrackerTickInterval");
        All(1, "Pawn_SkillTracker", "SkillsTickInterval");
        All(1, "Pawn_DraftController", "DraftControllerTickInterval");
        All(1, "Pawn_RelationsTracker", "RelationsTrackerTickInterval");
        All(1, "Pawn_PsychicEntropyTracker", "PsychicEntropyTrackerTickInterval");
        All(1, "Pawn_GuestTracker", "GuestTrackerTickInterval");
        All(1, "Pawn_IdeoTracker", "IdeoTrackerTickInterval");
        All(1, "Pawn_GeneTracker", "GeneTrackerTickInterval");
        All(1, "Pawn_RoyaltyTracker", "RoyaltyTrackerTickInterval");
        All(1, "Pawn_StyleTracker", "StyleTrackerTickInterval");
        All(1, "Pawn_StyleObserverTracker", "StyleObserverTickInterval");
        All(1, "Pawn_SurroundingsTracker", "SurroundingsTrackerTickInterval");
        All(1, "Pawn_LearningTracker", "LearningTickInterval");
        All(1, "PollutionUtility", "PawnPollutionTickInterval");
        All(1, "Pawn_AgeTracker", "AgeTickInterval");
        All(1, "Pawn_RecordsTracker", "RecordsTickInterval");
        All(1, "Pawn_StoryTracker", "StoryTrackerTickInterval");

        // ---- Pawn.TickRare (every 250 ticks) ----
        All(1, "Pawn_ApparelTracker", "ApparelTrackerTickRare");
        All(1, "Pawn_TrainingTracker", "TrainingTrackerTickRare");
        All(1, "GenTemperature", "PushHeat");

        // ---- v0.13 colonist deep dive: every work giver, job giver, need and thought worker override ----
        void Overrides(Type baseType, int depth, params string[] methods)
        {
            foreach (Type t in baseType.AllSubclassesNonAbstract().OrderBy(t => t.FullName))
                foreach (string mn in methods)
                {
                    MethodInfo? m = null;
                    try { m = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly).FirstOrDefault(x => x.Name == mn && !x.IsAbstract); }
                    catch { }
                    if (m == null) continue;
                    Profiler.Add(h, s, depth, $"{t.Name}.{mn} [{t.Assembly.GetName().Name}]", m);
                }
        }
        Overrides(typeof(RimWorld.WorkGiver_Scanner), 3, "PotentialWorkThingsGlobal", "PotentialWorkCellsGlobal", "HasJobOnThing", "HasJobOnCell", "ShouldSkip");
        Overrides(typeof(Verse.AI.ThinkNode_JobGiver), 3, "TryGiveJob");
        Overrides(typeof(RimWorld.Need), 2, "NeedInterval");
        Overrides(typeof(RimWorld.ThoughtWorker), 3, "CurrentStateInternal", "CurrentSocialStateInternal");
        All(2, "GenClosest", "ClosestThingReachable");
        All(2, "GenClosest", "ClosestThing_Global_Reachable");
        All(2, "GenClosest", "ClosestThing_Global");
        All(2, "GenClosest", "RegionwiseBFSWorker");
        All(2, "Reachability", "CanReach");
        All(2, "StoreUtility", "TryFindBestBetterStorageFor");
        All(2, "ForbidUtility", "IsForbidden");
        All(2, "PawnUtility", "PawnBlockingPathAt");
        All(2, "JobUtility", "TryStartErrorRecoverJob");

        Profiler.Finish(s);
    }
}
