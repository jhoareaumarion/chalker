# 0036. Estimated muscle fatigue over the last 7 days

- Status: accepted by the owner on 2026-12-14; the place of the map on the home page is amended by [0039](0039-muscle-review.md): it moves to the detail view; amended on 2026-12-25 (owner, #1267): the half-life is 1 day in the app, the site keeps 1.5, and the decision stands
- Date: 2026-12-14
- Issues: #374
- Builds on: [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md)

## Context

The owner wants the home page to show which muscles are still fatigued from recent training. No validated model of the fatigue of a muscle over several days was found ([research](../../reference/muscle-fatigue.md)). The session map already gives each muscle a score.

## Decision

The home page shows a body map titled "Fatigue estimée". For each muscle:

`fatigue = Σ session score × 0.5 ^ (days since the session / half-life)`

- **Session score:** the one of ADR 0020, before it is turned into a level, with the athlete's records as of the session's date. Warm-up work, Free-form parts and planned sessions count nothing.
- **Days:** calendar days, today counting 0. Today and the 6 days before count.
- **Levels:** "Élevée", "Modérée" and "Légère" from fixed thresholds; below the lowest, a muscle is not coloured.
- **Derived** on each view; nothing is stored.

The half-life and the thresholds are conventions the owner accepted as a starting point, expecting to revisit them. They are constants of `MuscleFatigue` in the domain. The thresholds start equal to those of the session map but are its own, so that tuning the fatigue does not change the maps of past sessions.

Changing a value does not need a new ADR: it follows [Tune the fatigue estimate](../../how-to/tune-the-fatigue-estimate.md), which records it in the [history of the values](../../reference/muscle-fatigue.md#values). Changing the method (the formula, what counts, per-athlete values) does.

## Alternatives considered

- **Sum of the sets of the week, without decay.** It says what was trained, not what is still fatigued: yesterday and 6 days ago weigh the same.
- **The Banister or a compartment model.** Fitted to whole-body performance or to a single isometric effort, with parameters Chalker cannot measure.
- **Values in the configuration.** No one needs to change them without a release, and the history would be lost.

## Consequences

- The estimate overstates the fatigue after sets far from failure, and does not tell a set at failure from one 4 reps short of it.
- It is not a measurement: the card says so.
- Changing the factors of ADR 0020 or the muscle levels of the catalogue also changes the fatigue.
