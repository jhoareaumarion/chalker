# 0028. Warm-up is on, for Strength and Renfo parts only

- Status: accepted by the owner on 2026-12-15; the decisions were confirmed on 2026-12-13 (#220); the choice and the dose of the warm-up are amended by [0074](0074-warm-up-of-unlocked-movements.md) for the app
- Date: 2026-12-13
- Issues: #220
- Supersedes: [0022](0022-warm-up-behind-a-switch.md)

## Context

[0022](0022-warm-up-behind-a-switch.md) put the warm-up flag of [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md) part B behind a switch, off by default. A planned Renfo (#204) is to start with a warm-up of the muscles it targets, so the notion is needed again. It is not wanted on a WOD: an AMRAP, For Time or EMOM is the work, not its preparation.

## Decision

**`Chalker__Features__Warmup` is `true` by default.** It still takes `true` or `false`, read once at startup.

**Only a Strength or Renfo part, and their sets, can be a warm-up.** The domain says so (`SessionPart.CanBeWarmup`).

| | Strength, Renfo | AMRAP, For Time, EMOM |
| --- | --- | --- |
| Session form | "Échauffement" on the part, "Éch." on each set | nothing |
| Session page and list | "(éch.)" after a set, "· échauffement" after the part type | nothing |
| Muscle map | flagged work counts nothing | every set counts, flagged or not |

The form's type is chosen on the page, without a round trip, so the style sheet hides the controls of the other types, as it does for their fields.

**The data stays, and no migration.** Flags saved on a WOD before the feature was turned off are kept and ignored; they ride along when the session is edited. Turned off with `false`, the switch behaves as in 0022.

**Movements to warm up with.** The catalogue gains Inchworm, Scap pull-up, Band pull-apart, Scap push-up, PVC pass-through, Dead bug, Glute bridge, Cossack squat and Wrist circles. `WarmupMovements` in the domain chooses, among these and the existing ones the owner listed, those that work a set of muscles. Proposing the warm-up part itself is #204.

## Alternatives considered

- **Drop the flags of WOD parts, by a migration or on save.** Nothing gains from losing what the athlete entered.
- **Refuse the flag in the database.** The check would fail on the flags already saved.
- **A list of warm-up movements in `movements.json`.** One reader, a list of 22 names: it lives with the function that uses it.

## Consequences

- A warm-up of a WOD is logged as its own Renfo part.
- Sessions with flags on Strength or Renfo parts saved earlier show them again, and their muscle maps lose that work. Flagged WOD parts count in full, as they have since 0022.
