# Review of the proposed Renfo against training research

A review, made on 2026-12-14, of how a proposed Renfo loads the muscles of the skills it is planned for ([ADR 0026](../explanation/adr/0026-movements-that-support-a-skill.md), [ADR 0029](../explanation/adr/0029-planned-sessions-and-proposed-renfo.md)). It covers `RenfoPlanner`, `LoadProgression` and the `supportedBy` lists of `seed/skills.json`, as they were on `main` that day. The owner then framed an answer to the first two weaknesses, in [Types of Renfo](#types-of-renfo); the others are not decided.

## Verdict

The proposal is a sound general hypertrophy session for the muscles of a skill. It is not the session most likely to bring the skill closer: the dose is the same for every skill, and no movement resembles the skill.

## Limits of this review

- Almost no study tests whether a loaded movement improves a gymnastics skill. The weaknesses rest on general principles (specificity, load, volume), not on trials skill by skill.
- The proposals were simulated for the 34 skills with a Python port of `RenfoPlanner.For`, not with the C# code.
- The sources were found by web search and read mostly as abstracts or search summaries; the search was not systematic. The owner has not checked them.

## Weaknesses

The most important first.

### 1. One dose for every skill, not suited to maximal strength

Every movement is proposed as 4 sets of 12 to 15 reps at 65 % of the 1RM, whatever the skill. Many goals are 1 to 5 reps (Strict pull-up 3, Strict handstand push-up 3, Bar muscle-up 2, Strict ring muscle-up 1): what limits them is maximal strength relative to body weight. Heavy loads give larger gains in 1RM than light or moderate ones, for the same hypertrophy [1] [2] [3].

### 2. Nothing resembles the skill

The `supportedBy` lists hold loaded movements only: no practice of the skill, no regression of it.

- **Pulling:** no vertical pull. Even a guided vertical pull carries over poorly: among 25 trained men, the 1RM of the lat pull did not correlate with the number of pull-ups (r = 0.09) [4]; a study of 28 swimmers concludes the two should not replace one another [5].
- **Core:** Box knee raise, Hanging knee raise and Toes-to-bar get Overhead squat, Front rack hold, Farmer carry, DB Pullover and Romanian deadlift. The hanging knee-up is itself among the exercises with the highest abdominal activity [6].
- **Holds:** isometric gains are specific to the joint angle trained [7]. An Overhead hold with a barbell probably carries little to balance on the hands (inference).
- **Push-up:** the one tested link. Bench press improved the push-up level, but less than push-up progressions did [8].

The bodyweight movements of [Bodyweight movements as a fallback support of a skill](bodyweight-fallbacks.md) are meant for a place without equipment; they are not proposed beside the loaded ones.

### 3. The muscle model is too coarse, and the level of a link is not used

- The catalogue has 13 muscle groups, without hip flexors, serratus anterior or rotator cuff. The prime movers of Toes-to-bar and the stabilisers of a handstand are invisible to the planner.
- `RenfoPlanner.For` reads the order of a `supportedBy` list only. The level (principal, secondary, support) and the evidence code change nothing: a support movement gets the dose of a principal one.

### 4. Little volume, some of it redundant, and no view of the week

For one skill, the simulated proposal has 2 parts and lasts 32 to 38 minutes of the hour allowed, with 4 to 8 sets for each principal muscle. The second movement often repeats the first, and the two cannot be a superset since they share a principal muscle:

| Skill | Proposal |
| --- | --- |
| Kipping, Strict and Deficit handstand push-up | Strict press, then DB Strict press. Triceps are principal in neither. |
| Push-up | Bench press, then DB Bench press |
| Air squat | Back squat, then Front squat |

Nothing counts how often a muscle is trained in the week, nor the work already done in the WODs. A meta-regression suggests that the sets done on the tested movement itself, and the weekly frequency, are what count for strength [9]; its text could not be read, so the figures are unchecked.

### 5. Power movements dosed like hypertrophy work

Hang power clean, Push jerk and Hang power snatch (Double-under, Triple-under) are proposed as 4 sets of 12 in a superset. Power work is usually done in sets of 1 to 6 reps, since power falls as a set goes on [10]. Their link to rope skipping is itself an inference.

### 6. Held movements have no load and never progress

Farmer carry and the movements counted in seconds get 30 seconds and no load. `LoadProgression` skips a planned set without reps, so neither their time nor their load ever moves.

### 7. Progression steps down too easily, by steps that are too large

- One set under 12 reps lowers the load, though later sets fall naturally with 90 seconds of rest. Raising it needs every set at 15.
- A barbell moves by 5 kg, about 17 % on a Strict press of 30 kg. A kettlebell goes from 16 to 24 kg, half as much again. Dumbbells stop at 22.5 kg.

### 8. Pairing and order

- A superset avoids a shared principal muscle only. DB Row with Bicep curl is proposed for 8 pulling skills, though the biceps assist the row; Farmer carry with DB Pullover or DB Row tires the grip of both.
- Parts are ordered by size, supersets first, not by how much a movement matters. Strength gains are largest on the exercises done first in a session [11].

## What holds up

- Supersets give the same strength, endurance and hypertrophy as usual sets in less time; pairing opposed muscles even allows more reps [12].
- A rest of 90 seconds is enough for hypertrophy; no gain was detected beyond it [13].
- Starting a few reps from failure fits the evidence: closeness to failure matters for hypertrophy, little for strength [14].
- Raising the load once the top of a rep range is reached is a sound principle.

## Types of Renfo

The frame the owner set on 2026-12-14 to answer weaknesses 1 and 2. Nothing of it is built. What is marked "proposed" is not yet approved.

### Decided

- A proposed Renfo has a type: **base**, **strength** or **transfer**. "Strength" here is a type of Renfo, not the Strength part of a session.
- Chalker proposes the type from the athlete's progress on the skill, and the athlete can change it.

The owner's aims are wider: to build strength, power or muscular endurance, to carry strength and power over to a skill so as to unlock it, and to improve lift PRs. The three types are a first version.

### What a type changes

A prescription is what Chalker asks for a movement once it is chosen: sets, reps, load and rest. Today there is one, the constants of `RenfoPlanner`, for every movement.

| Type | Movements | Prescription |
| --- | --- | --- |
| Base | those of `supportedBy`, as today | 4 sets of 12 to 15 reps at 65 % of the 1RM, 90 seconds of rest, supersets |
| Strength | the same | 4 or 5 sets of 3 to 6 reps at 80 to 88 %, 2 to 3 minutes of rest (proposed) |
| Transfer | first the skill or a regression of it, then one or two loaded movements | the regression far from failure, then as in strength (proposed) |

Base and strength differ by the prescription; transfer differs by what the session holds.

The base prescription sits in what convention calls the hypertrophy zone, but it builds strength too: moderate loads did clearly better than light ones, and heavy loads only a little better than moderate ones, without reaching significance [2]. It probably suits a beginner about as well as a heavy one (inference), and it is the right one for isolation movements. So it stays.

### Proposed: a category on each movement

The prescription depends on the type of the Renfo and on a category of the movement: a Bicep curl keeps 12 to 15 reps in a strength Renfo. The 33 movements of `supportedBy`:

| Category | Movements | In a strength Renfo |
| --- | --- | --- |
| Compound, barbell (10) | Bench press, Incline bench press, Strict press, Push press, Back squat, Front squat, Overhead squat, Front rack lunge, Romanian deadlift, Barbell row | strength prescription |
| Compound, dumbbell or kettlebell (10) | DB Row, KB Row, DB Bench press, DB Strict press, KB Strict press, DB Goblet squat, KB Goblet squat, DB Bulgarian split squat, DB Step-down, DB Single-leg Romanian deadlift | strength prescription when a bell heavy enough exists, else base |
| Isolation or stability (7) | Bicep curl, Wrist curl, DB Pullover, DB Prone overhead raise, Overhead shrug, Standing calf raise, KB Bottom-up press | base prescription |
| Held (3) | Overhead hold, Front rack hold, Farmer carry | a time, with a load that progresses |
| Power (3) | Hang power clean, Hang power snatch, Push jerk | few reps, in every type |

- Open to question: Overhead squat in heavy sets of 3 to 6, which asks much of technique, and DB Pullover as isolation.
- Dumbbells stop at 22.5 kg and kettlebells go from 16 to 24 kg, so a strength Renfo will rest mostly on the barbell.
- The three power movements would get a short prescription at once, without waiting for a power type (weakness 5).

### Proposed: the type Chalker suggests

Thresholds put forward in the discussion, not drawn from research:

| Progress on the skill | Type |
| --- | --- |
| Not started, and no 1RM on the lifts concerned | base |
| Available but not yet done, 1RMs known | strength |
| Started: a first rep done, levels left to reach | transfer |

### Needed for transfer

One or two regressions for each of the 34 skills (negatives, holds, an assisted version), to research and have the owner approve. Some are already skills or movements of the catalogue (Box pull-up, Pike push-up, Wall walk, Handstand hold); others are to add. [Bodyweight movements as a fallback support of a skill](bodyweight-fallbacks.md) covers a part.

### Proposed order, and what is left out

1. Strength: one more prescription and a category on each movement, no new data.
2. Transfer: the regressions first.
3. Later: power and endurance types. Improving lift PRs starts from a lift, not from a skill, and would be a feature of its own.

## Sources

1. Schoenfeld et al. (2017), low against high loads, meta-analysis: https://pubmed.ncbi.nlm.nih.gov/28834797/
2. Lopez et al. (2021), load, hypertrophy and strength, network meta-analysis: https://pubmed.ncbi.nlm.nih.gov/33433148/
3. Schoenfeld et al. (2021), the repetition continuum re-examined: https://pmc.ncbi.nlm.nih.gov/articles/PMC7927075/
4. Pull-ups and lat pull, 25 trained men: https://pubmed.ncbi.nlm.nih.gov/26176615/
5. Halet et al. (2009), 1RM lat pull and pull-ups, 28 women swimmers: https://pubmed.ncbi.nlm.nih.gov/19620915/
6. EMG of abdominal exercises, among them the hanging knee-up with straps: https://pubmed.ncbi.nlm.nih.gov/16649890/
7. Oranchuk et al. (2019), isometric training, systematic review: https://pubmed.ncbi.nlm.nih.gov/30580468/
8. Kotarsky et al. (2018), push-up progressions against bench press, 23 men, 4 weeks: https://pubmed.ncbi.nlm.nih.gov/29466268/
9. Pelland et al., weekly volume and frequency, meta-regressions (preprint): https://sportrxiv.org/index.php/server/preprint/view/460
10. Power training with individualised repetitions against traditional sets, 25 men: https://www.ncbi.nlm.nih.gov/pmc/articles/PMC5650159/
11. Nunes et al. (2021), exercise order, meta-analysis: https://pubmed.ncbi.nlm.nih.gov/32077380/
12. Zhang et al. (2025), supersets against traditional sets, meta-analysis: https://www.ncbi.nlm.nih.gov/pmc/articles/PMC12011898/
13. Singer et al. (2024), rest between sets and hypertrophy, Bayesian meta-analysis: https://www.ncbi.nlm.nih.gov/pmc/articles/PMC11349676/
14. Robinson et al. (2024), proximity to failure, meta-regressions: https://pubmed.ncbi.nlm.nih.gov/38393985/
