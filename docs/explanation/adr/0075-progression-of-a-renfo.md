# 0075. In the app, a proposed Renfo asks for more reps, then more load, from what was done and what was left

- Status: proposed
- Date: 2026-12-27
- Issues: #1365, epic #1364 (#1366 to #1372)
- Amends, for the app only: [0035](0035-types-of-renfo.md), the reps filled in and the step of load; [0070](0070-good-to-know-before-the-session.md) section 3, the answers now weigh in; [0073](0073-reps-of-a-movement-without-a-load.md) section 2, the reps after the first time
- Builds on: [0029](0029-planned-sessions-and-proposed-renfo.md), [0066](0066-local-first-app.md)

## Context

A proposed Renfo fills in 12 reps in base and 5 in strength. The load goes up only when every planned set reached 15 or 6, which the run does not say. An athlete who does what the run shows stays at the same reps and the same load for ever.

Three more faults were found on the way. By the formula of Epley, 85 % of the 1RM allows about 5.3 reps, so 5 sets of 5 leave almost nothing in reserve while the text asks to keep 1 to 3. A step of 5 kg on a light bar, or from one dumbbell to the next, takes the athlete out of the target. A movement without a load is proposed at half of the best, and doing just that never raises the best.

The site is frozen: what follows is for the app only.

## What the studies say, and what they do not

| Measured | Source | Read |
| --- | --- | --- |
| Adding reps or adding load gives similar gains over 8 weeks (38 trained adults, sets to failure): squat 1RM +2.0 kg for load, 90 % CI −2.4 to 7.8 | [Plotkin 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC9528903) | in part |
| The same over 10 weeks in 39 untrained adults | [Chaves 2024](https://pubmed.ncbi.nlm.nih.gov/38286426/) | search summary |
| Strength gains more from 80 % of the 1RM and over; going to failure does not consistently help | [ACSM 2026](https://pmc.ncbi.nlm.nih.gov/articles/PMC12965823) | in part |
| A load that follows the reps done beats a fixed plan (8 studies, 166 people, SMD 0.64); another analysis finds no significant difference (+2.07 kg, 95 % CI −0.32 to 4.46) | [Zhang 2021](https://pmc.ncbi.nlm.nih.gov/articles/PMC7994759/), [Hickmott 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC8762534) | in part |
| People say fewer reps in reserve than they have: by about 1 rep in a meta-analysis, less exactly over 12 reps; by about 2 in another study | [Halperin 2022](https://pubmed.ncbi.nlm.nih.gov/34542869/), [Armes 2020](https://www.frontiersin.org/articles/10.3389/fpsyg.2020.565416/full) | search summary; in part |
| Changing the number of sets by the recovery felt adds nothing (24 trained men, 10 weeks) | [Bartolomei 2024](https://pmc.ncbi.nlm.nih.gov/articles/PMC11343444) | in part |
| Lightening by the HRV: similar gains with about half the hard days in functional training (55 people); no added gain in resistance training (20 men) | [DeBlauw 2021](https://pmc.ncbi.nlm.nih.gov/articles/PMC8705715/), [de Oliveira 2019](https://pubmed.ncbi.nlm.nih.gov/30702985/) | in part; search summary |

**No study found tests the rule below, nor joins the reps done, the HRV, the fatigue and the soreness in one.** Following the reps done is supported; one rep at a time, the thresholds, the two misses and the sizes of the steps are conventions. Epley is an estimate, used here only to compare two loads.

## Decision

What was done decides the progression. The state of the day only adjusts the session of the day.

### 1. One question a movement

After the last working set of a movement counted in reps, the run asks how many more reps the athlete could have done, 0 to 5 or more, the scale of the first max search. It can be skipped, and no answer is never 0. The answer is kept on that last set.

### 2. What the next proposal asks

It reads the last session where the movement was done with the same prescription, as today (30 plans; power movements, loaded holds and the lift of a Renfo for its PR do not change).

| Last session | Next one |
| --- | --- |
| Every planned set done at one load, at the planned reps or more, 2 or more in reserve, or no answer | the fewest reps done in a set, plus 1, up to the top |
| The same, 0 or 1 in reserve | the same reps |
| The same, every set at the top, 1 or more in reserve, or no answer | one step of load, and the reps of section 3 |
| A set short of the plan, none under the bottom | the same reps and load |
| A set under the bottom | the same; at the second session in a row, one step of load down |

- **The bottom** is 12 in base and 3 in strength, or the planned reps when they are fewer.
- **Several loads in one session**: the load is found as today (#1350), and the reps do not change.
- **No answer counts as reps in reserve**, else an athlete who skips the question would stay stuck as now. A rise of one rep is small, and a miss corrects it.
- **The number of sets does not change.**

### 3. Steps of load, and the reps after one

- **A barbell steps by 2.5 kg**, no longer 5, and its first load from the 1RM is to the nearest 2.5 kg. The 1.25 kg plates that this needs are already among those the app loads a bar with. *This changes the owner's decision of 2026-12-13.*
- **The top in base is 15, or 20 when the next step is over 10 %**: every dumbbell and kettlebell, and a bar under 25 kg.
- **After a step, the reps are those that Epley gives for the same effort**, rounded down, from 8 to 12 in base and from 3 to 5 in strength:

| Step | Rise | From | Next |
| --- | --- | --- | --- |
| Bar 60 to 62.5 kg, base | 4 % | 15 | 12 |
| Bar 30 to 32.5 kg, base | 8 % | 15 | 11 |
| Dumbbell 10 to 12.5 kg | 25 % | 20 | 10 |
| Dumbbell 20 to 22.5 kg | 13 % | 20 | 12 |
| Kettlebell 24 to 32 kg | 33 % | 20 | 8 |
| Bar 100 to 102.5 kg, strength | 2.5 % | 6 | 5 |

Reps planned stay over 6 in base and at 6 or under in strength, so a plan still tells its prescription (0035).

### 4. Strength starts at 3 reps

5 × 3 at 85 % the first time, about 2 in reserve, then up to 6.

### 5. A movement without a load

The first time, 0073 applies. Then the reps go up by the table of section 2, up to 15, where they stay. They never go under what 0073 gives.

### 6. A day of great fatigue holds the rise

- **When:** fatigue of 7 or more (0 to 10), or soreness of 4 or more (0 to 6), as answered before the run.
- **What:** a movement of a proposed Renfo planned above the last time goes back to the reps and load of that time. The run says so, and the athlete can keep the plan in one tap.
- **A set missed that day is not a miss** in section 2. What went well counts.
- **A session lightened by the nights** is left as it is: the two do not add up. It does not count for the progression (#1366).
- **The HRV rule does not change** (0061). The nocturnal heart rate is shown, and decides nothing.

## Consequences

- Followed to the letter, a bar at 60 kg goes from 12 to 15 reps, then to 62.5 kg, in 4 sessions.
- The run gains a question a movement and shows the target: the mockup #1367 decides how. The sentence of 0070 that says what the answers are for changes with it.
- One column more in the database of the app, for the reps in reserve. The two misses are read from the history, nothing else is stored.
- Sessions done before go on from their reps and loads, without a jump.
- A new 1RM still does not move a load that follows what was lifted.
- Some steps stay too large: from a kettlebell of 4 kg to 8 kg, the athlete falls under the bottom and comes back down.
- The comparison keeps the rule of the site (`asSite`); tests of the app cover this one.

## Alternatives considered

- **Only show the target in the run.** The athlete then has to decide each time to go past what is written.
- **Fill in the top of the target at once.** Too hard right after a step of load.
- **Go up on the reps alone, without the question.** One tap less, but a set of 12 at the limit and an easy one would get the same rise.
- **Keep the step of 5 kg.** From 30 to 35 kg, 15 reps become 8.
- **Add sets.** More volume helps with diminishing returns, and the session would pass its hour.
- **One score from the HRV, heart rate, fatigue and soreness.** Refused by 0064; none is validated.
