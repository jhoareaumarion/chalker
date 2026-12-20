# 0055. The muscle load of a WOD counts the work done, not its duration

- Status: proposed on 2026-12-20; the points for the owner are at the end
- Date: 2026-12-20
- Issues: none yet
- Amends, once accepted: [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md) (the sets counted for an AMRAP, a For Time and an EMOM, and their effort factor)
- Builds on: [0015](0015-structured-movement-lines.md), [0053](0053-wod-libre-step-by-step.md)

## Context

ADR 0020 gives an AMRAP, For Time or EMOM part one set per 2 minutes, shared equally between its movements. The owner asked on 2026-12-20 whether the volume of each exercise counts. In these parts it does not:

- **Reps, calories and metres are ignored.** Cindy scores the same with 8 rounds or 25. Reps only reach the effort factor, for a lift with a load and a known 1RM.
- **A slower For Time scores more.** Fran in 9 minutes gives 2.25 times the score of Fran in 4, for the same work.
- **Rounds, blocks and the buy-in are ignored.** A movement done once weighs as much as one done every round.
- **Bodyweight work always counts as a hard set.** Without a 1RM the effort factor is 1, so an air squat weighs more than a light thruster whose 1RM is known.

The estimated fatigue ([0036](0036-estimated-muscle-fatigue.md)) and the muscle review ([0039](0039-muscle-review.md)) are sums of these scores, so they carry the same faults.

The [research](../../reference/wod-muscle-load.md) found no published way to turn the reps of a mixed WOD into sets. What follows is a convention.

## Decision

In an AMRAP, For Time or EMOM part, each movement counts **equivalent hard sets**:

`sets = amount done ÷ amount of one hard set`

They replace both the time budget and the effort factor of these parts. The muscle factors (1, 0.5, 0), the session thresholds (5, 3, 1), and the Strength, Renfo and Free-form parts do not change. Nothing is stored.

### The amount done

Per line, in the unit it already counts in (`PartMovement.Count`): calories, metres or seconds, else reps. All the sets of a line add up, so 21-15-9 is 45. A movement on several lines adds them.

| Part | Amount of a line |
| --- | --- |
| AMRAP | its amount × complete rounds, plus what was done of it in the last round (`LastRoundReps`). When only the total of extra reps is known, they are given to the lines in order. A buy-in counts once. In a single movement in max reps, the score is the amount |
| For Time, finished | its amount × the rounds of its block × times |
| For Time, capped | the same, less the reps missing, taken from the end; or the reps done at the cap, taken from the start |
| EMOM | its amount × times: its sets already cover all the intervals. A result that differs from their sum is not shared out |

### The amount of one hard set

1. **A lift with a load in kg and a known 1RM:** the possible reps at that load (ADR 0020, rule 4), from 1 to 40. Epley's formula is not reliable for light loads, hence the upper limit. As today, a "×2" load is not used.
2. **Any other movement:** a value in the movement seed, per unit it can be counted in. The first values, all conventions:

| Movement | One hard set |
| --- | --- |
| Pull-up, toes-to-bar | 10 reps |
| Push-up, kettlebell swing, wall ball | 20 reps |
| Air squat | 40 reps |
| Lift without a known 1RM | 15 reps |
| Run | 400 m |
| Row erg, ski erg | 500 m or 25 cal |
| Hold | 45 s |

Cardio values are about 2 minutes of work, so they keep the rate of ADR 0020. The story that builds this fills in every movement of the catalogue, and a test refuses a movement without a value.

### When the amount is not known

A movement without an amount, such as a line without reps or one of an EMOM done in turn, keeps the rule of ADR 0020: its equal share of the time budget, times its effort factor. The other movements of the part count by their amount.

## What it changes

Sets per movement, computed with the values above. The examples assume a thruster 1RM of 80 kg and a clean and jerk 1RM of 100 kg. "Shared" is the second alternative below.

| WOD | Movement | Today | Shared | Proposed |
| --- | --- | --- | --- | --- |
| Cindy, 8 rounds | Pull-up / push-up / air squat | 3.3 / 3.3 / 3.3 | 3.6 / 3.6 / 2.7 | 4.0 / 4.0 / 3.0 |
| Cindy, 15 rounds | same | 3.3 / 3.3 / 3.3 | 3.6 / 3.6 / 2.7 | 7.5 / 7.5 / 5.6 |
| Cindy, 25 rounds | same | 3.3 / 3.3 / 3.3 | 3.6 / 3.6 / 2.7 | 12.5 / 12.5 / 9.4 |
| Fran, 4:00 | Thruster 43 kg / pull-up | 0.3 / 1.0 | 0.6 / 1.4 | 1.7 / 4.5 |
| Fran, 9:00 | same | 0.8 / 2.3 | 1.3 / 3.3 | 1.7 / 4.5 |
| Grace, 3:00 | Clean and jerk 61 kg | 1.5 | 1.5 | 1.6 |
| Helen, 11:00 | Run / swing / pull-up | 1.8 / 1.8 / 1.8 | 1.7 / 1.8 / 2.0 | 3.0 / 3.2 / 3.6 |
| Murph, 45:00 | Run / pull-up / push-up / air squat | 5.6 each | 5.1 / 6.3 / 6.3 / 4.8 | 8.0 / 10.0 / 10.0 / 7.5 |

For Cindy at 15 rounds, the principal muscles go from the pecs alone to the pecs, lats, biceps, triceps and quads.

**A check against ADR 0020.** Entered as a Renfo, with the reserve known, 15 sets of 5 pull-ups out of 10 possible would have 5 in reserve and count 15 × 0.5 = 7.5. The push-ups, 10 out of 20, also give 7.5. The proposal gives the same. The two rules part for very easy sets: 15 sets of 15 air squats out of 40 give 3.75 there and 5.6 here.

## Alternatives considered

- **Keep the time budget.** Simple and needs no values, but has the faults above.
- **Share the time budget by the work of each movement.** The balance between movements becomes right and the totals stay moderate. The score still ignores the rounds done and still rewards a slow For Time.
- **Count each round as a set**, then apply 1 and 0.5 as Strava does with sets. 5 pull-ups would weigh as much as 15, and Strava does not say how it counts a WOD.
- **Weight by kg × reps.** Already refused in ADR 0020; bodyweight work has no load.
- **A hard set per athlete**, from a max of pull-ups or push-ups. Closer to the truth, but Chalker does not record these. It can replace the seed value later without changing the formula.

## Consequences

- Maps, fatigue, volume and priorities of past sessions change at once, since nothing is stored.
- Most WODs with many reps score higher. One Cindy of 15 rounds would pass the weekly volume of 10 for the pecs (11.2), so the thresholds of 0036 and 0039 need checking on real sessions before release.
- The seed gains about 190 values to choose and maintain.
- A value suits an average athlete: work is understated for a beginner whose max is 4 pull-ups, and overstated for one who does 30.
- A dumbbell, kettlebell or wall ball counts the same whatever its load, as do scaled loads without a known 1RM.
- Rest is not seen: 100 reps in 5 minutes or in 20 score the same. The session's RPE ([0037](0037-session-rpe.md)) stays the place for how hard it felt.

## For the owner

1. **The formula:** the work done (proposed), or the time budget shared by work, which is more moderate.
2. **The first values**, above all 10 pull-ups, 20 push-ups and 40 air squats.
3. **Thresholds:** compare both rules on your own past sessions before changing those of the fatigue and the volume (proposed), or change them together with the formula.
