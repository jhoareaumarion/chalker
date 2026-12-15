# 0016. Movement implements, standard values and athlete defaults

- Status: accepted by the owner on 2026-12-06; the single `implement` is superseded by [0034](0034-training-places.md): a movement lists its `implements`, and the "×2" toggle and the standard values follow the dumbbell, kettlebell or box among them
- Date: 2026-12-06
- Issues: #92, #93, #97, #98, #99
- Extends: [0007](0007-catalogues-and-derived-state.md) and [0013](0013-one-movement-catalogue.md) (seed rules unchanged)

## Context

M3.1 makes the session form depend on what a movement is done with:

- the unit pre-selected for a quantity (#92: `cal` on an erg, `m` on Run, `cm` on a box, `kg` on bells and lifts);
- the "×2" pair toggle on dumbbell and kettlebell loads (#93);
- the one-tap standard values: box 50/60/75 cm, dumbbell 10 to 22,5 kg, kettlebell 4 to 32 kg (#97);
- each athlete's default box height, dumbbell and kettlebell (#98).

Some of these movements are already seeded (Devil press, the kettlebell swings, Box jump over), and the `migrate` step never updates a seeded row (ADR 0007).

## Decision

**The implement and default unit are seed data held in memory, not database columns.** `seed/movements.json` gains an optional `implement` (`dumbbell`, `kettlebell`, `box`) and an optional `unit` (`kg`, `cal`, `cal/h`, `m`, `cm`) per movement. They are loaded with the muscle levels at startup and found by `name_key`, exactly like those levels (ADR 0013). So existing seeded movements get them without updating a row, and the "insert missing names only" rule stands. A movement an athlete added has neither.

**The standard values are constants in the domain.** Three short fixed lists, changed by a pull request like the seed. They are not stored per line: a line stores the number chosen, so changing a list later changes no logged session (#97 keeps an off-list value as an extra choice).

**Athlete defaults are three columns on `athletes`**: `default_box_cm`, `default_dumbbell_kg`, `default_kettlebell_kg`, not null, with the defaults 60, 12.5 and 12. They are read when a quantity is added in the form, never copied back into logged sessions.

## Alternatives considered

- **Implement as a column on `movements`.** Queryable, but it needs a data migration for the movements already seeded, and a second source of truth next to the seed file.
- **A settings table (key/value) for athlete defaults.** More general than three known values need.

## Consequences

- The seed test checks that every `implement` and `unit` is one of the allowed values.
- One migration adds the three athlete columns with their defaults; existing athletes get them.
- The "×2" toggle (#93) and the standard choices (#97) show only for seeded movements with an implement.
