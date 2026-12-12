# 0020. Session muscle load by hard sets, and one shared estimate of the 1RM

- Status: proposed
- Date: 2026-12-12
- Issues: #61, #138
- Supersedes, once accepted: [0014](0014-session-muscle-load-by-part.md)

## Context

The owner compared the map of one session (4 rounds of 12 cleans at 25 kg, 12 strict presses at 30 kg and a 30 s hollow hold) with Strava's and found Chalker's unrealistic: every muscle group was coloured, with the trapezius, glutes and lower back on top. ADR 0014 ignores sets, reps and loads, colours every muscle a movement only supports, and ranks muscles against the session's own highest score. Reps, loads (#92) and sets (#138) are now recorded.

The owner also wants the 1RM, recorded or estimated, to be usable outside the muscle map, first on the session detail.

## Decision

Part A does not depend on part B and can be built first.

### A. One estimate of the 1RM, in the domain

`Chalker.Domain` holds the only implementation. Every view that shows or uses a 1RM calls it. Nothing is stored.

```csharp
public enum OneRepMaxSource { Recorded, FromThreeRepMax, FromFiveRepMax }

/// Record is the rep-max record the value comes from (its date and load).
public sealed record OneRepMax(decimal LoadKg, OneRepMaxSource Source, RepMaxRecord Record);

public static class OneRepMaxes
{
    /// records: one athlete's records of one lift, any rep counts. Null when none applies.
    public static OneRepMax? Of(IEnumerable<RepMaxRecord> records, DateOnly asOf);
}

public static class SetEffort
{
    /// 100 * loadKg / max.LoadKg, not rounded. Null when loadKg is 0.
    public static decimal? PercentOfMax(decimal loadKg, OneRepMax max);

    /// Null when loadKg is 0.
    public static int? RepsInReserve(int reps, decimal loadKg, OneRepMax max);
}
```

Rules:

1. **As of a date.** Only records performed on or before `asOf` count. A view of a session passes the session's date, so a later record does not change what an old session shows.
2. **Source, in this order:** the PR (`PrRules.CurrentPr`) at 1 rep; else the PR at 3 reps × 1.08; else the PR at 5 reps × 1.15.
3. **Same lift only.** A hang power clean gets nothing from a clean record.
4. **Reps in reserve.** Possible reps are `30 × (max / load − 1)` (Epley, inverted), rounded to the nearest whole number, at least 1 when the load is not above the max, and 0 above it. The reserve is possible reps minus reps done, never below 0.
5. **Where it applies:** Strength sets, and sets of a movement line whose movement is a lift with a kg load. Not to a "×2" load, and not to the load of a whole WOD part.
6. **In the interface**, an estimate is marked as one and names its source (from a 3RM or 5RM). `LoadKg` is returned unrounded; views round it to 0.5 kg.
7. **Whose records:** always those of the athlete who did the session (ADR 0005).

### B. Muscle load of a session

The session's muscles are still derived on each view.

**Muscle factor:** principal 1, secondary 0.5, support 0. The catalogue keeps its three levels, and the card of a lift still shows all of them.

**Effort factor of a set**, from the reps in reserve:

| Reps in reserve | Factor |
| --- | --- |
| 0 to 4 | 1 |
| 5 to 10 | 0.5 |
| more than 10 | 0.25 |

It is 1 when the reserve is unknown: no record, no reps, no load, or bodyweight.

**Sets counted.** "Times" is the part's count (#101).

| Part | Sets |
| --- | --- |
| Strength | each set × times |
| Renfo | each set of a line × times |
| AMRAP, For Time, EMOM | a budget of one set per 2 minutes of the part (duration; time or cap; interval × count), × times, shared equally between its movements |
| Free-form, rest line | none |

In the budgeted parts, a movement's effort factor is the mean of its sets' factors. A movement without levels adds nothing but keeps its share.

A muscle's **score** is the sum over sets of muscle factor × effort factor.

**Warm-up is excluded.** A part, or a single set of a Strength part or movement line, can be marked as warm-up (`is_warmup`, false by default). Marked work counts nowhere in the map.

**Fixed thresholds**, so that a light session looks lighter than a heavy one:

| Score | Level |
| --- | --- |
| 5 or more | principal |
| 3 to under 5 | secondary |
| 1 to under 3 | support |
| under 1 | not shown |

**Catalogue.** Levels are reviewed movement by movement with these factors in mind, and missing core holds are added. First values: clean, glutes principal; quads, hamstrings, traps, erectors and delts secondary. Strict press, delts principal; triceps and abs secondary. Hollow hold (new), abs principal.

For the session above without any record: delts and abs 6, glutes 4, and quads, hamstrings, traps, erectors and triceps 2.

## Evidence and conventions

Counting an indirect set as half a direct one fits pooled hypertrophy results better than counting it fully or not at all (Pelland et al., dose-response meta-regression). Across loads, growth is similar when sets are taken close to failure, which is why the load is used to estimate effort and is not a weight by itself.

The rest is convention, to be tuned on real sessions: the 3RM and 5RM coefficients (between the usual formulas and percentage tables), the effort bands, the WOD budget, the thresholds and the catalogue values. The research measures growth over weeks, not the load of one session, and was read from summaries. No validated per-muscle method was found for mixed WODs. The rep-max formulas are least reliable at high reps and were not found validated on the Olympic lifts.

## Alternatives considered

- **Keep 0014 and only retune the catalogue.** Sets and effort would still not count.
- **Weight by load or volume (kg × reps).** A heavy lower-body lift would hide everything else, and load alone does not measure effort.
- **Levels relative to the session.** A session of 3 sets and one of 30 look alike.
- **Store the estimate.** It would need repair each time a record is added or corrected.

## Consequences

- Maps of past sessions change. Two sessions' maps become comparable.
- A short or light session can show no principal muscle, or no map at all.
- A single movement no longer shows exactly its catalogue levels.
- Adding or correcting an old record can change the maps of later sessions.
- A recorded 1RM wins even when a heavier 3RM suggests a higher one.
- The sessions list draws many maps: it loads the athlete's records once, not per card.
- Part B needs the `is_warmup` columns, form controls for them, and `data-model.md` updated in the same change. Part A needs no migration.
