# Movements that support each lift

Research on the movements a Renfo proposes to raise the PR of a lift, as `supportedBy` does for a skill ([ADR 0026](../explanation/adr/0026-movements-that-support-a-skill.md), #525, epic #524). Proposed on 2026-12-16, not yet signed off by the owner. It is in the seed since #527 ([ADR 0046](../explanation/adr/0046-renfo-for-a-lift-pr.md)), except for the four pause variants, which the owner left out on 2026-12-16 (no training study shows that they raise a 1RM more than the lift itself): they are not added, and the next support of each list moved up.

Almost every link rests on coaching or on anatomy. Few training studies measure the 1RM of a lift after training another movement, and none was found for the Olympic lifts, the jerks or the strict press. The search was not systematic.

## Supports of each lift

In order, the most useful first. Format: movement (level, evidence code of `supportedBy`). **Bold** marks a movement to add to the catalogue ([below](#movements-to-add)); the others are in `seed/movements.json` under that exact name. Each code is explained in [What the codes rest on](#what-the-codes-rest-on); the bracketed references are the [sources](#sources).

### Squat and hinge

| Lift | Supports |
| --- | --- |
| Back squat | **Pause back squat** (principal, coaching), Front squat (principal, emg), DB Bulgarian split squat (secondary, weakTraining), Romanian deadlift (secondary, inference), Hip extension (support, inference), Plank (support, inference) |
| Front squat | **Pause front squat** (principal, coaching), Back squat (principal, emg), DB Bulgarian split squat (secondary, weakTraining), Front rack hold (support, inference), Arch hold (support, inference) |
| Overhead squat | Front squat (principal, coaching), **Pause overhead squat** (principal, inference), Overhead hold (secondary, inference), Sots press (secondary, inference), Overhead lunge (secondary, inference), PVC pass-through (support, inference) |
| Thruster | Front squat (principal, inference), Push press (principal, inference), Strict press (secondary, inference), Wall ball (secondary, inference), Front rack hold (support, inference) |
| Deadlift | **Paused deadlift** (principal, coaching), Romanian deadlift (principal, emg), Back squat (secondary, weakTraining), Hip thrust (secondary, weakTraining), Farmer carry (support, emg), Barbell row (support, inference), Hip extension (support, inference) |
| Sumo deadlift | Deadlift (principal, emg), Back squat (principal, emg), Hip thrust (secondary, inference), Romanian deadlift (secondary, inference), Cossack squat (support, inference), Farmer carry (support, emg) |
| Romanian deadlift | DB Single-leg Romanian deadlift (principal, inference), Deadlift (principal, inference), **Nordic hamstring curl** (secondary, weakTraining), Hip thrust (secondary, emg), Hip extension (secondary, inference), Barbell row (support, inference), Farmer carry (support, inference) |
| Hip thrust | Back squat (principal, weakTraining), Romanian deadlift (secondary, emg), Glute bridge (secondary, inference), Deadlift (secondary, inference), DB Bulgarian split squat (secondary, inference), Plank (support, inference) |

### Presses and jerks

| Lift | Supports |
| --- | --- |
| Bench press | **Close-grip bench press** (principal, emg), DB Bench press (principal, weakTraining), **Pin press** (secondary, weakTraining), Incline bench press (secondary, emg), Bar dip (secondary, inference), **DB Overhead triceps extension** (secondary, weakTraining), Barbell row (support, inference) |
| Strict press | DB Strict press (principal, emg), Strict handstand push-up (principal, inference), Push press (secondary, coaching), Incline bench press (secondary, inference), Bar dip (secondary, inference), Overhead hold (support, inference), Hollow hold (support, inference) |
| Push press | Strict press (principal, inference), **Jerk dip squat** (principal, coaching), Front squat (secondary, emg), Push jerk (secondary, emg), Strict handstand push-up (secondary, inference), Front rack hold (support, inference) |
| Push jerk | Push press (principal, emg), **Jerk dip squat** (principal, coaching), Strict press (secondary, inference), Front squat (secondary, inference), Overhead squat (secondary, inference), Overhead hold (support, inference) |
| Split jerk | Push press (principal, emg), **Jerk dip squat** (principal, coaching), Strict press (secondary, inference), Back squat (secondary, inference), Overhead lunge (secondary, inference), Overhead hold (support, inference) |
| Sots press | Overhead squat (principal, inference), Strict press (principal, inference), DB Prone overhead raise (secondary, inference), PVC pass-through (support, inference), Overhead hold (support, inference) |

### Olympic lifts

| Lifts | Supports |
| --- | --- |
| Clean, Squat clean, Hang clean | **Clean pull** (principal, coaching), Front squat (principal, coaching), Back squat (secondary, coaching), Deadlift (secondary, inference), Front rack hold (support, inference) |
| Power clean, Hang power clean | **Clean pull** (principal, coaching), Back squat (principal, coaching), Front squat (secondary, coaching), Romanian deadlift (secondary, inference), Deadlift (secondary, inference) |
| Muscle clean | **Clean pull** (principal, coaching), Overhead shrug (secondary, inference), Barbell row (secondary, inference), Romanian deadlift (secondary, inference), Front rack hold (support, inference) |
| Clean and jerk | Front squat (principal, coaching), **Clean pull** (principal, coaching), Split jerk (principal, coaching), Push press (secondary, coaching), Back squat (secondary, coaching), Front rack hold (support, inference) |
| Snatch | **Snatch pull** (principal, coaching), Overhead squat (principal, coaching), **Snatch balance** (principal, coaching), Back squat (secondary, coaching), Front squat (secondary, coaching), Sots press (support, coaching) |
| Power snatch, Hang power snatch | **Snatch pull** (principal, coaching), Back squat (principal, coaching), Romanian deadlift (secondary, inference), Overhead squat (secondary, coaching), Overhead shrug (support, inference) |

The squats are coded `coaching` for the Olympic lifts although they rest on strong correlations (r = 0.93 to 0.99 between squat and snatch or clean and jerk [W1] [W2] [W3]): the codes have no value for a correlation, and no training study shows that raising the squat raises the lift.

## Supports that are variants of the lift

A proposal holds at most one movement of a `variantOf` family (ADR 0035). Some supports share a key with their lift, or with each other, today:

- **Back squat and Front squat** are both `squat`, with DB Goblet squat, KB Goblet squat and DB Cyclist goblet squat. A Renfo that holds Back squat cannot hold Front squat or a goblet squat. Pause back squat and Pause front squat would be `squat` too. DB Bulgarian split squat is `single-leg-squat` and does not clash.
- **Bench press** is `horizontal-press`, with DB Bench press and Incline bench press. Close-grip bench press and Pin press would be too. A Bench press Renfo holds one of them.
- **Strict press** is `overhead-press`, with DB Strict press and KB Strict press.
- **The deadlifts, the jerks, Push press, Overhead squat, Thruster and the Olympic lifts have no `variantOf`**: they can sit next to another lift of their `family` (Deadlift with Romanian deadlift, Push jerk with Push press). The research proposes:
  - `variantOf: clean` on the lifts of the clean family and `variantOf: snatch` on those of the snatch family, so that a Renfo never holds two cleans;
  - their own keys for Clean pull and Snatch pull (`clean-pull`, `snatch-pull`), since a pull is the main accessory of its lift, not a variant to choose instead of it;
  - Overhead squat and Snatch balance in one key, as they train the same position;
  - `hinge` for Romanian deadlift and DB Single-leg Romanian deadlift, and `hip-thrust` for Hip thrust and Glute bridge.
- **The pause variants** (Pause back squat, Pause front squat, Pause overhead squat, Paused deadlift) take the key of their lift. They then replace it in a proposal; they are not added to it.

So the first support of several lists cannot sit next to the lift itself under today's rule. Whether a lift Renfo holds the lift, and whether its family rule changes, is for the ADR of #526.

## Movements to add

| Name | Implements | Unit | Why | For | Load from |
| --- | --- | --- | --- | --- | --- |
| Pause back squat | barbell | kg | A pause at the bottom; one of the most used variations of powerlifters [S18] | Back squat | Back squat × 0.75 (estimate) |
| Pause front squat | barbell | kg | The same with an upright trunk | Front squat | Front squat × 0.75 (estimate) |
| Pause overhead squat | barbell | kg | Stability at the bottom of the overhead squat | Overhead squat | Overhead squat × 0.80 (estimate) |
| Paused deadlift | barbell | kg | A pause just under the knee, stance of the lift worked [S18] | Deadlift, Sumo deadlift | Deadlift × 0.70 (estimate) |
| Nordic hamstring curl | none (an anchor for the feet) | reps | Trained, it raised the stiff-leg deadlift 1RM [S10] | Romanian deadlift | none: body weight |
| Close-grip bench press | barbell | kg | More triceps, within the bench pattern [P5] [P6] | Bench press | Bench press × 0.95 [P6] |
| Pin press | barbell | kg | Overloads the top of the press [P10]. Needs a rack with pins, which no implement says | Bench press | Bench press × 1.00 [P10] |
| DB Overhead triceps extension | dumbbell | kg | Isolated triceps; the weakest transfer, last choice [P1] [P2] | Bench press | Bench press × 0.30, one dumbbell (estimate from [P21]) |
| Jerk dip squat | barbell | kg | Dip and drive of the three jerk-type lifts [P15] | Push press, Push jerk, Split jerk | Push jerk × 1.05 (estimate; [P15] says it "can exceed" the jerk) |
| Clean pull | barbell | kg | The pull of the clean, above the best clean, without the catch [W6] [W7] | The clean family, Clean and jerk | Clean × 0.90, range 0.80 to 1.05 [W7] |
| Snatch pull | barbell | kg | The same for the snatch, snatch grip [W6] [W7] | The snatch family | Snatch × 0.90, range 0.80 to 1.05 [W7] |
| Snatch balance | barbell | kg | Getting under the bar into the overhead squat | Snatch | Snatch × 0.90 (estimate) |

Box squats and other depth-limited squats are not proposed: full-depth training raised the full-squat 1RM more than half squats did [S13], and full range beats partial range for strength [S15].

## Lifts that gain little from a Renfo of their own

A Renfo raises strength. Some lifts are limited by something else, or are drills rather than goals.

| Lift | Proposal | Why |
| --- | --- | --- |
| Back squat, Front squat, Deadlift, Bench press, Strict press, Push press | offered | Limited by strength, in one pattern that accessories can train [P1] [P2] [P3] |
| Power clean, Power snatch | offered | The catch is less demanding, so pulling force and power weigh more (inference from [W8]) |
| Clean, Squat clean, Snatch, Clean and jerk | offered, with a warning | Limited by technique first for most CrossFit athletes [W5] [W7]. A Renfo helps when the squat is not far above the lift: a back squat at or under about 125 to 135 % of the clean [W5]. Above that, practising the lift helps more. The snatch is the most technical [W4] |
| Push jerk, Split jerk | offered, with a warning | Press and squat strength explain most of the split jerk 1RM [P14], but misses are technical [P22] [P23]: the Renfo works the press, the squat and the dip, and leaves the jerk to barbell sessions |
| Sumo deadlift | offered, or covered by the Deadlift | Partly limited by technique and body type [S17] [S20]; the Deadlift list holds most of its supports |
| Overhead squat | not offered | Limited by position, shoulder stability and technique, not leg strength [S7] [S19]. Closer to a skill |
| Thruster | not offered | Capped by the weaker of front squat and press, and rarely tested as a 1RM: a Renfo for Front squat or Push press covers it (inference) |
| Hip thrust, Romanian deadlift | not offered | Accessories themselves: training them directly is what raises their 1RM [S1] [S8] |
| Sots press | not offered | A mobility and position drill, kept light [P16] [P18]. CrossFit does it from the front rack [P18], Catalyst from an overhead squat [P16]: Chalker files it under `snatch`, the second reading |
| Muscle clean, Hang clean, Hang power clean, Hang power snatch | not offered | Drills and training variants; a PR on them is rarely a goal (coaching, [W5]) |

That leaves 14 lifts offered, 4 of them with a warning, and 10 not offered. Not offered means only that the lift picker of a PR Renfo leaves them out; they stay supports of other lifts.

## Prescription

The research finds that accessories alone transfer little to the 1RM of a lift, and that the lift itself must be trained [R3] [R7] [R8] [R9] [R10]. It proposes a fourth prescription for the lift, or a variant of it, first in the session. Base and Strength stay as they are for the accessories ([ADR 0035](../explanation/adr/0035-types-of-renfo.md)).

| Prescription | For | Sets | Reps prefilled | Target | Share of the 1RM | Rest | In a superset |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Lift** (new, working name) | the lift or its pause variant, first part | 4 | 3 | 3 to 5 | 85 % | 3 min | never |
| Strength | multi-joint supports (Front squat for Back squat, Close-grip bench press...) | 5 | 5 | 3 to 6 | 85 % | 2 min 30 | yes |
| Base | single-joint and weak-point supports | 4 | 12 | 12 to 15 | 65 % | 1 min 30 | yes |

- Sets stop short of failure: 3 reps at 85 % leave about 2 or 3 in reserve.
- For the Olympic lifts, 1 to 3 reps would fit better (inference: nothing was found on them).
- The load progression of `LoadProgression` stays as it is.
- One or two Renfos a week for a lift. One a week still helps when it adds sets of the lift [R18] [R11].

### What it rests on

| Choice | Code | What the source shows | Limit | Sources |
| --- | --- | --- | --- | --- |
| The lift at 80 % of the 1RM or more | training | Heavy loads raise the 1RM more than moderate or light ones | Mixed populations | [R1] [R2] [R3] |
| The lift in every Renfo | training | Strength gains are specific to the task; five 1RM attempts a session matched 4 sets of 8 to 12 to failure for the 1RM | 38 untrained people in [R10]; a general principle | [R3] [R10] |
| 4 × 3 at 85 %, target 3 to 5 | inference | Falls within the minimum dose of powerlifters: 3 to 6 sets a week of 1 to 5 reps above 80 %, RPE 7.5 to 9.5 | The figures are not from a trial | [R11] |
| Stop short of failure | training | Training to failure adds no strength; reps in reserve have a negligible link with strength | Reps in reserve estimated from the studies | [R3] [R5] |
| 3 minutes of rest for the lift | training | Over 2 minutes maximises strength in trained people; the 2009 ACSM stand asks 3 to 5 minutes for heavy loads | The 2026 ACSM overview found no consistent effect of rest | [R6] [R22] [R3] |
| Accessories do not replace the lift | training | Single-joint work alone did not raise bench 1RM in one trial, and added to multi-joint work gave trained men no more 1RM | Upper body, small trials; another crossover saw bench 1RM rise with single-joint work only | [R7] [R8] [R9] |
| Base for weak points | inference | Hypertrophy does not depend on the load, and a moderate load still raises strength | No trial links weak-point work to a lift's 1RM | [R1] [R2] |
| A variant may replace the lift | weakTraining | Full range raises the full-range 1RM at least as much as partial range; partial reps add little | Squat and bench only; nothing on pause, tempo or deficit | [R12] to [R16] |
| Pause, tempo, deficit variants | coaching | Common practice of powerlifters | No training study with a 1RM outcome | [S18] [R17] |
| 1 or 2 Renfos a week for a lift | training | Frequency acts through volume | Volume-equated subgroups | [R18] [R11] |
| Supersets of accessories | training | Supersets do not cost maximal strength. Over 8 weeks, agonist-antagonist complex sets did no worse than usual sets, in half the time | Pooled types of superset; 15 trained men in [R20]; no maximal lift inside a pair | [R19] [R20] [R21] |
| The lift first, never in a superset | coaching | Strength work early in a session improves strength; the 2009 ACSM stand puts multi-joint and heavier work first | No trial of a maximal lift inside a pair | [R3] [R22] |

## What the codes rest on

| Code | Movement(s) | What the source shows | Limit | Sources |
| --- | --- | --- | --- | --- |
| weakTraining | Back squat for Hip thrust | 12 weeks, trained women: back squat training raised the hip thrust 1RM about as much as hip thrust training; hip thrust training raised the squat 1RM by 4.3 %, the squat group by 35.9 % | 22 women. Shows little transfer from hip thrust to squat | [S1] |
| weakTraining | Back squat, Hip thrust for Deadlift | 9 weeks, untrained: squat and hip thrust training raised the deadlift 3RM alike. 6 weeks, trained men: a squat group improved its deadlift, less than a deadlift group | Untrained, 3RM, preprint for the first; 25 men for the second | [S8] [S9] |
| weakTraining | DB Bulgarian split squat for the squats | 5 weeks, rugby academy: rear-foot-elevated split squat training raised the back squat 1RM as much as back squat training | 18 players; load and implement not given; front squat not measured | [S3] |
| weakTraining | Nordic hamstring curl for Romanian deadlift | 9 weeks, untrained: Nordic curls raised the stiff-leg deadlift 1RM by 10.7 %, stiff-leg deadlift training by 20.7 % | Untrained; a stiff-leg deadlift is close to an RDL but not the same | [S10] [S11] |
| weakTraining | DB Bench press | 10 weeks of dumbbell or other chest presses changed the sticking region of the barbell bench press like the exercise trained | 6RM kinematics, not 1RM; small groups | [P4] |
| weakTraining | Pin press | 16 trained men, 4 weeks: partial-range bench at 105 % raised the 1RM as much as full range | 7 against 9 men. A 10-week trial found full range better [P9] | [P10] [P9] |
| weakTraining | DB Overhead triceps extension | A triceps press alone did not raise bench 1RM; with the bench it brought no more than the bench alone | Indirect: isolation adds little to a trained lift | [P1] [P2] [P3] |
| emg | Front squat, Back squat | Overall muscle activity is similar; the front squat uses more vastus medialis, with a more upright trunk | Acute, no training | [S5] [S6] |
| emg | Romanian deadlift, Hip thrust | At the 1RM, the RDL works the hip extensors about as much as the hip thrust | 8 subjects | [S12] |
| emg | Deadlift, Sumo deadlift, Back squat | The sumo uses more quadriceps, the conventional more hamstrings and a larger hip moment | Acute | [S4] [S16] |
| emg | Farmer carry | Grip fatigue limits pulling sets; with straps the bar moves faster | Does not show that grip work raises the 1RM | [S14] |
| emg | Overhead hold, Plank | The overhead squat gives less peak force and leg activity than the back squat; trunk exercises work the abdominals harder | Acute, 14 subjects | [S7] |
| emg | Close-grip bench press | A narrower grip raises triceps activity; its 1RM is about 95 % of a medium grip's | Partly isometric; no training study | [P5] [P6] [P7] |
| emg | Incline bench press | At 30° the upper pectoralis works more; from 45° the anterior deltoid takes over | 60 % of the 1RM only; read as a search summary | [P8] |
| emg | DB Strict press | The standing dumbbell press gives the highest deltoid activity and a 1RM about 7 % under the barbell | 80 % of the 1RM; no training | [P11] |
| emg | Push press, Push jerk, Split jerk, Front squat | Dip and drive do not differ between the three lifts at 80 % of the push press 1RM; the legs do much of the work of the push press | Acute | [P12] [P13] |
| coaching | Pause back squat, Pause front squat, Paused deadlift | Nearly all of 548 powerlifters use barbell variations, most often pauses and slow lowerings | A survey of practice, not of effect | [S18] |
| coaching | Front squat for Overhead squat | Learning the overhead squat needs a solid squat and light loads | CrossFit material | [S19] |
| coaching | Push press for Strict press | The push press moves up to 30 % more than the strict press | Shows the overload, not a transfer | [P17] [P19] |
| coaching | Jerk dip squat | A partial jerk for the dip and drive, loaded at or above the best jerk | Coaching text, no figure | [P15] |
| coaching | Squats for the Olympic lifts | Squat 1RM correlates with snatch and clean and jerk at r = 0.93 to 0.99; a coach's guide puts the back squat at 125 to 135 % of the clean | Correlations and one coach's "very loose" guide | [W1] [W2] [W3] [W5] |
| coaching | Clean pull, Snatch pull | Pulls give a stimulus equal to or greater than the full lifts and are loaded heavier, usually 80 to 105 % of the best lift | Narrative review and coaching; no 1RM outcome | [W6] [W7] |
| coaching | Overhead squat, Snatch balance, Sots press, Split jerk, Push press for the Olympic lifts | Standard practice for the catch and the jerk; a snatch under its usual ratio points to mobility in the bottom position | No study | [W5] |
| inference | all others | Anatomy and movement pattern; in 33 weightlifters, press and squat 1RM predicted the split jerk 1RM, a correlation kept at inference [P14] | Not measured | none |

## What the search covered, and its limits

- PubMed through its E-utilities and Europe PMC (the PubMed pages refused automated reading), PMC and the web. Topics: hip thrust and squat, unilateral squats, sumo and conventional deadlifts, front and back squats, overhead squat, thruster, pause and tempo work, deficit deadlift, hamstrings and the deadlift, grip, range of motion, single- and multi-joint exercises, grip width and bench angle, shoulder press, push press and jerks, split jerk failures, Sots press, squat and weightlifting correlations, pulling derivatives, load, volume, frequency, rest, failure and supersets. Coaching: Catalyst Athletics and CrossFit.
- Not found: a training study of pause, tempo or deficit variants with a 1RM outcome; of any accessory for the strict press, the push press, a jerk or the Sots press; of squats, pulls or other accessories with a snatch or clean and jerk 1RM outcome; any study on CrossFit athletes; data splitting clean and jerk misses between the clean and the jerk.
- No published share of a parent lift's 1RM was found for the movements to add, except Close-grip bench press, Pin press and the pulls. The other shares are estimates.
- Most trials are small (18 to 36 people), short (4 to 12 weeks), in young men, often untrained.
- Sources were read mostly as abstracts, some only through search summaries; see the list.

## Sources

Read by research agents on 2026-12-16. How each was read is given at its end. The owner has not checked them.

### Squat and hinge

- [S1] Barbalho et al. (2020), back squat against hip thrust programmes in trained women: https://pubmed.ncbi.nlm.nih.gov/31975359/ (abstract)
- [S2] Contreras et al. (2017), hip thrust against front squat in adolescent males: https://pubmed.ncbi.nlm.nih.gov/27253835/ (abstract; context only)
- [S3] Speirs et al. (2016), unilateral against bilateral squat training in rugby players: https://pubmed.ncbi.nlm.nih.gov/26200193/ (abstract)
- [S4] Escamilla et al. (2002), EMG of sumo and conventional deadlifts: https://pubmed.ncbi.nlm.nih.gov/11932579/ (abstract)
- [S5] Gullett et al. (2009), back and front squats compared: https://pubmed.ncbi.nlm.nih.gov/19002072/ (abstract)
- [S6] Yavuz et al. (2015), front and back squat at maximum loads: https://pubmed.ncbi.nlm.nih.gov/25630691/ (abstract)
- [S7] Aspe and Swinton (2014), back squat and overhead squat: https://pubmed.ncbi.nlm.nih.gov/24662228/ (abstract)
- [S8] Plotkin et al. (2023), hip thrust and back squat, transfer to the deadlift: https://pubmed.ncbi.nlm.nih.gov/37461495/ (preprint abstract)
- [S9] Nigro and Bartolomei (2020), squat against deadlift training: https://pubmed.ncbi.nlm.nih.gov/32774546/ (abstract)
- [S10] Morin et al. (2025), Nordic hamstring and stiff-leg deadlift, randomised trial: https://pubmed.ncbi.nlm.nih.gov/40644669/ (abstract)
- [S11] Nishida et al. (2024), Nordic hamstring force and deadlift 1RM: https://pubmed.ncbi.nlm.nih.gov/39371192/ (abstract)
- [S12] Delgado et al. (2019), back squat, Romanian deadlift and hip thrust activity: https://pubmed.ncbi.nlm.nih.gov/31356511/ (abstract)
- [S13] Kubo et al. (2019), squat training at different depths: https://pubmed.ncbi.nlm.nih.gov/31230110/ (abstract)
- [S14] Jukic et al. (2021), lifting straps in the deadlift: https://pubmed.ncbi.nlm.nih.gov/33306977/ (abstract)
- [S15] Pallarés et al. (2021), range of motion and training adaptations, meta-analysis: https://pubmed.ncbi.nlm.nih.gov/34170576/ (abstract)
- [S16] Hanen et al. (2025), conventional and sumo deadlift biomechanics: https://pubmed.ncbi.nlm.nih.gov/40497251/ (abstract)
- [S17] Meisterl and Pedersen (2026), sumo and conventional at IPF World Championships: https://pubmed.ncbi.nlm.nih.gov/43117932/ (abstract)
- [S18] Amdi et al. (2026), exercise specificity in powerlifting, survey: https://pubmed.ncbi.nlm.nih.gov/41166696/ (abstract)
- [S19] CrossFit, Glassman (2005, republished 2022), the overhead squat: https://crossfit.com/essentials/the-overhead-squat-simple-yet-nettlesome (full page)
- [S20] Kasovic et al. (2019), front and back squat, conventional and sumo deadlift kinematics: https://pubmed.ncbi.nlm.nih.gov/31567791/ (abstract)

### Presses and jerks

- [P1] Brandão et al. (2020), order of single- and multi-joint exercises: https://pubmed.ncbi.nlm.nih.gov/32149887/ (abstract)
- [P2] de França et al. (2015), adding single-joint exercises in trained men: https://pubmed.ncbi.nlm.nih.gov/26244600/ (abstract)
- [P3] Brigatto et al. (2020), multi-joint against single-joint exercises, crossover: https://pubmed.ncbi.nlm.nih.gov/33414877/ (abstract)
- [P4] Saeterbakken et al. (2020), chest-press training and the sticking region: https://pubmed.ncbi.nlm.nih.gov/32645111/ (abstract)
- [P5] Lehman (2005), grip width and bench press activity: https://pubmed.ncbi.nlm.nih.gov/16095407/ (abstract)
- [P6] Larsen et al. (2021), grip width and the sticking region at 1RM: https://pubmed.ncbi.nlm.nih.gov/33554113/ (abstract)
- [P7] Lockie et al. (2017), close-grip and traditional bench 1RM: https://pubmed.ncbi.nlm.nih.gov/29910406/ (abstract)
- [P8] Rodríguez-Ridao et al. (2020), five bench inclinations: https://pubmed.ncbi.nlm.nih.gov/33049982/ (search summary)
- [P9] Martínez-Cava et al. (2022), full against partial range bench press: https://pubmed.ncbi.nlm.nih.gov/31567719/ (abstract)
- [P10] Landram et al. (2026), progressively increased range against full range bench press: https://pubmed.ncbi.nlm.nih.gov/41718200/ (abstract)
- [P11] Saeterbakken and Fimland (2013), body position and loading in shoulder presses: https://pubmed.ncbi.nlm.nih.gov/23096062/ (abstract)
- [P12] Lake et al. (2014), power and impulse in the push press: https://pubmed.ncbi.nlm.nih.gov/24584046/ (abstract)
- [P13] Soriano et al. (2024), kinetics of the weightlifting overhead presses: https://pubmed.ncbi.nlm.nih.gov/34704894/ (abstract, partly cut)
- [P14] Soriano et al. (2022), strength and the maximum split jerk: https://pubmed.ncbi.nlm.nih.gov/35916745/ (abstract)
- [P15] Catalyst Athletics, jerk dip squat: https://catalystathletics.com/exercise/194/Jerk-Dip-Squat/ (full page)
- [P16] Catalyst Athletics, press in snatch (Sots press): https://catalystathletics.com/exercise/95/Press-In-Snatch-Sots-Press/ (full page)
- [P17] CrossFit, the presses part 2, the push press: https://www.crossfit.com/essentials/the-presses-part-2-the-push-press (full page)
- [P18] CrossFit, the Sots press: https://www.crossfit.com/essentials/the-sots-press (full page)
- [P19] CrossFit, the presses part 3, the push jerk: https://crossfit.com/essentials/the-presses-part-3-the-push-jerk (full page)
- [P20] Sandau and Kipp (2025), predicting snatch and clean and jerk in elite men: https://pubmed.ncbi.nlm.nih.gov/39316791/ (abstract)
- [P21] Wong et al. (2013), bench press load to predict upper-body loads: https://pubmed.ncbi.nlm.nih.gov/24149723/ (abstract, cut after the triceps equation)
- [P22] Nagao et al. (2026), successful split jerk against forward drop: https://pubmed.ncbi.nlm.nih.gov/41679289/ (abstract)
- [P23] Erdağı et al. (2024), successful and missed lifts at IWF World Championships: https://pubmed.ncbi.nlm.nih.gov/39543189/ (abstract)

### Olympic lifts

- [W1] Joffe et al. (2023), neuromuscular assessments and weightlifting performance, meta-analysis: https://repository.essex.ac.uk/33841/ (abstract)
- [W2] Soriano et al. (2024), neuromuscular capabilities of top-level weightlifters: https://mdpi.com/2076-3417/14/9/3762 (abstract and part of the text)
- [W3] Lucero et al. (2019), squat strength and weightlifting performance: https://lida.sport-iat.de/ta/Record/4057593?lng=en (search summary)
- [W4] Cunanan et al. (2020), barbell trajectory of the snatch at the 2015 Worlds and 2017 Pan-Americans: https://pmc.ncbi.nlm.nih.gov/articles/PMC7552656/ (full text)
- [W5] Everett, the Olympic lifts, relationships and ratios, Catalyst Athletics: https://www.catalystathletics.com/article/1786/The-Olympic-Lifts-Relationships-Ratios/ (full page)
- [W6] Suchomel et al. (2015), weightlifting pulling derivatives: https://doi.org/10.1007/s40279-015-0314-y (search summary)
- [W7] Everett, the trouble with pulls, Catalyst Athletics: https://catalystathletics.com/article/1728/The-Trouble-with-Pulls-Snatch-Clean-Pull-Weights/ (full page)
- [W8] Comfort et al. (2011), force and power in variations of the power clean: https://salford-repository.worktribe.com/output/1440834/kinetic-comparisons-during-variations-of-the-power-clean (search summary)

### Prescription

- [R1] Lopez et al. (2021), training load, hypertrophy and strength, network meta-analysis: https://pubmed.ncbi.nlm.nih.gov/33433148/ (search summary)
- [R2] Currier et al. (2023), prescription for strength and hypertrophy, Bayesian network meta-analysis: https://pmc.ncbi.nlm.nih.gov/articles/PMC10579494/ (search summary)
- [R3] Currier et al. (2026), ACSM position stand on resistance training prescription: https://pmc.ncbi.nlm.nih.gov/articles/PMC12965823 (first 40 % of the text)
- [R4] Pelland et al. (2024), dose-response of volume and frequency, preprint: https://sportrxiv.org/index.php/server/preprint/view/460 (search summary)
- [R5] Robinson et al. (2024), proximity to failure, meta-regressions: https://doi.org/10.1007/s40279-024-02069-2 (abstract)
- [R6] Grgic et al. (2018), rest interval and strength, systematic review: https://pubmed.ncbi.nlm.nih.gov/28933024/ (abstract)
- [R7] Brigatto et al. (2020), the same as [P3]
- [R8] Brandão et al. (2020), the same as [P1]
- [R9] de França et al. (2015), the same as [P2]
- [R10] Mattocks et al. (2017), practising the test: https://pubmed.ncbi.nlm.nih.gov/28463902/ (search summary)
- [R11] Androulakis-Korakakis et al. (2021), minimum effective dose for the 1RM of powerlifters: https://pubmed.ncbi.nlm.nih.gov/34527944/ (abstract)
- [R12] Pallarés et al. (2020), full squat produces greater adaptations than partial squats: https://pubmed.ncbi.nlm.nih.gov/31092132/ (abstract)
- [R13] Kubo et al. (2019), the same as [S13]
- [R14] Massey et al. (2004), full against partial range in untrained men: https://pubmed.ncbi.nlm.nih.gov/15320644/ (abstract)
- [R15] Massey et al. (2005), range of motion in women: https://aquila.usm.edu/fac_pubs/2772 (search summary)
- [R16] Bazyler et al. (2014), partial squats in maximal strength training: https://pubmed.ncbi.nlm.nih.gov/24662234/ (abstract)
- [R17] Wilk et al. (2021), movement tempo, review: https://pmc.ncbi.nlm.nih.gov/articles/PMC8310485 (search summary)
- [R18] Grgic et al. (2018), training frequency and strength, meta-analysis: https://pubmed.ncbi.nlm.nih.gov/29470825/ (abstract, partly)
- [R19] Zhang et al. (2025), supersets against traditional sets, meta-analysis: https://eprints.leedsbeckett.ac.uk/id/eprint/11908 (search summary)
- [R20] Robbins et al. (2009), agonist-antagonist complex training: https://pubmed.ncbi.nlm.nih.gov/19967584/ (abstract)
- [R21] Robbins et al. (2010), agonist-antagonist paired sets, review: https://pubmed.ncbi.nlm.nih.gov/20733520/ (abstract)
- [R22] American College of Sports Medicine (2009), progression models in resistance training for healthy adults: https://pubmed.ncbi.nlm.nih.gov/19204579/ (abstract)
