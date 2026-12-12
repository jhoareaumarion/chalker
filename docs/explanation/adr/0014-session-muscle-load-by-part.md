# 0014. Session muscle load: each part counts once, levels relative to the session

- Status: superseded by [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md); accepted by the owner on 2026-12-06
- Date: 2026-12-06
- Issues: #61
- Supersedes: the "Session muscle map, derived" paragraph of [0013](0013-one-movement-catalogue.md); the rest of 0013 stands

## Context

ADR 0013 gave each muscle of a session the highest level that any of its movements gives it. One movement that works a muscle strongly is enough to make it principal. On the sample session (Back squat; Power clean; Thruster and Pull-up; Pull-up and Push-up), 9 of the 13 muscle groups came out principal and none as support: on a full session the map said "everything". The owner chose, out of three rules compared on that session, the one below (2026-12-06).

## Decision

The session's worked muscles are still derived on each view and never stored, from the same levels (3 principal, 2 secondary, 1 support).

1. **Each part counts once.** A Strength part counts its lift; an AMRAP, For Time or EMOM part counts its listed movements; a Free-form part, or a part without movements, counts nothing.
2. **A part's weight is shared between its movements.** Each movement adds its level divided by the number of movements in the part, to each muscle it works. A movement without levels (added by an athlete) adds nothing but still takes its share.
3. **Levels are relative to the session.** With *top* the highest muscle score of the session, a muscle is principal if its score is above two thirds of *top*, secondary if above one third, otherwise support. A muscle no movement works is not shown.

With strict thresholds, a session with one movement shows exactly that movement's levels; this is checked for every catalogue entry. On the sample session the rule gives principal: quadriceps, glutes, lower back, trapezius; support: triceps; the other eight groups secondary.

## Alternatives considered

- **Highest level per muscle (ADR 0013).** Saturates as soon as a session has a few parts.
- **Sum of levels across movements, without the per-part share.** 7 principal on the sample: a part with many movements weighs more than a heavy single lift.
- **Weighting by time or volume** (part duration, sets, reps and loads). Closer to the real load, but Free-form parts have no duration and the owner kept reps and loads out of the movement list (#60).

## Consequences

- The map shows how the session spread its work, not absolute load. Two sessions' maps are not comparable to each other.
- Adding or removing one movement can change other muscles' levels, because the levels are relative. Nothing is stored, so nothing needs repair.
- The rule lives in one pure domain function, unit-tested with the sample session and the single-movement case.
