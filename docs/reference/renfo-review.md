# Review of the proposed Renfo against training research

A review, made on 2026-12-14, of how a proposed Renfo loads the muscles of the skills it is planned for ([ADR 0026](../explanation/adr/0026-movements-that-support-a-skill.md), [ADR 0029](../explanation/adr/0029-planned-sessions-and-proposed-renfo.md)). It covers `RenfoPlanner`, `LoadProgression` and the `supportedBy` lists of `seed/skills.json`, as they were on `main` that day. The owner then framed an answer to the first two weaknesses, in [Types of Renfo](#types-of-renfo), recorded in [ADR 0035](../explanation/adr/0035-types-of-renfo.md); the others are not decided.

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

Farmer carry and the movements counted in seconds get 30 seconds and no load (since then, Farmer carry gets a load from the deadlift, see [Loads](renfo-loads.md#farmer-carry)). `LoadProgression` skips a planned set without reps, so neither their time nor their load ever moves.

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

The frame the owner set on 2026-12-14 to answer weaknesses 1 and 2. Built so far: the families of variants (#351), the two added movements (#352), Air squat left out (#353), the two marks with the short sets of the power movements (#354), and the base and strength types with their prescriptions, proposed from the progress on each skill (#355). The loads of heavy sets follow the reps of their own target (#357). The athlete can change the type of a skill (#356). Not yet: transfer (#361). What is marked "proposed" is not yet approved. The decisions, and how the code carries them, are in [ADR 0035](../explanation/adr/0035-types-of-renfo.md).

### Decided

- There are three types: **base**, **strength** and **transfer**. "Strength" here is a type, not the Strength part of a session.
- The type belongs to each chosen skill, not to the Renfo: a movement takes the prescription of the skill it supports. Chalker proposes the type of a skill from the athlete's progress on it, and the athlete can change it, skill by skill.
- A movement that supports two chosen skills of different types is proposed once, with the strength prescription.
- Transfer is built after base and strength (#361): it opens with the practice of the skill, then one or two loaded movements. The cardio skillset has none.

The owner's aims are wider: to build strength, power or muscular endurance, to carry strength and power over to a skill so as to unlock it, and to improve lift PRs. The three types are a first version.

### What a type changes

A prescription is what Chalker asks for a movement once it is chosen: sets, reps, load and rest. Today there is one, the constants of `RenfoPlanner`, for every movement.

| Type | Movements | Prescription |
| --- | --- | --- |
| Base | those of `supportedBy`, as today | 4 sets of 12 to 15 reps at 65 % of the 1RM, 90 seconds of rest, supersets |
| Strength | the same | 5 sets of 3 to 6 reps (5 prefilled) at 85 % of the 1RM, 2 min 30 of rest |
| Transfer | first the skill or a regression of it, then one or two loaded movements | the regression far from failure, then as in strength (proposed) |

Base and strength differ by the prescription; transfer differs by what the session holds.

The base prescription sits in what convention calls the hypertrophy zone, but it builds strength too: moderate loads did clearly better than light ones, and heavy loads only a little better than moderate ones, without reaching significance [2]. It probably suits a beginner about as well as a heavy one (inference), and it is the right one for isolation movements. So it stays.

### Decided: a mark on a few movements

A movement is proposed whatever the type; the type and the movement together set its prescription. Chalker already knows a held movement (`RenfoPlanner.IsHeld`) and the implement of a movement (`implements` in `seed/movements.json`). Only two marks are new, on 10 of the 33 movements of `supportedBy`:

| Mark | Movements | Effect |
| --- | --- | --- |
| Isolation (7) | Bicep curl, Wrist curl, DB Pullover, DB Prone overhead raise, Overhead shrug, Standing calf raise, KB Bottom-up press | keeps 12 to 15 reps in a strength Renfo |
| Power (3) | Hang power clean, Hang power snatch, Push jerk | 5 sets of 3 reps at 65 % in every type, never in a superset |

A movement without a mark takes the prescription of the type:

| Movement | In a base Renfo | In a strength Renfo |
| --- | --- | --- |
| No mark, barbell (11): Bench press, Incline bench press, Strict press, Push press, Back squat, Front squat, Overhead squat, Front rack lunge, Romanian deadlift, Barbell row, Pendlay row | 4 sets of 12 to 15 at 65 % | 5 sets of 3 to 6 at 85 % |
| No mark, dumbbell or kettlebell (11 or 12): DB Row, KB Row, DB Bench press, DB Strict press, KB Strict press, DB Goblet squat, KB Goblet squat, DB Cyclist goblet squat (and KB, to settle), DB Bulgarian split squat, DB Step-down, DB Single-leg Romanian deadlift | 4 sets of 12 to 15 at 65 % | as the barbell when a bell heavy enough exists, else 4 sets of 12 to 15 |
| Isolation (7) | 4 sets of 12 to 15 at 65 % | 4 sets of 12 to 15 at 65 % |
| Held (3): Overhead hold, Front rack hold, Farmer carry | 30 to 45 seconds | 30 to 45 seconds, with a load that progresses |
| Power (3) | 5 sets of 3 at 65 % | 5 sets of 3 at 65 % |

- The owner approved on 2026-12-14 that Overhead squat has no mark. It is hard through mobility and balance, not speed, so it is not a power movement; and its load is a share of its own 1RM, which already holds its difficulty (reasoning, no study sought).
- The owner approved the strength prescription on 2026-12-14: 5 sets, 5 reps prefilled with a target of 3 to 6, 85 % of the 1RM, 2 min 30 of rest.
- The owner approved the power prescription on 2026-12-14, after this page was first written: 5 sets of 3 reps at 65 % of the 1RM, 2 minutes of rest, never in a superset, whatever the type of the skill. Short sets at a moderate load keep the bar fast [10].
- Dumbbells stop at 22.5 kg and kettlebells go from 16 to 24 kg, so a strength Renfo will rest mostly on the barbell.
- The three power movements would get their short prescription at once, without waiting for a power type (weakness 5).

### Movements the owner wants to add

Asked for on 2026-12-14. Goblet squat is already in the catalogue, as DB Goblet squat and KB Goblet squat, and supports Air squat. The two others are new, and counted in the table above:

| Movement | What it is | Mark |
| --- | --- | --- |
| Pendlay row | a barbell row pulled from the floor at each rep, the back near horizontal | none |
| DB Cyclist goblet squat | a goblet squat with the heels raised and the feet close, which puts more of the work on the quads | none |

What research says of the skills they support. No study tests either movement against a skill, and none was found on the Pendlay row itself; the owner approved the levels below on 2026-12-14.

| Movement | Skills | Level | Evidence | Basis |
| --- | --- | --- | --- | --- |
| Pendlay row | Ring row | principal | inference | Nothing sets it apart from Barbell row, so it takes its links. A standing bent-over row works the whole back and loads the lumbar spine most; the inverted row works the lats most [15]. |
| Pendlay row | Box chest-to-bar pull-up, Single-leg box chest-to-bar pull-up, Chest-to-bar pull-up | secondary | inference | As Barbell row. |
| Pendlay row | Strict chest-to-bar pull-up, Lay-to-stand rope pull | secondary | inference | As Barbell row, on two skills added by ADR 0038; the lay-to-stand rope pull takes Barbell row too (owner, 2026-12-15). |
| Pendlay row, then Barbell row | The twelve skills below | that of DB Row for the skill | inference | As DB Row, which they follow in the list. |
| DB Cyclist goblet squat | Pistol squat | secondary | inference | Raised heels give depth [16]; a steeper decline under a single-leg squat moves work to the knee extensors [17]; a goblet squat targets the quads [18]. Two-legged, so no balance; the raised heels go round ankle mobility rather than train it. |
| DB Cyclist goblet squat | Air squat | secondary | inference, weaker | Helps mostly an athlete whose ankles keep them from depth: a limited ankle cuts knee flexion and quad activity [19]. |

**Barbell rows for the skills that had none** (owner, 2026-12-14, after this page was first written). Twelve skills list DB Row without a barbell row: Box pull-up, Single-leg box pull-up, Kipping pull-up, Strict pull-up, Box muscle-up, Single-leg box muscle-up, Bar muscle-up, Butterfly pull-up, Ring muscle-up, Strict ring muscle-up, Rope climb and Legless rope climb. Dumbbells stop at 22.5 kg, so for them strength would change nothing. They get Pendlay row then Barbell row, right after DB Row, at the level DB Row has for the skill. Ring row and the three chest-to-bar skills, which already list Barbell row, get Pendlay row just before it. The work is #352.

Also approved on 2026-12-14: Pendlay row takes the muscles and the share of Barbell row (0.85 of Bench press), DB Cyclist goblet squat those of DB Goblet squat (0.40 of Front squat), as a start ([Loads of a proposed Renfo](renfo-loads.md)). Still to settle: whether the cyclist goblet squat also comes with a kettlebell.

### Decided: families of variants

Approved by the owner on 2026-12-14. Movements that are variants of one gesture form a family, and a proposed Renfo takes at most one movement of a family. What was called a family of skills (Pulling, Inversion...) is a "skillset" since #350, in the interface and in the code, so that "family" is free for this; the owner chose the name on 2026-12-14, an anglicism accepted in the French interface. The keys of the skillsets did not change, and the column of the order an athlete saved keeps its name, `family_order`. A lift keeps its own `family` in `seed/movements.json`, used for the 1RM, so the code has another name for the family of variants.

- It removes the repeats of weakness 4 (Strict press then DB Strict press, Bench press then DB Bench press).
- It gives variety without breaking progression: the die, or a rotation every few weeks, swaps a movement for a variant of its family.
- Which variant a skill takes (owner, 2026-12-14, after this page was first written): a skill in strength takes the first variant of its list that can take the strength prescription, so Pendlay row rather than DB Row when the dumbbell would be too light; a skill in base takes the first.
- In the code a movement names its gesture with `variantOf` ([ADR 0035](../explanation/adr/0035-types-of-renfo.md)).
- A skill can then list more than 4 movements. The limit (`SkillCatalogue.MaxSupports`) came from the issue that created the links (#203), to keep only defensible ones; nothing technical needs it. The order of a list stays the order of priority.

Movements are not drawn at random at each session. Some variation may help hypertrophy and motivation, but too much or random rotation may hold strength gains back [20] (abstract only); and `LoadProgression` starts from what was lifted last time on the same movement.

The families, approved by the owner on 2026-12-14:

| Family | Movements |
| --- | --- |
| Row | Barbell row, Pendlay row, DB Row, KB Row |
| Horizontal press | Bench press, DB Bench press, Incline bench press |
| Overhead press | Strict press, DB Strict press, KB Strict press |
| Squat | Back squat, Front squat, DB Goblet squat, KB Goblet squat, DB Cyclist goblet squat |
| Single-leg squat | DB Bulgarian split squat, Front rack lunge, DB Step-down |

Every other movement is alone in its family.

Supersets survive the rule. In a simulation of one skill at a time, with the two new movements and without Air squat, 28 of the 33 skills still get at least one superset. The 5 without one had none before either: Push-up (one movement left), the three handstand push-ups (Strict press and Push press share the delts) and Pistol squat. What the rule removes is the repeated movement that stood alone, so these sessions get shorter: 1 movement for Push-up, 2 for Ring row, Bar dip, Ring dip, the handstand push-ups and Pistol squat. Longer lists, with movements of other families, would fill them.

**Air squat is no longer offered when choosing a Renfo** (owner, 2026-12-14). Its four supporting movements are loaded squats of one family, an athlete who can do them can already do an Air squat, and its goal of 20 reps is best trained by the Air squat itself (specificity; that is the transfer type). It stays a skill of the tree, required by Pistol squat. This is a mark on the skill, not a rule on the number of movements left: Push-up also has its three movements in one family, yet its link to Bench press is the only one tested [8], so it keeps a Renfo of one movement.

### Decided: the type Chalker proposes for a skill

Approved by the owner on 2026-12-14. The thresholds are reasoning, not drawn from a study.

| Progress on the skill | Type |
| --- | --- |
| Available: its requirements are achieved, no rep done | strength when a 1RM exists, else base |
| First rep done, or in progress | transfer (#361); for the cardio skillset, which has none: strength when the goal is 5 reps or fewer and a 1RM exists, else base |
| Achieved | base |
| Single-under, Double-under, Triple-under and the two crossover rope skills (owner, 2026-12-15), whatever the progress | base, until a power type exists |

- Without a 1RM Chalker cannot work out a heavy load; and an athlete without a record progresses well on the base prescription (inference).
- Once a first rep is done, practising the skill is what brings most (specificity): that is transfer.

### Decided: skills of different types in one Renfo

Nothing requires one type for a whole session: what a movement develops depends on how that movement is done, and programmes that vary the load do at least as well for strength as those that keep it [21]. Those studies vary the load between sessions; within one session it is an inference.

- A movement shared by two skills of different types takes the strength prescription. The skill in base loses little, since hypertrophy comes at any load [1] [2]; the skill in strength needs the heavy load. Doing the movement twice, heavy then light, was set aside: a longer session, and two loads to progress for one movement.
- The conflict is rare: an isolation movement keeps 12 to 15 reps, a bell too light falls back to base, and strength is not proposed without a 1RM.
- Parts with the strength prescription come first [11].
- A superset holds two movements of the same prescription only: a part is repeated a fixed number of times with one rest.

### Needed for transfer

One or two regressions for each of the 34 skills (negatives, holds, an assisted version), to research and have the owner approve. Some are already skills or movements of the catalogue (Box pull-up, Pike push-up, Wall walk, Handstand hold); others are to add. [Bodyweight movements as a fallback support of a skill](bodyweight-fallbacks.md) covers a part.

### Proposed order, and what is left out

The work is the milestone "M9 Renfo types", epic #348, whose issues carry the acceptance criteria.

1. Strength: one more prescription and a mark on ten movements, no new data.
2. Transfer: the regressions first, as work of its own.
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
14. Robinson et al. (2024), proximity to failure, meta-regressions: https://pubmed.ncbi.nlm.nih.gov/38970765/
15. Fenwick, Brown and McGill (2009), inverted, bent-over and one-arm cable rows, 7 men: https://pubmed.ncbi.nlm.nih.gov/19197209/
16. Foot position in front and back squats (2025): https://pmc.ncbi.nlm.nih.gov/articles/PMC12820588
17. Single-limb squats on declines (2008): https://nata.kglmeridian.com/downloadpdf/view/journals/attr/43/5/article-p477.pdf
18. Collins et al. (2021), goblet squat against landmine squat: https://pubmed.ncbi.nlm.nih.gov/34341315/
19. Restricted ankle dorsiflexion in a squat: https://pubmed.ncbi.nlm.nih.gov/22100617/
20. Kassiano et al. (2022), varying resistance exercises, systematic review: https://pubmed.ncbi.nlm.nih.gov/35438660/
21. Moesgaard et al. (2022), periodized against non-periodized and linear against undulating training, meta-analysis: https://pubmed.ncbi.nlm.nih.gov/35044672/
