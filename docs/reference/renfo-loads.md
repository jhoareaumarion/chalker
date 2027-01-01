# Loads of a proposed Renfo

What the loads prefilled in a proposed Renfo rest on ([ADR 0029](../explanation/adr/0029-planned-sessions-and-proposed-renfo.md)). The values live in `RenfoPlanner` (`src/Chalker.Domain/RenfoPlanner.cs`).

## Decisions of the owner (2026-12-13)

- A barbell load moves in steps of 5 kg, 2.5 kg on each side. In the app, of 2.5 kg under 75 kg (owner, 2026-12-28, [ADR 0075](../explanation/adr/0075-progression-of-a-renfo.md)).
- A dumbbell or kettlebell load is the closest weight available.
- A dumbbell load is derived from the 1RM of a barbell lift.
- That no skill lists a kettlebell movement was not meant: the choice of movements is to rest on science. See [Kettlebell movements as support of a skill](kettlebell-support.md).

## In the app: the reps go up, then the load

What a movement counted in reps is proposed with follows the last of the 30 latest validated plans in which it was done (`loadProgressionOf`, #1371, [ADR 0075](../explanation/adr/0075-progression-of-a-renfo.md)). Holds, power movements and the lift of a Renfo for its PR follow the next section, as on the site.

| The last time | Next |
| --- | --- |
| Every planned set done at the planned reps or more, 2 or more in reserve or no answer | the fewest reps done in a set, plus 1, up to the top |
| The same, 0 or 1 in reserve | the same reps and load |
| Every planned set at the top, 1 or more in reserve or no answer | one step of load, and the reps below |
| The same, 0 in reserve, or no heavier load | the same reps and load |
| The same, less than 28 days after the last rise of load | the top of the target, at the same load |
| Reps or a set short of the plan, none under the bottom | the same reps and load |
| A set under the bottom | the same; the second time in a row at that load, one step down |
| Several loads | the load of the next section, the same reps |

- **The bottom** is 12 reps in base and 3 in strength, or the planned reps when they are fewer. **The top** is 15 in base (20 when the next load is far, below) and 6 in strength.
- **After a step up**, the reps are those of the same effort: `50 − (50 − top) × next / load`, rounded down, from 8 to 12 in base and from 3 to 5 in strength (`loadStepsRepsAfter`). After a step down, they do not change, but are at least 12 or 3.
- **28 days between two rises of load** (`LOAD_RISE_DAYS`, #1382, [ADR 0076](../explanation/adr/0076-time-between-two-rises-of-load.md)), a cautious convention: no study gives a number of days. A rise is a session done with a heavier load than the last time, or than its plan the first time, so a load the athlete raised on their own counts, even for one set. The days go from that session to the day the proposal is made. Only sessions of the same prescription are compared, and a load lowered for the nights or on a heavy day is left out. A step down never waits. Loaded holds follow the same rule; power movements and the lift of a Renfo for its PR do not. Nothing is stored: the last rise is read from the same 30 plans.
- **The first time**, base starts at 12 reps and strength at 3, with a load from the 1RM. The planned reps are not raised by a new 1RM.
- **Without a load**, the reps start at half of the athlete's best when it is under 12 ([ADR 0073](../explanation/adr/0073-reps-of-a-movement-without-a-load.md)), go up in the same way to 15, and stay there. They are never under that half.
- **The part says a target of its own** when its bottom or its top is not that of its prescription: « DB Row : 10 à 20 reps, car la charge suivante est loin. »
- **The proposal says why**, one line a movement: « +1 rep : tout réussi la dernière fois ». A load that waits says for how long: « Même charge encore 12 jours, pour tes tendons et tes articulations », for a loaded hold too. None the first time, nor once the athlete changed the reps or the load.

A day of great fatigue or soreness [holds the rise](session-preparation.md#a-heavy-day-holds-the-rise-adr-0075), and what was missed that day does not count. A session lightened before its run is passed over, and a last time with the other prescription starts again, both as in the next section.

## Loads follow what was lifted

In the app, this holds for loaded holds, for power movements, and for the load after a session done with several.

A movement done from a plan before starts from there, not from the 1RM (#323, rule chosen by the owner on 2026-12-14; `LoadProgression`). From the last of the athlete's 30 latest validated plans in which it was done with a load, working sets of Renfo parts only:

- one step up from the heaviest load used when every planned set was done, each at the top of the target or more, once 28 days have passed since the last rise (above);
- else the heaviest load whose sets **all** reached the bottom of the target, unchanged;
- one step down from the lightest load used when no load did.

So a heavier set tried once and missed does not set the next load (owner, 2026-12-26, #1350): planned at 10 kg, two sets of 12 at 10 kg then 8 and 12 at 17.5 kg give 10 kg.

**A session lightened before its run is passed over**, in the app (#1366): its loads were lowered by about 25 % because of the nights ([Preparing a session](session-preparation.md#the-adjustment-sessionadjustment)), so the plan before it counts. When there is none, the load comes from the 1RM. A session of which only the WOD was lightened counts. The sessions saved before 2026-12-27 do not say that they were lightened, and count as they are.

**The site keeps its rule**, an accepted difference as it is frozen: it always starts from the heaviest load used, and steps down once when any set was short. With one load for the whole movement, both give the same.

The target is that of the prescription the movement was planned with (#357): 12 to 15 reps in base (to 20 when the next load is far, below), 3 to 6 in strength. No column stores the prescription ([ADR 0035](../explanation/adr/0035-types-of-renfo.md)): it is strength when the reps planned for the working sets of the movement are all 6 or fewer, else base. A plan of before the types, at 12 reps, reads as base; an athlete who rewrites the reps of a plan across 6 changes how it is read.

When that last plan held the movement with another prescription than the one now proposed (strength then base, or the reverse), what was lifted is not used: the load starts again from the 1RM, by the shares below. 85 % and 65 % of a 1RM are not on one scale.

A step is the next standard dumbbell or kettlebell, or 2.5 kg for a movement with neither. On a barbell, never down under the empty bar, it is in the app (`load-steps.ts`, [ADR 0075](../explanation/adr/0075-progression-of-a-renfo.md)):

| Barbell | Under 75 kg | At 75 kg | Over 75 kg |
| --- | --- | --- | --- |
| Up | 2.5 kg | 5 kg | 5 kg |
| Down | 2.5 kg | 2.5 kg | 5 kg |

The site keeps 5 kg everywhere. The step is the same for every barbell load of a Renfo part, held ones included. The shares below apply to a movement never done from a plan.

**The top of the target in base is 20 reps, not 15, when the next load is over 10 % heavier**, in the app: every dumbbell and kettlebell but the heaviest, and a barbell under 25 kg. The part says so: « Bicep curl : 12 à 20 reps, car la charge suivante est loin. » Strength and power do not change.

**The run shows the target under the name of a set**, « Cible : 12 à 15 reps », in the app (#1368). Nothing stores it: it is read from the text of the part, so a Renfo typed by the athlete, or whose text was rewritten, shows none. Nor does a warm-up, a power movement, a hold, a variant, or a session lightened by the nights.

**A power movement does not step** (Hang power clean, Hang power snatch, Push jerk; decided with the owner for #357). Its load is always 65 % of its current 1RM, so it moves only when the 1RM does: with a target of exactly 3 reps, "every set at the top" would raise it at every session, and a power load is meant to stay light and fast. Without a 1RM, it is proposed with the heaviest load of the last plan it was done in, unchanged.

**A movement done one side after the other** (`perSide` in the [seed file](data-model.md#seedmovementsjson), #995) has its reps, its load and its step counted for one side. The athlete notes one number for both sides, the lower one (owner, 2026-12-22): 12 on the left and 11 on the right is noted 11, and the next load follows it.

## Share of the 1RM

The figures are those of `Prescription` (`RenfoPlanner.cs`, [ADR 0035](../explanation/adr/0035-types-of-renfo.md)):

| Prescription | Sets | Reps prefilled | Target | Share of the 1RM | Rest |
| --- | --- | --- | --- | --- | --- |
| Base | 4 | 12 | 12 to 15 | 65 % | 1 min 30 |
| Strength | 5 | 5, in the app 3 the first time | 3 to 6 | 85 % | 2 min 30 |
| Power | 5 | 3 | 3 | 65 % | 2 min |

A movement takes strength when its skill is worked in strength and a 1RM gives it a load (`RenfoPlanner.CanTakeStrength`). For a dumbbell or kettlebell movement, 85 % of its estimated 1RM must not be over the heaviest standard bell (22.5 kg for a dumbbell, 32 kg for a kettlebell): DB Row takes strength up to a bench press of 58 kg, and stays in base above. The shares of the tables below are applied before the share of the prescription.

A barbell or dumbbell load is 65 % of the (estimated) 1RM, for 4 sets of 12 to 15 reps. At that load one set taken to failure gives about 17 reps on average (standard deviation about 4 between people) [1], so a first set of 12 to 15 leaves about 2 to 5 reps in reserve. With 4 sets and 90 s of rest, later sets are probably much closer to failure; no study tested this.

## Dumbbell shares

A share is the estimated 1RM of the movement for **one** dumbbell or kettlebell, as a fraction of the 1RM of the reference lift. Grades: **A** measured on the same two lifts; **B** derived from a measurement with another implement; **C** crowd-sourced standards only; **D** no usable evidence.

A kettlebell movement takes the share of its dumbbell equivalent, an extrapolation. The owner approved the shares below on 2026-12-13. A target more than 2 kg under the lightest bell (under 8 kg for a dumbbell) leaves the load empty.

| Movement | Reference lift | Share | Grade | Basis |
|---|---|---|---|---|
| DB Bench press | Bench press | 0.40 | A | [2]: dumbbells 17 % below barbell, so about 0.415 each; [4] |
| DB Strict press, KB Strict press | Strict press | 0.45 | A (dumbbell) | [3]: standing dumbbells about 7 % below barbell, so about 0.465 each; [4] |
| DB Bulgarian split squat | Back squat | 0.25 | B | [5]: barbell version about 0.49 of the back squat in total; [4] |
| Bicep curl | Strict press | 0.33 | C | [4]: 0.30 to 0.39 |
| DB Goblet squat, KB Goblet squat | Front squat | 0.40 | C | [4]: 0.32 to 0.45 |
| DB Cyclist goblet squat | Front squat | 0.40 | D | no data read for the raised heels: the share of DB Goblet squat, approved by the owner on 2026-12-14 as a start (#352) |
| DB Pullover | Bench press | 0.30 | C | [4]: 0.31 to 0.39 |
| DB Row, KB Row | Bench press | 0.45 | C | [4]: 0.39 to 0.46 |
| DB Single-leg Romanian deadlift | Romanian deadlift | 0.30 | C | [4]: 0.22 to 0.34; unclear whether one or two dumbbells are held |
| Wrist curl | Deadlift | 0.10 | D | [4]: 0.12 to 0.20; nothing links it to a lift |
| DB Step-down | Back squat | 0.20 | D | no data found |
| DB Overhead triceps extension | Bench press | 0.30 | — | one dumbbell; an estimate from a bench press equation ([lift supports](lift-supports.md#movements-to-add) [P21], #529); not graded here |
| DB Prone overhead raise | none | no load | D | no load data found; [6] measures muscle activation only |
| KB Bottom-up press | none | no load | D | no load data |

## Farmer carry

A carry done with a kettlebell in each hand (`Farmer carry`, a pair) takes **0.45 of the deadlift** for one bell, so it starts near 29 % of the deadlift 1RM in each hand after the 65 % above. Grade **B**, at its weak end: the measured loads are totals, for shorter efforts by trained men, and the step down to about 30 % a hand (range 25 to 35 %) is a judgement. Read by a research agent on 2026-12-14; the owner has not checked it.

- [7]: farmer's walk at 70 % of the deadlift 1RM **in total**, short trials, 6 strongmen.
- [8]: farmer's walk, 3 runs of 28 m at 80 % **in total** with 2 min of rest, rugby players, 7 weeks.
- [9]: a one-hand carry of 20 s: recreational adults accept about 53 % (women) and 64 % (men) of their body weight. Only an indirect check.
- No study was found of 4 sets of 30 to 45 s, of the time a load can be held as a share of the 1RM, or of women's loads as a share of the 1RM.

The load follows the 1RM only: a planned set without reps is not read by `LoadProgression`, so changing it in a run does not change the next proposal.

A line takes one quantity, so the carry's line holds the load and its time stays in the text of its part; the run times it for 30 s. Without a deadlift 1RM, the line holds the 30 s and no load.

## Held movements

**Approved by the owner on 2026-12-15** (#358); proposed on 2026-12-14. The shares are in `RenfoPlanner`. Read by a research agent; the owner has not checked the sources.

A held movement is proposed for 4 sets of 30 to 45 s with 90 s of rest. Its share is read as elsewhere on this page: a fraction of the 1RM of the reference lift, then the 65 % above. The last column gives the result, the load to start with as a part of that 1RM.

| Movement | Reference lift | Share | Start | Grade | Basis |
|---|---|---|---|---|---|
| Farmer carry | Deadlift | 0.45 for **one** bell | 29 % in each hand | B, at its weak end | unchanged, see [Farmer carry](#farmer-carry); [7], [8], [13] |
| Overhead hold | Strict press | 1.00 for the **whole** bar | 65 % | D | no study of the hold; [10], [12] |
| Front rack hold | Front squat | 1.00 for the **whole** bar | 65 % | D | no study of the hold; [10] |

A barbell load is rounded as in [Barbell movements that are not lifts](#barbell-movements-that-are-not-lifts). For a strict press of 50 kg the Overhead hold starts at 32.5 kg (35 kg on the site); for a front squat of 80 kg the Front rack hold starts at 52.5 kg (50 kg on the site); for a deadlift of 100 kg the Farmer carry aims at 29 kg a hand, so two kettlebells of 32 kg.

Without a record of the Front squat, its 1RM is estimated for the Front rack hold from the Back squat × 0.82 ([lift-links.md](lift-links.md), class B, 0.79 to 0.96; owner, 2026-12-18, #714), in `RenfoPlanner.HoldEstimates`: a Back squat of 90 kg gives 74 kg, so 47.5 kg to start with (50 kg on the site). It is never saved as a record, and the other supports loaded from the Front squat keep no load without one.

### What was found

- **Time against intensity.** A meta-analysis of 194 studies of static efforts held to failure gives, by joint, the time a share of the maximal isometric force is held [10]. Computed here from its power models, a hold of 30 s and of 45 s is reached at about 68 % and 55 % of the maximum at the shoulder, 88 % and 74 % at the trunk, 85 % and 70 % for all joints together; the grip holds its maximum about 34 s and 83 % for 45 s. The shoulder tires fastest of the six joints. A study of 12 women finds that the older curve of Rohmert underestimates the time held at the shoulder above 45 % of the maximum [11] (abstract only).
- **These are not shares of a 1RM.** The maximum of [10] is an isometric force at one joint and one angle, held once. No study was found that links the time a barbell is held overhead or in the front rack, or a pair of bells is carried, to the 1RM of a lift, nor one of 4 sets with 90 s of rest.
- **Farmer carry.** Only short carries are measured, with the load as a total: 70 % of the deadlift 1RM [7], 80 % for 3 runs of 28 m [8], 75 % for 10 runs of 20 m, which did not lower performance in the three days after [13] (abstract only). A walk of 20 to 28 m lasts well under 30 s. The 58 % in total proposed here is those loads brought down for 30 to 45 s and 4 sets: a judgement, not a measurement.
- **Overhead hold.** Elbows locked, the bar rests on the skeleton and no longer on the strength to press it: among 82 lifters the split jerk 1RM is on average 1.59 times the strict press 1RM (95.7 kg against 60.2 kg) [12] (abstract only), and the crowd-sourced push jerk standard is 1.3 to 2.3 times that of the shoulder press [4]. What an athlete can support overhead is therefore well above the strict press 1RM, and 65 % of it is about 40 % of a split jerk: under the 55 % the shoulder holds 45 s in [10], with a margin for the three sets that follow. The margin is a guess.
- **Front rack hold.** The bar rests on the shoulders and nothing is lifted; the trunk and upper back hold it, and the front squat 1RM is under what they can support standing. 65 % of it is under the 74 % that the trunk holds 45 s in [10]. No study of the hold itself was found, whatever the load.

### Why these shares are cautious

A first load that is too light costs one session: the load steps up when every set reached 45 s (#358). A load too heavy overhead is a bar dropped. Both barbell shares treat the 1RM of the lift as if it were the most the athlete could hold, which it is not.

### For the owner to decide

- Approve, or change, the three shares.
- Whether the Overhead hold should rather follow the Split jerk or Push jerk 1RM when the athlete has one. It is closer to the hold, but fewer athletes record it, and [12] gives only one average ratio.
- A Front rack hold at 65 % of the front squat is near 80 % of a clean for many athletes (not measured here): it supposes the bar is taken from a rack. Without a rack, a lower share (0.75, so about half the front squat) is safer.
- A kettlebell step is large (16, 20, 24, 32 kg): a carry held 45 s with 24 kg steps up by a third and may then fall under 30 s, so the load may go up and down from one plan to the next.

### Notes for the developer

- `Overhead hold` and `Front rack hold` have the unit `s` in `seed/movements.json`: their line takes the load in place of the time, which their part says and the run times for 30 s, as for the Farmer carry (`RenfoPlanner.LoadedHolds`).
- `Farmer carry` and `KB Farmer carry` are the same movement in the catalogue (unit `kg`, kettlebell). Only `Farmer carry` is listed by skills, is in `BellReferences` and is held (`IsHeld` compares the name), so `KB Farmer carry` and `DB Farmer carry` would be proposed for reps and without a load. No skill lists them today.
- `DB Farmer carry` cannot follow the share: the heaviest dumbbell is 22.5 kg, reached with a deadlift of 78 kg, and 32 kg, the heaviest kettlebell, with one of 110 kg. Above, the load no longer moves; only the time could.
- `LoadProgression` skipped a planned set without reps. The run now times a loaded hold for up to 45 s and keeps the seconds held in `planned_sets.held_seconds`; the load steps up when every set reached 45 s and down when one fell under 30 s (#358, owner, 2026-12-15). A plan done without the run has no seconds, and its load stays.

## Barbell movements that are not lifts

A share of the 1RM of the reference lift, then the 65 % above, never under the empty 20 kg bar (#318). It is to the nearest 2.5 kg under 75 kg and to the nearest 5 kg from there in the app, as its steps ([ADR 0075](../explanation/adr/0075-progression-of-a-renfo.md)); to the nearest 5 kg on the site. The held ones (Front rack hold, Overhead hold) have their shares in [Held movements](#held-movements). Numbers are read by a research agent on 2026-12-14; the owner has not checked them.

| Movement | Reference lift | Share | Grade | Basis |
|---|---|---|---|---|
| Barbell row | Bench press | 0.85 | C | [4] `bent-over-row`: 0.86 to 0.91 |
| Pendlay row | Bench press | 0.85 | D | no data read for the row pulled from the floor: the share of Barbell row, approved by the owner on 2026-12-14 as a start (#352) |
| Front rack lunge | Front squat | 0.65 | C | [4] `barbell-lunge`: 0.68 to 0.86, taken lower as the page does not say the bar is held in front |
| Incline bench press | Bench press | 0.75 | D | no data read: a cautious guess |
| Overhead shrug | Strict press | 0.90 | D | no data found for the overhead version |
| Close-grip bench press | Bench press | 0.95 | — | [lift supports](lift-supports.md#movements-to-add) [P6] (#529) |
| Pin press | Bench press | 1.00 | — | [lift supports](lift-supports.md#movements-to-add) [P10] (#529) |
| Jerk dip squat | Push jerk | 1.05 | — | an estimate; the coaching source says it "can exceed" the jerk (lift supports [P15], #529) |
| Clean pull | Clean | 0.90 | — | coaching range 0.80 to 1.05 (lift supports [W7], #529) |
| Snatch pull | Snatch | 0.90 | — | coaching range 0.80 to 1.05 (lift supports [W7], #529) |
| Snatch balance | Snatch | 0.90 | — | an estimate (lift supports, #529) |

The shares marked — come from the research of #525 ([lift supports](lift-supports.md#movements-to-add)) and are not graded here. Overhead lunge, a support of Split jerk, has no reference: the research of #525 gives it no load, and it is proposed without one.

## The lift of a Renfo for its PR

A Renfo for a lift PR opens with the lift as a Force part ([ADR 0046](../explanation/adr/0046-renfo-for-a-lift-pr.md), `RenfoPlanner.LiftPartOf`). Its load follows a 1RM on the plan's date (`LiftStart.Of`), never what was lifted: `LoadProgression` reads Renfo parts only. The 1RM is the first of:

1. the athlete's own record of the lift, at 1, 3 or 5 reps (`OneRepMaxes.Of`, with no ratios: no record of another lift is converted there);
2. the estimate from another lift that the PR session uses (`LiftEstimates`, [lift links](lift-links.md)), which also links the lifts of a family, rounded down to 2.5 kg (a Clean from a Power clean of 67.5 kg is 77.5 kg);
3. a starting base, easy for a beginner (below).

The share below is the same for all three. Only the chosen lift uses 2 and 3: the loads of its supports come from the athlete's records, as on the rest of this page, so a support loaded from a lift with no record has no load. Nothing is stored: the estimate and the base are never a record, a PR or a 1RM on the PR board, in the PR session, in the muscle load or in the effort pills outside this plan.

| Sets | Reps | Share of the 1RM | Rest |
| --- | --- | --- | --- |
| Warm-up, flagged | 5, then 3 | 50 %, then 70 % | 1 min 30 |
| Working, `Prescription.Lift` | 4 × 3, target 3 to 5 | 85 % | 3 min |
| Working, `Prescription.DropLift`, for a lift marked `drop` | 5 × 2, target 2 to 4 | 80 % | 2 min |

Each load is to the nearest 2.5 kg and never under the athlete's bar. The supports that follow take their loads as on the rest of this page, each worked for strength.

### Starting base

A lift with neither a record nor an estimate starts from a base 1RM (`LiftStart.Base`), in the column of the « Homme » / « Femme » choice of the profile; with no choice, the Femme column. The values are a convention approved by the owner on 2026-12-18, not research: the only check was against the Beginner loads of the benchmarks Diane (52 / 34 kg for 36 deadlifts) and Grace (34 / 25 kg for 30 clean and jerks), which the bases stay near or under for far fewer reps.

| Lift | Base, Homme | Base, Femme |
| --- | --- | --- |
| Deadlift, Sumo deadlift | 50 kg | 35 kg |
| Back squat | 40 kg | 25 kg |
| Front squat, Bench press | 35 kg | 20 kg |
| Push press, Push jerk, Split jerk, Clean, Squat clean, Power clean, Clean and jerk | 30 kg | 20 kg |
| Strict press, Snatch, Power snatch | 25 kg | 17.5 kg |

Every lift offered for a Renfo has a base; a test fails when one has none. For example, a Bench press at 35 kg gives 4 × 3 at 30 kg (85 % is 29.75 kg), and its first warm-up set, 17.5 kg, is the bar. The plan page calls it « base de départ », never « 1RM » or « PR », and invites the athlete to add weight when the sets are easy. The first record of the lift replaces the base.

## Limits

- The crowd-sourced ratios divide the dumbbell standard by the barbell standard of the same level (novice to advanced, men and women). They are not paired measurements; lifts are self-reported, mostly estimated from reps, with no technique control.
- The measured studies are small and on men only. One share per movement ignores differences of sex and training level.

## Sources

Read by a research agent on 2026-12-13. The owner has not checked them.

1. Nuzzo et al. (2024), meta-regression of reps to failure by % of 1RM: https://pmc.ncbi.nlm.nih.gov/articles/PMC10933212/
2. Saeterbakken et al. (2011), 1RM and EMG of barbell, dumbbell and Smith bench press, 12 trained men: https://pubmed.ncbi.nlm.nih.gov/21225489/
3. Saeterbakken and Fimland (2013), standing and seated barbell and dumbbell shoulder press, 15 men: https://pubmed.ncbi.nlm.nih.gov/23096062/
4. Strength Level, crowd-sourced standards, pages under https://strengthlevel.com/strength-standards/ : `dumbbell-bench-press`, `bench-press`, `dumbbell-shoulder-press`, `shoulder-press`, `dumbbell-curl`, `goblet-squat`, `front-squat`, `dumbbell-pullover`, `dumbbell-row`, `single-leg-dumbbell-deadlift`, `romanian-deadlift`, `dumbbell-bulgarian-split-squat`, `squat`, `dumbbell-lunge`, `dumbbell-wrist-curl`, `deadlift` (each followed by `/kg`)
5. Speirs et al. (2016), rear-foot-elevated split squat and back squat, 18 rugby players: https://pubmed.ncbi.nlm.nih.gov/26200193/ (manuscript: https://www.pure.ed.ac.uk/ws/files/22994927/00124278_900000000_96829.pdf)
6. Ekstrom et al. (2003), EMG of trapezius and serratus exercises: https://pubmed.ncbi.nlm.nih.gov/12774999/
7. Winwood et al. (2014), biomechanics of the farmer's walk, abstract and thesis chapter: https://ro.ecu.edu.au/ecuworkspost2013/535
8. Winwood et al. (2015), strongman against traditional training, thesis chapter: https://ro.ecu.edu.au/ecuworkspost2013/990
9. Holmstrup et al. (2018), maximum acceptable load of a one-hand carry, 51 adults: https://pmc.ncbi.nlm.nih.gov/articles/PMC6315369

Read by a research agent on 2026-12-14, with [4] `push-jerk`. The owner has not checked them.

10. Frey Law and Avin (2010), endurance time by joint, meta-analysis of 194 studies of static contractions: https://pmc.ncbi.nlm.nih.gov/articles/PMC2891087/
11. Garg et al. (2002), endurance time of the shoulder girdle by % of the maximum, 12 women, abstract: https://stacks.cdc.gov/view/cdc/188634
12. Soriano et al. (2022), overhead press and split jerk 1RM, 61 men and 21 women, abstract: https://ro.ecu.edu.au/ecuworkspost2013/10477
13. The effect of farmers walk exercise on performance measures up to three days post exercise (2022), 14 participants, conference abstract: https://digitalcommons.wku.edu/ijesab/vol16/iss1/212
