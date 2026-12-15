# 0034. Training places from a seed file; a Renfo is proposed for what a place allows

- Status: accepted by the owner on 2026-12-15; the decisions were confirmed on 2026-12-14
- Date: 2026-12-14
- Supersedes: in [0016](0016-movement-implements-and-standard-values.md), the single `implement` of a movement, now a list, `implements`
- Extends: [0016](0016-movement-implements-and-standard-values.md), [0029](0029-planned-sessions-and-proposed-renfo.md)

## Context

A Renfo is done either at the athlete's home, with bodyweight only, or at CrossFit MVP, on the main floor or on the mezzanine. The mezzanine has limits: no barbell over 60 kg, no dropping, no wall ball target. The proposal of [0029](0029-planned-sessions-and-proposed-renfo.md) ignores where the session happens.

## Decision

**Places are seed data, held in memory.** `seed/places.json` lists places, each with one or more areas. An area has a `key` (unique across places), a `name`, the `implements` available there, and optionally `maxBarbellKg` and `noDrop`. A place with one area does not ask for the area. No table: athletes cannot add places.

| Area | Implements | Limits |
| --- | --- | --- |
| `home` (Chez moi) | `wall` | none |
| `mvp-floor` (CrossFit MVP, floor) | all | none |
| `mvp-mezzanine` (CrossFit MVP, mezzanine) | barbell, dumbbell, kettlebell, box, rings, pull-up bar, light, medium and heavy bands, wall, the four ergs, jump rope, PVC pipe | `maxBarbellKg: 60`, `noDrop: true` |

"Chez moi" is the home of whoever plans: one entry for all athletes, nothing stored per athlete.

**An area says what it offers, a movement what it needs.** No area lists forbidden movements, so a new movement is filtered with no change to the places. `seed/movements.json` changes as follows:

- new implements: `rower`, `ski-erg`, `bike-erg`, `echo-bike`, `jump-rope`, `pvc-pipe`, `wall-ball-target`;
- `Wall ball` needs `wall-ball-target` instead of `wall`;
- the ergs, the unders and `PVC pass-through` get their implement, and `Farmer carry` gets `kettlebell`, since each has none today and would pass for bodyweight;
- a new `drop` flag on movements whose bar is dropped: the clean and snatch families (not `Sots press`), `Push jerk` and `Split jerk`.

**One pure rule in the domain.** A movement can be done in an area when all of these hold:

- every implement it needs is there (a lift needs `barbell`, as in the equipment list);
- it is not a `drop` movement, or the area allows dropping;
- the barbell load proposed for it is at most `maxBarbellKg`. A movement with no proposed load passes.

A movement over the maximum is left out rather than lightened, which would change what the set trains. The rule applies to what Chalker proposes: the proposal, a movement drawn again and the warm-up. It does not restrict what the athlete types in the form.

**Bodyweight movements are a fallback.** An entry of a skill's `supportedBy` may carry `"fallback": true`. For each skill, the planner takes the normal movements that can be done in the area, and only when none is left, the fallback ones that can. A fallback never completes a short session.

**A session records its area** in a nullable column, `sessions.area_key`, from which the place follows. Sessions saved before have none, and nothing is filtered for them. A key is never renamed or removed; an unknown key counts as none.

## Alternatives considered

- **A list of forbidden movements per area.** Every new movement would have to be checked against every area.
- **A `bodyweight` flag on movements.** It could not express rings, a box or a wall ball target.
- **Places as tables.** Needed only if athletes create places; nothing asks for that.
- **Fallbacks always in the pool.** They would displace loaded movements at CrossFit MVP.

## Consequences

- At home, 31 of the 34 skills have no supporting movement today besides `Farmer carry`, which needs a weight. Fallback movements must be added and signed off before "Chez moi" is useful.
- The equipment list of a Renfo (#295) shows the new implements, which need French names.
- A skill with one poor bodyweight movement, such as `Standing calf raise`, gets no fallback.
