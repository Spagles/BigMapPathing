# Big-map pathfinding mod: findings (RimWorld 1.7.5021 rev1365, Waylith)

## Environment
- Game: 1.7 beta on Waylith engine. Runs on a custom .NET 10 CoreCLR (`10.0.15-waylithclr.dev`), with Unity APIs stubbed (`UnityStubs.dll`). Modern JIT, real threads, SIMD available.
- Harmony is supported (runtime config has lax dynamic-method flags; Harmony mod lists 1.7). Prepatcher compat shim present.
- 96 active mods. Pathing-relevant: Combat Extended, Pick Up And Haul, Project RimFactory (+Drones), Deep And Deeper, Mines 2.0, Vanilla Gravship Expanded, GrimWorld 40k, Dubs Performance Analyzer.

## Decompiled source
- Clean ILSpy export (net10.0, C# 14) at `D:\Rimworld Mod claude project Decompiled files 1.7 beta`.

## How 1.7 pathfinding works
- `Verse.PathFinder` queues `PathRequest`s; `PathFinderTick` does: ForceCompleteScheduledJobs → GatherData → ScheduleGridJobs → ScheduleBatchedPathJobs. Results from a tick are force-completed at the start of the next tick, so a long search can still stall the main thread.
- `FindPathNow` still exists as a synchronous path.
- `PathFinderJob.Execute` = plain cell-level A* over a `connectivity` bit grid plus cost grids. No region/hierarchical guidance.
- Heuristic: octile distance × 13 × `heuristicStrength` (colonists 1.0, animals 1.75, AI pawns scale with distance). Step cost = pawn ticks per move + terrain. (v0.10 found this fixed 13 floods the map for slow pawns.)
- Fixed cost per search: `calcGrid.Clear()` wipes a node array the size of the whole map at the start of every path (16 MB at 1000×1000). (Fixed in v0.1.)
- Unreachable targets flood the whole connected area. (In practice none of the slow searches were unreachable.)
- Closed nodes can be reopened (0.8×cardinal tolerance).
- Reachability is region-based BFS + `ReachabilityCache`.

## Tooling notes
- Workspace can't reach NuGet or the ILSpy GitHub repo. Decompiled C# comes from the user's ILSpy export; IL inspection with `Tools/*.py` (dnfile/dncil).
