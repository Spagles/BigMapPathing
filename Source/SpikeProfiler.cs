using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BigMapPathing;

/// <summary>
/// v0.24 rare spike timers (profile_spikes.csv). One-off heavy work that runs outside the regular map
/// and pawn updates: generating pawns and their outfits (raids, visitors), generating quests and the
/// "does the colony have these items" checks, incidents, map generation and saving. Ideas from
/// Modular Performance Tweaks and Performance Fish say these cause stutters; these timers (together
/// with the hitch catcher) tell us whether they do in this game before anything is changed.
/// </summary>
public static class SpikeProfiler
{
    public static Profiler.Scope? Scope;

    public static void Apply(Harmony h)
    {
        var s = Scope = Profiler.NewScope("spikes", "profile_spikes.csv", () => BigMapPathingMod.Settings.profileSpikes);
        void Root(string label, MethodBase? m) => Profiler.AddRoot(h, s, label, m);
        void Roots(Type t, string method, string label)
        {
            var ms = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(x => x.Name == method && !x.IsAbstract && !x.IsGenericMethodDefinition).ToList();
            if (ms.Count == 0) { Root(label, null); return; }
            foreach (var m in ms)
                Root(ms.Count > 1 ? $"{label}({string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name))})" : label, m);
        }
        Root("PawnGenerator.GeneratePawn (new pawns: raids, visitors, quests)", AccessTools.Method(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) }));
        Roots(typeof(PawnApparelGenerator), "GenerateStartingApparelFor", "PawnApparelGenerator.GenerateStartingApparelFor (outfits for new pawns)");
        Roots(typeof(PawnWeaponGenerator), "TryGenerateWeaponFor", "PawnWeaponGenerator.TryGenerateWeaponFor");
        Roots(typeof(QuestUtility), "GenerateQuestAndMakeAvailable", "QuestUtility.GenerateQuestAndMakeAvailable (new quests)");
        Roots(typeof(PlayerItemAccessibilityUtility), "CacheAccessibleThings", "PlayerItemAccessibilityUtility.CacheAccessibleThings (quest item checks)");
        Roots(typeof(PlayerItemAccessibilityUtility), "PlayerOrQuestRewardHas", "PlayerItemAccessibilityUtility.PlayerOrQuestRewardHas (quest item checks)");
        Root("IncidentWorker.TryExecute (incidents)", AccessTools.Method(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute)));
        Roots(typeof(MapGenerator), "GenerateMap", "MapGenerator.GenerateMap");
        Roots(typeof(GameDataSaveLoader), "SaveGame", "GameDataSaveLoader.SaveGame (saving)");
        // v0.25: where a save spends its time (measured 2.7-3.8 s per save on a 1000x1000 map).
        Profiler.AddAll(h, s, 1, typeof(Game), "ExposeData", "  Game.ExposeData (everything saved)");
        Profiler.AddAll(h, s, 2, typeof(World), "ExposeData", "    World.ExposeData");
        Profiler.AddAll(h, s, 2, typeof(Map), "ExposeData", "    Map.ExposeData");
        Profiler.AddAll(h, s, 3, "MapFileCompressor", "BuildCompressedString", "      MapFileCompressor.BuildCompressedString");
        Profiler.AddAll(h, s, 3, "MapFileCompressor", "ExposeData", "      MapFileCompressor.ExposeData");
        Profiler.AddAll(h, s, 1, "ScribeSaver", "FinalizeSaving", "  ScribeSaver.FinalizeSaving (writing the file)");
        Roots(typeof(Autosaver), "DoMemoryCleanup", "Autosaver.DoMemoryCleanup");
        Roots(typeof(WealthWatcher), "ForceRecount", "WealthWatcher.ForceRecount (colony wealth)");
        Profiler.Finish(s);
    }
}
