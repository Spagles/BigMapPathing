using HarmonyLib;
using UnityEngine;
using Verse;

namespace BigMapPathing;

public class BigMapPathingSettings : ModSettings
{
    // Exact optimizations
    public bool fastReset = true;
    public bool fastListRemove = true;
    public bool fastSpawnedRemove = true;
    public bool fastSpawnedSearch = true;
    public bool spawnedUnordered = true;
    public int slowPathMs = 0;
    public bool speedAwareHeuristic = true;
    public bool terrainAwareHeuristic = true;
    public bool fastGas = true;

    // Wildlife LOD
    public bool wildlifeLod = true;
    public int lodInterval = 4;
    public bool lodMoving = true;
    public int deepWildInterval = 60;

    // Map systems (v0.8)
    public int windInterval = 10;
    public int groundWeatherFactor = 4;
    public bool freezeWaterOnly = true;
    public bool fewerFishShadows = true;

    // World size (v0.8)
    public int wildlifePct = 100;
    public int plantPct = 100;
    public bool thinExistingPlants = false;
    public bool plantEdgeFirst = true;
    public int thinPerTick = 4;
    public int corpseCleanupDays = 0;
    public bool aggressiveMothball = false;
    public int superfastMultiplier = 6;
    public int ultrafastMultiplier = 15;
    public bool neverSlowDown = false;
    public bool deepOthers = false;
    public bool deepColonyAnimals = false;
    public bool fastReservations = true;
    public bool fastRegionMoves = true;
    public bool fastNearCellSearch = true;
    public bool hostileLod = true;
    public bool fastBeauty = true;
    public bool fastStorageCells = true;
    public bool fastMood = true;
    public bool fastWorkScans = true;
    public bool guiTextCache = true;
    public bool skipEdgeClippers = true;
    public int workSkipTicks = 600;

    // Profiling
    public bool writeStats = false;
    public bool profilePlants = false;
    public bool profilePawns = false;
    public bool profileMap = false;
    public bool profileStats = false;
    public bool profileDetail = false;
    public int settingsVersion = 0;
    public bool profileWorld = false;
    public bool profileFrame = false;
    public bool profileCombat = false;
    public int haulRecheckInterval = 4;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref fastReset, "fastReset", true);
        Scribe_Values.Look(ref fastListRemove, "fastListRemove", true);
        Scribe_Values.Look(ref fastSpawnedRemove, "fastSpawnedRemove", true);
        Scribe_Values.Look(ref fastSpawnedSearch, "fastSpawnedSearch", true);
        Scribe_Values.Look(ref spawnedUnordered, "spawnedUnordered", true);
        Scribe_Values.Look(ref slowPathMs, "slowPathMs", 0);
        Scribe_Values.Look(ref speedAwareHeuristic, "speedAwareHeuristic", true);
        Scribe_Values.Look(ref terrainAwareHeuristic, "terrainAwareHeuristic", true);
        Scribe_Values.Look(ref fastGas, "fastGas", true);
        Scribe_Values.Look(ref aggressiveMothball, "aggressiveMothball", false);
        Scribe_Values.Look(ref superfastMultiplier, "superfastMultiplier", 6);
        Scribe_Values.Look(ref ultrafastMultiplier, "ultrafastMultiplier", 15);
        Scribe_Values.Look(ref neverSlowDown, "neverSlowDown", false);
        Scribe_Values.Look(ref deepOthers, "deepOthers", false);
        Scribe_Values.Look(ref deepColonyAnimals, "deepColonyAnimals", false);
        Scribe_Values.Look(ref fastReservations, "fastReservations", true);
        Scribe_Values.Look(ref fastRegionMoves, "fastRegionMoves", true);
        Scribe_Values.Look(ref fastNearCellSearch, "fastNearCellSearch", true);
        Scribe_Values.Look(ref hostileLod, "hostileLod", true);
        Scribe_Values.Look(ref fastBeauty, "fastBeauty", true);
        Scribe_Values.Look(ref fastStorageCells, "fastStorageCells", true);
        Scribe_Values.Look(ref fastMood, "fastMood", true);
        Scribe_Values.Look(ref fastWorkScans, "fastWorkScans", true);
        Scribe_Values.Look(ref guiTextCache, "guiTextCache", true);
        Scribe_Values.Look(ref skipEdgeClippers, "skipEdgeClippers", true);
        Scribe_Values.Look(ref workSkipTicks, "workSkipTicks", 600);
        Scribe_Values.Look(ref profileWorld, "profileWorld", false);
        Scribe_Values.Look(ref profileFrame, "profileFrame", false);
        Scribe_Values.Look(ref profileCombat, "profileCombat", false);
        Scribe_Values.Look(ref haulRecheckInterval, "haulRecheckInterval", 4);
        Scribe_Values.Look(ref wildlifeLod, "wildlifeLod", true);
        Scribe_Values.Look(ref lodInterval, "lodInterval", 4);
        Scribe_Values.Look(ref lodMoving, "lodMoving", true);
        Scribe_Values.Look(ref deepWildInterval, "deepWildInterval", 60);
        Scribe_Values.Look(ref windInterval, "windInterval", 10);
        Scribe_Values.Look(ref groundWeatherFactor, "groundWeatherFactor", 4);
        Scribe_Values.Look(ref freezeWaterOnly, "freezeWaterOnly", true);
        Scribe_Values.Look(ref fewerFishShadows, "fewerFishShadows", true);
        Scribe_Values.Look(ref wildlifePct, "wildlifePct", 100);
        Scribe_Values.Look(ref plantPct, "plantPct", 100);
        Scribe_Values.Look(ref thinExistingPlants, "thinExistingPlants", false);
        Scribe_Values.Look(ref plantEdgeFirst, "plantEdgeFirst", true);
        Scribe_Values.Look(ref thinPerTick, "thinPerTick", 4);
        Scribe_Values.Look(ref corpseCleanupDays, "corpseCleanupDays", 0);
        Scribe_Values.Look(ref writeStats, "writeStats", false);
        Scribe_Values.Look(ref profilePlants, "profilePlants", false);
        Scribe_Values.Look(ref profilePawns, "profilePawns", false);
        Scribe_Values.Look(ref profileMap, "profileMap", false);
        Scribe_Values.Look(ref profileStats, "profileStats", false);
        Scribe_Values.Look(ref profileDetail, "profileDetail", false);
        Scribe_Values.Look(ref settingsVersion, "settingsVersion", 0);
    }
}

public class BigMapPathingMod : Mod
{
    public static BigMapPathingSettings Settings = null!;
    private static Vector2 scroll;
    private static float viewHeight = 3000f;
    private static string lastAction = "";

    public BigMapPathingMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<BigMapPathingSettings>();
        if (Settings.settingsVersion < 2)
        {
            // v0.14.2: profiling is for testing; switch all of it off once for existing installs.
            Settings.writeStats = Settings.profilePlants = Settings.profilePawns = Settings.profileMap = false;
            Settings.profileStats = Settings.profileWorld = Settings.profileFrame = Settings.profileDetail = false;
            Settings.slowPathMs = 0;
            Settings.settingsVersion = 2;
            WriteSettings();
        }
        var harmony = new Harmony("gabri.bigmappathing");
        try { Patches.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Patches failed: {e}"); }
        if (Settings.profilePlants) try { PlantProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Plant profiler failed (fixes still active): {e}"); }
        if (Settings.profileMap) try { MapProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Map profiler failed (fixes still active): {e}"); }
        if (Settings.profileStats) try { StatProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Stat profiler failed (fixes still active): {e}"); }
        if (Settings.profilePawns) try { PawnProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Pawn profiler failed (fixes still active): {e}"); }
        if (Settings.profileFrame) try { MapProfiler.ApplyFrame(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Frame profiler failed (fixes still active): {e}"); }
        if (Settings.profileCombat) try { CombatProfiler.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Combat profiler failed (fixes still active): {e}"); }
        try { SpeedTrims.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] Game speed patches failed (other fixes still active): {e}"); }
        try { WorldPawnTrims.Apply(harmony); }
        catch (System.Exception e) { Log.Error($"[BigMapPathing] World profiler / mothballing failed (other fixes still active): {e}"); }
        FastSearch.SpeedAware = Settings.speedAwareHeuristic;
        FastSearch.TerrainAware = Settings.terrainAwareHeuristic;
        NearCellFast.Enabled = Settings.fastNearCellSearch;
    }

    public override string SettingsCategory() => "Big Map Pathing";

    private static int IntSlider(Listing_Standard l, string label, int value, int min, int max, string? tip = null)
    {
        Rect r = l.Label(label);
        if (tip != null) TooltipHandler.TipRegion(r, tip);
        return (int)System.Math.Round(l.Slider(value, min, max));
    }

    private static void Header(Listing_Standard l, string text)
    {
        l.GapLine();
        Text.Font = GameFont.Medium;
        l.Label(text);
        Text.Font = GameFont.Small;
    }

    public override void DoSettingsWindowContents(Rect inRect)
    {
        var s = Settings;
        Rect view = new Rect(0f, 0f, inRect.width - 20f, viewHeight);
        Widgets.BeginScrollView(inRect, ref scroll, view);
        var l = new Listing_Standard { maxOneColumn = true }; // without this, rows past the view's height wrapped into an off-screen second column
        l.Begin(view);

        Header(l, "Exact optimizations (no gameplay change)");
        l.CheckboxLabeled("Fast path search reset", ref s.fastReset,
            "Vanilla clears a node array the size of the whole map before every path search. Only the cells a search touches are reset instead. Identical paths.");
        l.CheckboxLabeled("Fast thing removal (map thing lists)", ref s.fastListRemove,
            "Removing anything from the map searched lists of every thing one by one. Positions are indexed instead. Same result and order.");
        l.CheckboxLabeled("Fast spawned-things search", ref s.fastSpawnedSearch,
            "Removing a thing from the list of every spawned thing used a slow generic search. A direct reference scan is used instead. Same result and order.");
        l.CheckboxLabeled("Instant spawned-things removal (internal list order may change)", ref s.spawnedUnordered,
            "Removing anything from the map also removes it from the map's list of every spawned thing, shifting the rest of a ~300k list. With this on it swaps the last entry into the hole instead (like the game's other thing lists already do), found through a position index. Only the order of that internal list changes.");
        l.CheckboxLabeled("Fast gas grid", ref s.fastGas,
            "While any gas exists (one rotting corpse's stink is enough), vanilla visits ~47,000 cells per tick on a 1000x1000 map to spread and fade it (~1 ms per tick). Only cells that actually hold gas are visited instead, in the same order. Identical gas and random numbers.");
        l.CheckboxLabeled("Freezing: only visit water and cells near ice", ref s.freezeWaterOnly,
            "Odyssey's freezing/melting checks temperature and room for ~600 random cells per tick on a 1000x1000 map. Only water, freezable terrain, ice and cells within 3 of ice can ever change, so only those are visited (same order), from a candidate list refreshed every ~250 ticks.");

        Header(l, "Colony (ideas from Overclock and WOWGAG)");
        l.CheckboxLabeled("Fast reservation checks", ref s.fastReservations,
            "\"Is this reserved?\" is asked many times per tick and vanilla scans every reservation on the map each time. Unreserved targets (almost all of them) are answered from a set instead. Identical results.");
        l.CheckboxLabeled("Fast pawn steps between regions", ref s.fastRegionMoves,
            "Vanilla takes a pawn out of every region list and puts it back on every step, even when it stays in the same regions. Only real changes are applied. Same membership.");
        l.CheckboxLabeled("Beauty cell cache", ref s.fastBeauty,
            "Beauty re-adds the beauty of ~250 cells around a pawn each update. Each cell's value is remembered until something in it changes (things, stacks, terrain), roofs or rooms change, or 500 ticks pass.");
        l.CheckboxLabeled("Skip full storage cells when hauling", ref s.fastStorageCells,
            "Cells that can't take any item at all (full stacks at max items, or blocked) are remembered until something in them changes or 250 ticks pass, so hauling searches don't re-check them one by one.");
        l.CheckboxLabeled("Fast mood thought update", ref s.fastMood,
            "Situational mood thoughts were matched by rescanning the pawn's thought list for every possible thought. A set lookup is used instead. Identical result.");
        l.CheckboxLabeled("Map-wide work search: check the job before the path", ref s.fastWorkScans,
            "When a nearby search for work finds nothing, vanilla scans the whole map and checks whether each candidate is reachable before whether it's even a valid job. Valid-job is checked first, so only real candidates pay for the reachability check. Same result.");
        s.workSkipTicks = IntSlider(l, s.workSkipTicks == 0 ? "Work search memory: off" : $"Work search memory: skip work types a colonist just found nothing for, for {s.workSkipTicks} ticks (~{s.workSkipTicks / 2500f * 60f:F0} game minutes)", s.workSkipTicks, 0, 2500,
            "One colonist work search costs ~4 ms on a 1000x1000 map: about 50 kinds of work each search the map, and most find nothing. Kinds that just found nothing are skipped in that colonist's next searches for this long. Firefighting, doctoring and patient care are never skipped, and placing designations, blueprints or bills resets the memory so new orders are picked up at once. 0 = off.");
        s.haulRecheckInterval = IntSlider(l, s.haulRecheckInterval <= 1 ? "Stored items: re-check for better storage every tick (vanilla)" : $"Stored items: re-check for better storage every {s.haulRecheckInterval} ticks", s.haulRecheckInterval, 1, 15,
            "Every tick the game re-checks 4 stockpile cells and 4 storage buildings: for each item there, it searches all your storage for a better place (~0.11 ms per tick measured). This only matters when a better spot opens up for an item that's already stored; new, dropped, unforbidden or haul-designated items are still noticed immediately. 1 = vanilla.");
        l.CheckboxLabeled("Don't draw the map-edge shading when no edge is on screen", ref s.skipEdgeClippers,
            "The dark planes outside the map are drawn every frame (measured ~4.7 ms per frame). They're skipped while the camera can't see any map edge, so nothing on screen changes.");
        l.CheckboxLabeled("UI: cache text measurement", ref s.guiTextCache,
            "Windows and labels measure the same text every frame. Sizes are remembered per font, size, wrapping, text and width. Nothing on screen changes; smoother UI, especially in big lists.");

        Header(l, "Game speed");
        s.superfastMultiplier = IntSlider(l, $"Speed 3 (superfast): {s.superfastMultiplier}x = {s.superfastMultiplier * 60} TPS target, {s.superfastMultiplier * 120} when nothing is happening (vanilla 6x)", s.superfastMultiplier, 6, 30,
            "The game never ticks faster than the speed setting. Once your colony simulates faster than that, the spare time is spent drawing extra frames. Raise this to let it run faster. Check speed.csv: if simBusyPct is well below 100, you're held back by this cap.");
        s.ultrafastMultiplier = IntSlider(l, $"Speed 4 (dev ultrafast): {s.ultrafastMultiplier}x = {s.ultrafastMultiplier * 60} TPS target (vanilla 15x)", s.ultrafastMultiplier, 15, 60);
        l.CheckboxLabeled("Never slow down for events (raids, threats)", ref s.neverSlowDown,
            "Vanilla drops the game to normal speed for a few seconds when a raid or other threat starts, and speed 3 runs at half its usual rate while anything is going on. With this on, the game keeps your chosen speed. The game's own \"pause on\" settings (automatic pausing in the game options) still apply; set those to your liking too.");

        Header(l, "Pathfinding");
        l.CheckboxLabeled("Speed-aware path search estimate (fixes long-trip stutters)", ref s.speedAwareHeuristic,
            "Vanilla's path search guesses the remaining trip at 13 ticks per cell for every pawn. Slower pawns (most animals, walking pace, carrying) really need more, so the search floods most of a huge map: a wild animal leaving a 1000x1000 map took 200+ ms. Using the pawn's own speed for the guess makes those searches ~100x faster. Colonists still get the cheapest path; animals' paths are about as direct as vanilla gives fast pawns.");
        FastSearch.SpeedAware = s.speedAwareHeuristic;
        l.CheckboxLabeled("Terrain-aware path search estimate (fixes winter / snow stutters)", ref s.terrainAwareHeuristic,
            "Snow, mud, marsh and rubble make every step cost more than the search expects, so long searches flood the whole map again: in winter a trader caravan leaving a 1000x1000 map took ~190 ms per member, every second or two. With this on, the search samples the ground along the straight line to the goal and allows for it. Only visitors, raiders and animals use it; colonists keep vanilla's estimate, so their paths stay the cheapest.");
        FastSearch.TerrainAware = s.terrainAwareHeuristic;
        l.CheckboxLabeled("Fast \"reachable cell near a spot\" search (fixes shambler swarm lag)", ref s.fastNearCellSearch,
            "When the game wants a random reachable cell near a spot, vanilla walks every region of the map before picking one nearby. Shambler and other entity swarms do this every tick to pull stragglers back to the group, which cost ~1.5 ms per tick on a 1000x1000 map. With this on, only the regions around the spot are looked at, and the game's own reachability check confirms the pawn can get there.");
        NearCellFast.Enabled = s.fastNearCellSearch;

        Header(l, "Wildlife level of detail");
        l.CheckboxLabeled("Wildlife LOD (off-screen calm, healthy wild animals get light updates)", ref s.wildlifeLod,
            "Off-screen, calm, healthy wild animals get their full per-tick update once every N ticks. On the other ticks their job still runs exactly as vanilla; combat, health, effects, sounds and mod per-tick add-ons are skipped.");
        l.CheckboxLabeled("  Include walking animals (movement still updates every tick)", ref s.lodMoving);
        l.CheckboxLabeled("  Include far-away hostiles (shamblers, raiders, entities)", ref s.hostileLod,
            "Hostile pawns that are off-screen, more than 50 cells from all of your pawns and animals, not fighting, not targeting anyone and not bleeding get the same light updates. Walking stays exact. As soon as one picks a target, gets attacked, starts an attack, comes within 50 cells of your pawns or appears on screen, it gets full updates again.");
        s.lodInterval = IntSlider(l, $"  Full update every {s.lodInterval} ticks", s.lodInterval, 2, 10);
        s.deepWildInterval = IntSlider(l, $"  Off-screen wild animals: slow updates every {s.deepWildInterval} ticks (vanilla 15)", s.deepWildInterval, 15, 120,
            "Needs, mood, job expiry and danger checks of off-screen wild animals run every N ticks instead of 15. These updates are time-scaled, so hunger etc. progress at the same rate; they just react up to N ticks later. 15 = off.");
        l.CheckboxLabeled("  Also off-screen visitors, traders and other non-hostile factions' pawns", ref s.deepOthers,
            "Same slow updates for calm, off-screen pawns of factions that aren't hostile to you. Never prisoners, guests you host, or anyone hostile.");
        l.CheckboxLabeled("  Also off-screen colony animals", ref s.deepColonyAnimals,
            "Same slow updates for your own calm, off-screen animals. They may start a new job (e.g. hauling, eating) up to N ticks later.");

        Header(l, "Map systems");
        s.windInterval = IntSlider(l, $"Wind: recalculate every {s.windInterval} ticks (1 = vanilla)", s.windInterval, 1, 30,
            "Wind speed barely changes tick to tick. The plant sway animation still advances every tick.");
        s.groundWeatherFactor = IntSlider(l, $"Ground weather detail: 1/{s.groundWeatherFactor} as many cells per tick, effects x{s.groundWeatherFactor} (1 = vanilla)", s.groundWeatherFactor, 1, 8,
            "Snow, sand, melting, terrain heat and outdoor item deterioration visit 600 cells per tick on a 1000x1000 map. Visiting 1/k as often with each visit k times stronger keeps the same average rates, in coarser steps. Filth washing and rare random fires happen slightly less often.");
        l.CheckboxLabeled("Fewer fish shadows (visual only)", ref s.fewerFishShadows);

        Header(l, "World size (changes the world)");
        s.wildlifePct = IntSlider(l, $"Wild animal population: {s.wildlifePct}% of vanilla", s.wildlifePct, 10, 100,
            "The wild animal target grows with map area (~750 animals on 1000x1000). Lower it to have fewer animals. Existing animals aren't removed unless you press the button below; the spawner just stops refilling.");
        if (Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null)
        {
            if (l.ButtonText("Remove excess wild animals now (current map, off-screen, farthest from colony first)"))
            {
                int n = WorldTrims.RemoveExcessWildlife(Find.CurrentMap);
                lastAction = $"Removed {n} wild animals.";
            }
        }
        s.plantPct = IntSlider(l, $"Wild plant density: {s.plantPct}% of vanilla", s.plantPct, 10, 100,
            "Wild plants regrow to this fraction of vanilla density (~310k plants on 1000x1000). Crops and plants in growing zones or your home area are never touched.");
        l.CheckboxLabeled("  Keep plants in the middle, clear them from the edges inward", ref s.plantEdgeFirst,
            "Instead of thinning everywhere evenly, plants keep full vanilla density in a square around the map center and fade out toward the edges (empty outer band). The square is sized so the map as a whole has the percentage above. Applies to regrowth and to thinning.");
        l.CheckboxLabeled("  Gradually thin existing wild plants down to that density", ref s.thinExistingPlants,
            "Removes a few random off-screen wild plants per tick (outside home area and growing zones, not designated or reserved) until the map reaches the target. Stops by itself.");
        s.thinPerTick = IntSlider(l, $"  Thinning speed: {s.thinPerTick} plants per tick", s.thinPerTick, 1, 20);
        l.Label($"  Thinning: {WorldTrims.ThinStatus}. Removed so far: {WorldTrims.PlantsThinned:N0}" + (s.plantEdgeFirst ? $" (working {WorldTrims.ThinRing} cells in from the edge)" : ""));
        s.corpseCleanupDays = IntSlider(l, s.corpseCleanupDays == 0 ? "Old wild animal corpse cleanup: off" : $"Old wild animal corpse cleanup: after {s.corpseCleanupDays} days", s.corpseCleanupDays, 0, 30,
            "Wild animal corpses older than this, off-screen, outside your home area and not reserved or designated are removed. 0 = off.");
        l.Label($"  Corpses removed so far: {WorldTrims.CorpsesRemoved:N0}");
        l.CheckboxLabeled("Aggressive world pawn mothballing", ref s.aggressiveMothball,
            "Off-map pawns (traders, raiders, visitors who left, faction members) are normally simulated every tick as long as they have any healing injury or illness. With this on, those that don't matter right now are frozen (\"mothballed\") like healthy ones: their wounds stay as they are while off-map. Never applied to faction leaders, kidnapped or player-faction pawns, quest pawns, caravans, transport pods, borrowed, teleporting or pregnant pawns. Applies at the game's next mothball check (every 15000 ticks) or when you press the button.");
        if (Current.ProgramState == ProgramState.Playing && s.aggressiveMothball)
        {
            if (l.ButtonText("Mothball eligible world pawns now"))
                lastAction = $"Mothballed {WorldPawnTrims.MothballNow()} world pawns.";
        }
        if (lastAction.Length > 0) l.Label(lastAction);

        Header(l, "Profiling");
        s.slowPathMs = IntSlider(l, s.slowPathMs == 0 ? "Slow path search log: off" : $"Log path searches slower than {s.slowPathMs} ms to slow_paths.csv", s.slowPathMs, 0, 100);
        l.Label($"  Slow searches logged: {SlowPathLog.Logged:N0}");
        l.Label("Profilers that are unticked here are not installed at all after a restart, so they cost nothing.");
        l.CheckboxLabeled("Write stats.csv and speed.csv every 5 seconds", ref s.writeStats);
        l.CheckboxLabeled("Profile plant ticks (profile_plants.csv)", ref s.profilePlants);
        l.CheckboxLabeled("Profile pawn ticks (profile_pawns.csv)", ref s.profilePawns);
        l.CheckboxLabeled("Profile map systems (profile_map.csv)", ref s.profileMap);
        l.CheckboxLabeled("Profile stat lookups (profile_stats.csv, small overhead)", ref s.profileStats);
        l.CheckboxLabeled("Profile world ticks + world pawn census (profile_world.csv, world_pawns.csv)", ref s.profileWorld);
        l.CheckboxLabeled("Profile per-frame map update incl. lighting (profile_frame.csv)", ref s.profileFrame);
        l.CheckboxLabeled("Profile turrets and combat (profile_combat.csv)", ref s.profileCombat);
        l.CheckboxLabeled("Detailed profiling timers (restart required, slows the game while on; times colonists only)", ref s.profileDetail);

        Header(l, "Self-test");
        if (Current.ProgramState == ProgramState.Playing && Find.CurrentMap != null)
        {
            if (l.ButtonText("Run self-test now (checks every optimization against vanilla on this map, writes selftest.txt)"))
                SelfTest.Run();
        }
        else l.Label("Load a save to run the self-test.");
        if (SelfTest.LastSummary.Length > 0) l.Label(SelfTest.LastSummary);

        Header(l, "Status");
        l.Label("Patches: " + Patches.Status);
        l.Label($"Wildlife LOD: {WildlifeLod.LightTicks:N0} light ticks (still), {WildlifeLod.LightTicksMoving:N0} (walking), {WildlifeLod.FullTicks:N0} full");
        l.Label($"Fast spawned-thing removals: {FastSpawnedRemove.FastRemovals:N0} ({FastSpawnedRemove.UnorderedRemovals:N0} instant). Fast list removals: {FastListRemove.FastHits:N0}, index rebuilds: {FastListRemove.Rebuilds:N0}");
        l.Label($"Work searches: {WorkSkip.Skipped:N0} work types skipped, {WorkSkip.Remembered:N0} remembered, memory reset by player orders {WorkSkip.Clears:N0} times");
        l.Label($"Reservations answered without scanning: {ReservationIndex.FastAnswers:N0}. Region moves skipped: {ColonyFast.RegionMovesSkipped:N0}. Beauty cells cached/computed: {ColonyFast.BeautyHits:N0}/{ColonyFast.BeautyMisses:N0}. Full storage cells skipped: {ColonyFast.StoreHits:N0}. Work candidates rejected before path check: {ColonyFast.WorkPrechecksRejected:N0}. Text sizes cached/measured: {TextCache.Hits:N0}/{TextCache.Misses:N0}");
        l.Label($"Fast ice: {FastIce.Ticks:N0} ticks, {FastIce.Visits:N0} cells visited, {FastIce.WarmSkips:N0} skipped (too warm to freeze)");
        l.Label($"Fast gas grid: {(FastGas.Owner.Length > 0 ? "handled by " + FastGas.Owner + ", " : "")}{FastGas.Ticks:N0} ticks, {FastGas.Visits:N0} gas cells visited. Extra world pawns mothballed: {WorldPawnTrims.ExtraMothballed:N0}");
        l.Label($"Path searches since launch: {Stats.LifetimeSearches:N0} (fast: {Stats.LifetimeFast:N0})");
        l.Label("Output folder: " + System.IO.Path.GetDirectoryName(Stats.FilePath));

        viewHeight = l.CurHeight + 40f;
        l.End();
        Widgets.EndScrollView();
    }
}
