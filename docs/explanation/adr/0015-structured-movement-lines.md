# 0015. Structured movement lines on WOD parts

- Status: accepted by the owner on 2026-12-06; one row per line is superseded by [0019](0019-sets-on-movement-lines.md) (one row per set); amended by [0053](0053-wod-libre-step-by-step.md) on 2026-12-19 (blocks of rounds, a buy-in and EMOM durations on movement lines)
- Date: 2026-12-06
- Issues: #91, #92, #93, #95, #96, #97, #98, #99, #102
- Supersedes: part of [0013](0013-one-movement-catalogue.md) ("Part movements are rows": a movement once per part, reps and loads only in the description)

## Context

M3.1 asks for a WOD to be entered as its movements with reps and quantities, instead of typed text (owner, 2026-12-06): "AMRAP 12' – 10 toes to bar, 12 power snatch @ 25 kg". The same movement can appear twice in a part (#91, Q15), a line can carry a load, calories, a distance or a box height (#92), a pair of bells (#93), and a rest can sit between movements (#95). ADR 0013 chose the opposite: one row per movement, nothing but the movement, everything else in the text.

## Decision

**A part's movements become ordered lines.** `part_movements` keeps one row per line, ordered by `position`, and drops the uniqueness of `movement_id` within a part. A line carries what the athlete did on it:

- optional `reps` (1 to 999), on the row;
- zero or more quantities, each a unit (`kg`, `cal`, `cal/h`, `m`, `cm`) and a value, at most one per unit, in a child table `part_movement_quantities`; a `kg` quantity has a `pair` flag (#93);
- a rest is a seeded movement that takes no reps and no quantities, only an optional duration on the row (#95).

**Text or lines.** An AMRAP, For Time or EMOM part needs its text, its lines, or both; neither is refused. The text stays as written; nothing is parsed (ADR 0008 is unchanged).

**Same editing model.** Lines and their quantities are part of the one session form, replaced with the parts on save (ADR 0006); adding, moving and removing a line are round-trip buttons (ADR 0002).

**Loads on lines are not records.** A `kg` on a line never creates a rep-max record and never changes a PR (ADR 0007).

## Alternatives considered

- **Quantities as columns on `part_movements`** (`load_kg`, `calories`, `distance_m`, …): no join, but one nullable column per unit, a new migration for each unit added, and the "one per unit" rule spread over columns. A child table keeps one row shape and one validation path.
- **Parse the text into lines** (ADR 0008): the owner wants to pick movements, not to have them guessed; parsing stays deferred.

## Consequences

- Migration: `part_movements` loses its `(part_id, movement_id)` unique index and gains `reps` and `rest_seconds`; `part_movement_quantities` is created (athlete-owned, ADR 0005). Existing rows keep working: no reps, no quantities.
- The session muscle load (ADR 0014) counts a movement once per part even when it has several lines, and ignores rest.
- `docs/reference/data-model.md` follows each story as it ships.
- The session list can show a part's lines on one line (#102).
