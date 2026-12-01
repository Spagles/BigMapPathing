# Plant and pawn profiling history (2026-11-30, 1000×1000 save)

## Plants (v0.2–v0.4)
- ~310k plants; healthy plant long-tick ≈ 5–6 µs → ~0.9 ms per game tick, no single hot spot.
- Seasonal die-off: each plant death cost ~19 ms in vanilla.
  - Cause 1: `ListerThings.RemoveSwap` → `list.IndexOf` over ~300k entries. Fix v0.3 (FastListRemove, position index, self-healing). Thing.Destroy 19 → 4.9 ms, TPS 97 → 116.
  - Cause 2: `map.spawnedThings` removal (`ThingOwner<T>.Remove` → generic `LastIndexOf`, 98.5% of the rest). Fix v0.4 (reference scan), later v0.9 unordered swap via the same index. Destroy ~0.25 ms, TPS 116 → 136.

## Pawns (v0.5–v0.7)
- 1.7: `Tick()` every tick; `TickInterval(delta)` every clamp(UpdateRateTicks, 1, 15) ticks (animals 15). Job expiry and think checks live in TickInterval.
- ~757 wild animals were ~80% of pawn cost (~2.0–2.5 ms/tick root-only).
- Wildlife LOD v0.6.1 "light ticks" (off-screen calm healthy wild animals: full tick every N, otherwise TickRare on its hash, jobs, blood rain): night TPS ~163 → ~191.
- v0.7 extended to walking animals (PatherTick every tick).
- Detailed timers inflate costs ~2×; use root-only numbers for totals.

## Colonists (v0.13 deep dive, 2026-12-01)
- Finding a job ≈ 8 ms per call (TryFindAndStartJob), of which JobGiver_Work ≈ 4 ms: ~48 work givers each run ClosestThingReachable (~45 µs) / ClosestThing_Global (~70 µs), ~600 IsForbidden checks per search.
- Mood NeedInterval ~380 µs/call (UpdateAllMoodThoughts ~280 µs), beauty ~285 µs/call.
- → v0.14 work search memory.

## World pawns
- 0 alive / 27 mothballed on this save; world tick ~0.1 ms. Aggressive mothballing (v0.10, opt-in) exists for long campaigns.
- Reviewed: Placebo (XML: every HediffDef alwaysAllowMothball), Performance Esmolas (whitelist postfix on DefPreventingMothball).
