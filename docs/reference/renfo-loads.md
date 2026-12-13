# Loads of a proposed Renfo

What the loads prefilled in a proposed Renfo rest on ([ADR 0029](../explanation/adr/0029-planned-sessions-and-proposed-renfo.md)). The values live in `RenfoPlanner` (`src/Chalker.Domain/RenfoPlanner.cs`).

## Decisions of the owner (2026-12-13)

- A barbell load moves in steps of 5 kg, 2.5 kg on each side.
- A dumbbell or kettlebell load is the closest weight available.
- A dumbbell load is derived from the 1RM of a barbell lift.
- That no skill lists a kettlebell movement was not meant: the choice of movements is to rest on science. Research on kettlebells is under way; this page does not cover its result.

## Share of the 1RM

A barbell or dumbbell load is 65 % of the (estimated) 1RM, for 4 sets of 12 to 15 reps. At that load one set taken to failure gives about 17 reps on average (standard deviation about 4 between people) [1], so a first set of 12 to 15 leaves about 2 to 5 reps in reserve. With 4 sets and 90 s of rest, later sets are probably much closer to failure; no study tested this.

## Dumbbell shares

A share is the estimated 1RM of the movement for **one** dumbbell, as a fraction of the 1RM of the reference lift. Grades: **A** measured on the same two lifts; **B** derived from a measurement with another implement; **C** crowd-sourced standards only; **D** no usable evidence.

"Applied" is what the code does. "Suggested" is what the research suggests where it differs; **the owner has not decided on these**.

| Movement | Reference lift | Applied | Suggested | Grade | Basis |
|---|---|---|---|---|---|
| DB Bench press | Bench press | 0.40 | | A | [2]: dumbbells 17 % below barbell, so about 0.415 each; [4] |
| DB Strict press | Strict press | 0.40 | 0.45 | A | [3]: standing dumbbells about 7 % below barbell, so about 0.465 each; [4] |
| DB Bulgarian split squat | Back squat | 0.25 | | B | [5]: barbell version about 0.49 of the back squat in total; [4] |
| Bicep curl | Strict press | 0.25 | 0.33 | C | [4]: 0.30 to 0.39 |
| DB Goblet squat | Front squat | 0.45 | 0.40 | C | [4]: 0.32 to 0.45 |
| DB Pullover | Bench press | 0.30 | | C | [4]: 0.31 to 0.39 |
| DB Row | Bench press | 0.45 | | C | [4]: 0.39 to 0.46 |
| DB Single-leg Romanian deadlift | Romanian deadlift | 0.30 | | C | [4]: 0.22 to 0.34; unclear whether one or two dumbbells are held |
| DB Front rack lunge | Front squat | 0.30 | | C, weak | [4]: 0.22 to 0.34, for a lunge with the dumbbells at the sides |
| Wrist curl | Deadlift | 0.10 | | D | [4]: 0.12 to 0.20; nothing links it to a lift |
| DB Step-down | Back squat | 0.20 | | D | no data found |
| DB Prone overhead raise | Strict press | 0.15 | no prefill | D | no load data found; [6] measures muscle activation only |

Also suggested and **not decided**: leave the load empty when the target is well below the lightest dumbbell (10 kg), for example under 8 kg. Today the prone overhead raise, and often the wrist curl and curl, are prefilled with 10 kg.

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
