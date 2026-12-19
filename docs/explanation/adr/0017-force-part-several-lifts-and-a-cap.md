# 0017. A Force part holds several lifts and a time cap

- Status: accepted by the owner on 2026-12-06; amended by [0053](0053-wod-libre-step-by-step.md) on 2026-12-19 (a prescribed % of 1RM on a set)
- Date: 2026-12-06
- Issues: #103 (#43, #44, #61)
- Supersedes: part of [0013](0013-one-movement-catalogue.md) (a Strength part's single `movement_id`)

## Context

The owner, 2026-12-06: a Force part is a block where the athlete looks for a maximum load on a set of lifts, within a time cap. It can hold several lifts, each with its own sets and reps; the cap is required; the score is the heaviest load for each lift. Today a Strength part has exactly one lift (`session_parts.movement_id`), no cap and no score. No Force part has been saved yet.

## Decision

**Each set names its lift.** `strength_sets` gains `movement_id` (a lift, required) and `session_parts.movement_id` is dropped. A part's lifts are the distinct lifts of its sets, in the order of their first set. At least one set, 20 sets per part in all.

**The cap reuses `cap_seconds`**, already on `session_parts` for For Time, required for `strength` (0:01 to 120:00).

**The score is derived, never stored**: for each lift, its heaviest load among the part's sets. Strength sets still create no rep-max record (#43); a PR suggestion (#44) is offered per lift.

**Muscle load** (ADR 0014): the part's movements are its distinct lifts.

## Alternatives considered

- **A `strength_lifts` table between the part and its sets.** It would give a lift its own row and order, at the cost of a table and a join that nothing needs: the order of first sets is enough.

## Consequences

- The migration adds and fills `strength_sets.movement_id` from the part, then drops the part column. The check constraints on `session_parts` change for `strength`.
- `data-model.md`, the score summary and the muscle-load rows follow.
