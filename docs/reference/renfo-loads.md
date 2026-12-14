# Loads of a proposed Renfo

What the loads prefilled in a proposed Renfo rest on ([ADR 0029](../explanation/adr/0029-planned-sessions-and-proposed-renfo.md)). The values live in `RenfoPlanner` (`src/Chalker.Domain/RenfoPlanner.cs`).

## Decisions of the owner (2026-12-13)

- A barbell load moves in steps of 5 kg, 2.5 kg on each side.
- A dumbbell or kettlebell load is the closest weight available.
- A dumbbell load is derived from the 1RM of a barbell lift.
- That no skill lists a kettlebell movement was not meant: the choice of movements is to rest on science. See [Kettlebell movements as support of a skill](kettlebell-support.md).

## Loads follow what was lifted

A movement done from a plan before starts from there, not from the 1RM (#323, rule chosen by the owner on 2026-12-14). From the last of the athlete's 30 latest validated plans in which it was done with a load, working sets of Renfo parts only:

- the heaviest load used;
- one step up when every planned set was done, each with 15 reps or more;
- one step down when a set had fewer than 12 reps;
- else the same.

A step is 5 kg on a barbell (never down under the empty bar), the next standard dumbbell or kettlebell, or 2.5 kg for a movement with neither. The shares below apply to a movement never done from a plan.

## Share of the 1RM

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
| DB Pullover | Bench press | 0.30 | C | [4]: 0.31 to 0.39 |
| DB Row, KB Row | Bench press | 0.45 | C | [4]: 0.39 to 0.46 |
| DB Single-leg Romanian deadlift | Romanian deadlift | 0.30 | C | [4]: 0.22 to 0.34; unclear whether one or two dumbbells are held |
| Wrist curl | Deadlift | 0.10 | D | [4]: 0.12 to 0.20; nothing links it to a lift |
| DB Step-down | Back squat | 0.20 | D | no data found |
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

## Barbell movements that are not lifts

A share of the 1RM of the reference lift, then the 65 % above, to the nearest 5 kg and never under the empty 20 kg bar (#318). Held movements (Front rack hold, Overhead hold) get no load. Numbers are read by a research agent on 2026-12-14; the owner has not checked them.

| Movement | Reference lift | Share | Grade | Basis |
|---|---|---|---|---|
| Barbell row | Bench press | 0.85 | C | [4] `bent-over-row`: 0.86 to 0.91 |
| Front rack lunge | Front squat | 0.65 | C | [4] `barbell-lunge`: 0.68 to 0.86, taken lower as the page does not say the bar is held in front |
| Incline bench press | Bench press | 0.75 | D | no data read: a cautious guess |
| Overhead shrug | Strict press | 0.90 | D | no data found for the overhead version |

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
