# Other performance mods reviewed (2026-11-30)

| Mod | Workshop | Version | License | Source shipped |
|---|---|---|---|---|
| Performance - Slower Pawn Tick Rate | 3524116050 | 1.6, 1.7 | none found | yes |
| Performance Esmolas | 3676343434 | 1.6, 1.7 | none found | yes |
| Missile Girl - Performance Mod (RocketMan fork) | 3712928623 | 1.6 only | EPL-2.0 | yes |
| RimWorld Loading Optimizer (RLO) | 3817423183 | 1.6, 1.7 | MIT | no (DLL) |
| [WG] WOWGAG's Performance Patch | 3797541313 | 1.6, 1.7 | none found | no (DLL) |
| Overclock | 3828406061 | 1.7 | none found | no (DLL) |

Ideas only were taken from these mods; all BigMapPathing code is our own.

- **Slower Pawn Tick Rate**: multiplies `UpdateRateTicks`, caps `MaxTickIntervalRate` at 60.
- **Performance Esmolas**: world-pawn mothball whitelist, meditation/ideology throttles, stat cache throttles, plant sway, containers.
- **MissileGirl / RocketMan**: Gagarin (XML caching, load time), adaptive stat caching, Proton (alerts), Soyuz (world pawns), small memoizations, corpse tracker.
- **RLO**: load time only (patch operations, texture prefetch, cached atlases, freed textures, sound streaming). Recommended alongside, nothing to merge for TPS.
- **WOWGAG**: GUI text measurement cache, off-screen culling, dropdown caches; Tick tab of intervals (ticks-per-frame regime, off-screen pawn interval, mothball/gas/storage/mood/beauty/plant/world-component intervals, etc.).
- **Overclock**: exact optimizations (work-scan check order, storage cell skips, full-storage cache, reservations by target, beauty cell cache, mood lookup set, region move skip, world-pawn quest check, gasGridFast, iceSteadyFast, TickMemo), faster top speeds, experimental parallel pawn ticks (not vanilla-identical).

## Integrated in BigMapPathing
- v0.11: adjustable top speeds, fast ice (taken further), off-screen slow updates for visitors/colony animals, `[idea]` timers.
- v0.12: reservation index, region move skip, beauty cell cache, full storage cell skip, mood lookup set, validity-before-reachability, UI text cache.
- v0.13.1: never slow down for events.
- Not done: GUI off-screen culling (Waylith GUIClip semantics unclear), world-pawn quest check (no live world pawns on this save), parallel pawn ticks.
