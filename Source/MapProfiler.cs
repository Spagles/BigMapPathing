using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace BigMapPathing;

/// <summary>
/// Map pre/post tick profile (scope "map" → profile_map.csv). Every system called from
/// Map.MapPreTick / Map.MapPostTick (1.7 source), plus every MapComponent subclass that
/// overrides MapComponentTick (that's where mods hook their per-map logic).
/// Cheap: these run once per map per tick.
/// </summary>
public static class MapProfiler
{
    public static Profiler.Scope Scope = null!;
    public static string Status => Scope?.Status ?? "not applied";

    public static void Apply(Harmony h)
    {
        var s = Scope = Profiler.NewScope("map", "profile_map.csv", () => BigMapPathingMod.Settings.profileMap);

        Profiler.AddRoot(h, s, "Map.MapPreTick", AccessTools.Method(typeof(Map), nameof(Map.MapPreTick)));
        Profiler.AddRoot(h, s, "Map.MapPostTick", AccessTools.Method(typeof(Map), nameof(Map.MapPostTick)));

        // Resolve each system through the Map field's actual type, so namespaces don't matter.
        void F(string field, string method)
        {
            var fi = AccessTools.Field(typeof(Map), field);
            if (fi == null) { Profiler.AddAll(h, s, 1, field, method); return; }
            Profiler.AddAll(h, s, 1, fi.FieldType, method, field + "." + method);
        }

        // MapPreTick
        F("itemAvailability", "Tick");
        F("listerHaulables", "ListerHaulablesTick");
        F("autoBuildRoofAreaSetter", "AutoBuildRoofAreaSetterTick_First");
        F("roofCollapseBufferResolver", "CollapseRoofsMarkedToCollapse");
        F("windManager", "WindManagerTick");
        F("mapTemperature", "MapTemperatureTick");
        F("temporaryThingDrawer", "Tick");
        F("pathFinder", "PathFinderTick");

        // MapPostTick
        F("wildAnimalSpawner", "WildAnimalSpawnerTick");
        F("wildPlantSpawner", "WildPlantSpawnerTick");
        F("powerNetManager", "PowerNetsTick");
        F("steadyEnvironmentEffects", "SteadyEnvironmentEffectsTick");
        F("tempTerrain", "Tick");
        F("gasGrid", "Tick");
        F("pollutionGrid", "PollutionTick");
        F("deferredSpawner", "DeferredSpawnerTick");
        F("lordManager", "LordManagerTick");
        F("passingShipManager", "PassingShipManagerTick");
        F("lordsStarter", "VoluntarilyJoinableLordsStarterTick");
        F("gameConditionManager", "GameConditionManagerTick");
        F("weatherManager", "WeatherManagerTick");
        F("resourceCounter", "ResourceCounterTick");
        F("weatherDecider", "WeatherDeciderTick");
        F("fireWatcher", "FireWatcherTick");
        F("waterBodyTracker", "Tick");
        F("flecks", "FleckManagerTick");
        F("effecterMaintainer", "EffecterMaintainerTick");
        Profiler.AddAll(h, s, 1, "MapComponentUtility", "MapComponentTick", "MapComponentUtility.MapComponentTick (all map components)");

        // Each map component type that overrides MapComponentTick, vanilla and modded.
        foreach (Type t in typeof(MapComponent).AllSubclassesNonAbstract().OrderBy(t => t.FullName))
        {
            MethodInfo? m = null;
            try { m = t.GetMethod("MapComponentTick", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null); }
            catch { }
            if (m == null) continue;
            string mod = t.Assembly.GetName().Name ?? "?";
            Profiler.Add(h, s, 2, $"{t.Name}.MapComponentTick [{mod}]", m);
        }

        Profiler.Finish(s);
    }

    /// <summary>
    /// Per-frame map update (scope "frame" → profile_frame.csv). Runs once per rendered frame, not
    /// per tick; msPerTick is the frame cost spread over the ticks simulated, i.e. what it takes
    /// away from TPS. Includes the lighting (glow grid) update.
    /// </summary>
    public static void ApplyFrame(Harmony h)
    {
        var s = Profiler.NewScope("frame", "profile_frame.csv", () => BigMapPathingMod.Settings.profileFrame);
        Profiler.AddRoot(h, s, "Map.MapUpdate (per frame)", AccessTools.Method(typeof(Map), nameof(Map.MapUpdate)));
        void F(string field, string method)
        {
            var fi = AccessTools.Field(typeof(Map), field);
            if (fi == null) { s.missing.Add(field + "." + method); return; }
            Profiler.AddAll(h, s, 1, fi.FieldType, method, field + "." + method);
        }
        F("skyManager", "SkyManagerUpdate");
        F("powerNetManager", "UpdatePowerNetsAndConnections_First");
        F("regionGrid", "UpdateClean");
        F("regionAndRoomUpdater", "TryRebuildDirtyRegionsAndRooms");
        F("glowGrid", "GlowGridUpdate_First");
        F("lordManager", "LordManagerUpdate");
        F("postTickVisuals", "ProcessPostTickVisuals");
        F("mapDrawer", "MapMeshDrawerUpdate_First");
        F("mapDrawer", "DrawMapMesh");
        F("dynamicDrawManager", "DrawDynamicThings");
        F("designationManager", "DrawDesignations");
        F("overlayDrawer", "DrawAllOverlays");
        F("flecks", "FleckManagerDraw");
        F("areaManager", "AreaManagerUpdate");
        F("weatherManager", "WeatherManagerUpdate");
        F("flecks", "FleckManagerUpdate");
        Profiler.AddAll(h, s, 1, "MapComponentUtility", "MapComponentUpdate", "MapComponentUtility.MapComponentUpdate (all map components)");
        // v0.16: the rest of MapUpdate, plus other mods' patches on it
        F("gameConditionManager", "GameConditionManagerDraw");
        F("temporaryThingDrawer", "Draw");
        F("waterInfo", "SetTextures");
        F("avoidGrid", "DebugDrawOnMap");
        Profiler.AddAll(h, s, 1, "GlobalRendererUtility", "UpdateGlobalShadersParams");
        Profiler.AddAll(h, s, 1, "PlantFallColors", "SetFallShaderGlobals");
        Profiler.AddAll(h, s, 1, "MapEdgeClipDrawer", "DrawClippers");
        Profiler.AddAll(h, s, 2, "MapDrawer", "RegenerateEverythingNow");
        Profiler.AddAll(h, s, 2, "Section", "RegenerateDirtyLayers", "  Section.RegenerateDirtyLayers (map mesh rebuilds)");
        try
        {
            var info = Harmony.GetPatchInfo(AccessTools.Method(typeof(Map), nameof(Map.MapUpdate)));
            if (info != null)
                foreach (var p in info.Prefixes.Concat(info.Postfixes).Concat(info.Finalizers))
                {
                    if (p.owner == "gabri.bigmappathing") continue;
                    Profiler.Add(h, s, 1, $"[patch by {p.owner}] {p.PatchMethod.DeclaringType?.Name}.{p.PatchMethod.Name}", p.PatchMethod);
                }
        }
        catch { }
        Profiler.Finish(s);
    }
}
