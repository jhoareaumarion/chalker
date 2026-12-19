# 0019. A movement line holds several sets

- Status: accepted by the owner on 2026-12-15; at acceptance, its consequence on muscle load was brought into line with [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md), accepted the same day; amended by [0053](0053-wod-libre-step-by-step.md) on 2026-12-19 (blocks of rounds, a buy-in and EMOM durations on movement lines)
- Date: 2026-12-12
- Issues: #138
- Supersedes: part of [0015](0015-structured-movement-lines.md) (one row per line)

## Context

The owner, 2026-12-12: each set of a movement is recorded on its own, with its reps and its load or quantity, on every block that lists movements. Sets of time (a plank of 45 s, then 30 s) are recorded in seconds or minutes.

## Decision

**A row of `part_movements` is one set of a line.** The rows of a line share `position` and `movement_id` and are ordered by the new `set_position`. Quantities stay in `part_movement_quantities`, per row. A set added to a line starts with the unit and the "×2" of the last one. The form asks for them once for the line, and for each set only when the sets already differ (#173). A rest line is one row.

`s` and `min` join the units of a quantity.

## Alternatives considered

- **A `part_movement_sets` table under the line.** It names things better, but moves `reps` and the quantities of every existing line to the new table for no new behaviour.

## Consequences

- The migration only adds `set_position` (0 for existing rows, each a line of one set), widens the unique index and the unit check.
- Code that reads lines groups the rows by `position` (`SessionPart.Lines()`).
- Muscle load ([0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md)) counts each set of a line; a rest line counts nothing.
