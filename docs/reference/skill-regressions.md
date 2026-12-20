# Regressions of each skill for the transfer Renfo

Research on what opens a transfer Renfo: the skill itself once the athlete has done one rep, else a regression of it ([Types of Renfo](renfo-review.md#types-of-renfo), #359). Proposed on 2026-12-14. The first 33 skills were signed off by the owner on 2026-12-14; those added by [ADR 0038](../explanation/adr/0038-skill-tree-covers-rx.md) are [below](#skills-added-by-adr-0038), signed off by the owner on 2026-12-15, as is the absence of Transfer for the `cardio` skillset. It is in `seed/skills.json` and `seed/movements.json` since #360.

No study was found that tests whether any of these regressions brings its skill closer, except partly for the pull-up and the push-up; the search was not systematic.

## Regressions

For each skill that can have a Renfo (all but `air-squat`), in order, the most useful first. Format: movement (evidence code). **Bold** marks a movement to add to the catalogue; the others are in `seed/movements.json` under that exact name, or are the skill that comes before in the tree.

| Skills | Regressions |
| --- | --- |
| `ring-row` | Ring row with the body more upright (inference) |
| `box-pull-up` | Ring row (inference), Chin-over-bar hold (inference) |
| `single-leg-box-pull-up` | Box pull-up (coaching), **Negative pull-up** (coaching) |
| `strict-pull-up` | **Negative pull-up** (weakTraining), Single-leg box pull-up (coaching) |
| `kipping-pull-up`, `butterfly-pull-up` | **Kip swing** (coaching), Single-leg box pull-up for the first, Kipping pull-up for the second (coaching) |
| `box-chest-to-bar-pull-up` | Box pull-up (inference) |
| `single-leg-box-chest-to-bar-pull-up` | Box chest-to-bar pull-up (inference) |
| `chest-to-bar-pull-up` | Single-leg box chest-to-bar pull-up (inference), Kipping pull-up (inference) |
| `box-muscle-up` | Box chest-to-bar pull-up (inference), Box dip (inference) |
| `single-leg-box-muscle-up` | Box muscle-up (inference) |
| `bar-muscle-up` | Single-leg box muscle-up (coaching), Chest-to-bar pull-up (inference) |
| `push-up` | Knee push-up (weakTraining) |
| `bar-dip` | Box dip (emg), **Negative bar dip** (coaching) |
| `ring-dip` | **Negative ring dip** (coaching), Ring support hold (coaching) |
| `ring-muscle-up` | **Toe-assisted ring muscle-up** (coaching), Ring dip (coaching) |
| `strict-ring-muscle-up` | **Toe-assisted ring muscle-up** (coaching), **False-grip ring pull-up** (coaching) |
| `wall-walk` | Half wall walk (inference, [#793](#skills-added-by-793)), **Box pike walk** (coaching), Inchworm (inference) |
| `wall-handstand-hold` | Wall walk (coaching), **Box pike walk** (coaching) |
| `kipping-handstand-push-up` | Box pike push-up (coaching), Pike push-up (coaching) |
| `strict-handstand-push-up` | **Negative handstand push-up** (coaching), Box pike push-up (coaching) |
| `deficit-handstand-push-up` | Handstand push-up (inference), Box pike push-up with the hands raised (coaching) |
| `freestanding-handstand` | **Handstand scissor balance** (coaching), Handstand hold (coaching) |
| `handstand-walk` | **Handstand shoulder tap** (coaching), Wall walk (coaching) |
| `box-knee-raise` | Hollow hold (coaching), Dead hang (inference) |
| `hanging-knee-raise` | Box knee raise (inference), Dead hang (inference) |
| `toes-to-bar` | Hanging knee raise (emg), **Kip swing** (coaching) |
| `pistol-squat` | Box pistol squat (coaching), **Assisted pistol squat** (coaching) |
| `single-under` | **Jump without rope** (coaching) |
| `double-under` | Single under with a higher jump (coaching), **Jump without rope** (coaching) |
| `triple-under` | Double under with a higher jump (coaching) |
| `rope-climb` | **Lying-to-standing rope climb** (coaching) |
| `legless-rope-climb` | Rope climb (inference), **Lying-to-standing rope climb** (coaching) |

A movement counted in centimetres (Box pull-up, Box pike push-up, Box dip, Box pistol squat...) gets easier with a higher box: the height is the progression.

## Skills added by ADR 0038

Proposed and signed off by the owner on 2026-12-15. Most have no source: the regression is then the step that comes before in the tree, coded `inference`. The `coaching` ones rest on the pages listed below, of which only the search summaries were read. The prescription is the one signed off above.

| Skill | Regressions |
| --- | --- |
| `strict-chest-to-bar-pull-up` | Strict pull-up (inference), Chin-over-bar hold (coaching [N5]) |
| `knee-push-up` | Scap push-up (inference), Knee push-up with the hands raised (inference) |
| `ring-support-hold` | Box dip (inference), Push-up (inference) |
| `pike-push-up` | Push-up (inference) |
| `box-pike-push-up` | Pike push-up (coaching [N1]) |
| `chest-to-wall-handstand-push-up` | Strict handstand push-up (coaching [N1]), Wall walk (inference) |
| `freestanding-handstand-push-up` | Chest-to-wall handstand push-up (coaching [N1]), Handstand hold (inference) |
| `ring-handstand-push-up` | Deficit handstand push-up (inference), Ring support hold (inference) |
| `handstand-pirouette` | Handstand walk (inference), Handstand shoulder tap (inference) |
| `hollow-hold` | Dead bug (inference) |
| `arch-hold` | Glute bridge (inference) |
| `kip-swing` | Hollow hold (inference), Arch hold (inference) |
| `knees-to-elbows` | Hanging knee raise (coaching [N2]), Kip swing (coaching [N2]) |
| `v-up` | Hollow hold (inference), Dead bug (inference) |
| `l-sit` | L-sit tucked (coaching [N3]), Ring support hold (coaching [N3]) |
| `hip-extension` | Glute bridge (inference) |
| `ghd-sit-up` | GHD sit-up to parallel only (coaching [N2]), Hip extension (inference) |
| `box-pistol-squat` | Box pistol squat on a higher box (inference), Air squat (inference) |
| `crossover-single-under` | Single under (inference) |
| `double-under-crossover` | Crossover single-under (inference), Double under (inference) |
| `rope-pull-to-stand` | Ring row (inference) |
| `rope-foot-lock` | Foot lock seated on a box (coaching [N4]), Dead hang (inference) |
| `pegboard` | Legless rope climb (inference), Chin-over-bar hold (inference) |
| `burpee` | Burpee stepping the feet (coaching [N5]), Push-up (inference) |
| `box-step-up` | Box step-up on a lower box (inference) |
| `walking-lunge` | Back lunge (inference) |
| `burpee-over-the-bar` | Burpee stepping the feet (coaching [N5]), Burpee (inference) |
| `burpee-broad-jump` | Burpee (inference) |
| `box-jump` | Box step-up (coaching [N5]), Box jump on a lower box (coaching [N5]) |
| `box-jump-over` | Box jump (inference), Box step-up (coaching [N5]) |
| `burpee-box-jump-over` | Burpee then box step-over (coaching [N5]) |

- A regression written as a movement done differently (tucked, lower box, hands raised) is that movement with the instruction in a note, as decided for the first skills.
- Lay-to-stand rope pull is now a skill of the tree: it is the movement proposed above as "Lying-to-standing rope climb" for `rope-climb` and `legless-rope-climb`, under its own name.
- Kip swing is now a skill too, and needs one movement of that name, not two.
- For the eight `cardio` skills nothing suggests that a transfer session with a heavy lift helps: burpees, box jumps and lunges are limited by conditioning more than by maximal strength. Decided (owner, 2026-12-15): no Transfer for this skillset, only base and strength.

Pages of this section:

- N1: CrossFit, "HSPU and You" and "The Chest-to-Wall Handstand Push-up": https://crossfit.com/essentials/hspu-and-you-master-the-movement, https://crossfit.com/essentials/the-chest-to-wall-handstand-push-up
- N2: CrossFit Open training plan, toes-to-bar, and "Midline Stabilization: the GHD Sit-up": https://www.crossfit.com/wp-content/uploads/2025/10/30140034/CAP_Open_Training_Plans_05_ToesToBar_20251027_R1.pdf, https://crossfit.com/essentials/midline-stabilization-the-ghd-sit-up
- N3: L-sit progressions: https://gmb.io/l-sit/, https://antranik.org/?p=6184
- N4: Rope climb foot locks: https://theprogrm.com/rope-climb-tutorial
- N5: Scaling notes of CrossFit workouts of the day: https://www.crossfit.com/search/burpee, https://www.crossfit.com/search/chest

## Skills added by #793

From a data request, approved by the owner on 2026-12-20: the step before the wall walk and the step before the pistol squat. No source was searched: the goals, levels, regressions and supporting movements are a judgement, aligned on the skills beside them.

| Skill | Regressions |
| --- | --- |
| `half-wall-walk` | Box pike walk (inference), Inchworm (inference) |
| `assisted-pistol-squat` | Box pistol squat (inference), Air squat (inference) |

## Movements to add

| Proposed name | Unit | What it is |
| --- | --- | --- |
| Negative pull-up | reps | From the chin over the bar, reached with a box or a jump, a slow lowering to straight arms |
| Kip swing | reps | Hanging from the bar, a swing from the arch to the hollow position, without pulling |
| Negative bar dip | reps | From support on the bars, a slow lowering to the bottom of the dip |
| Negative ring dip | reps | The same on the rings |
| Toe-assisted ring muscle-up | reps | A muscle-up on low rings, the toes on the floor or on a box taking part of the weight |
| False-grip ring pull-up | reps | A strict pull-up on the rings, the wrists over the rings |
| Box pike walk | reps | Feet on a box, hips above the shoulders, the hands walk in to a pike and out to a hollow plank |
| Negative handstand push-up | reps | From a handstand against the wall, a slow lowering of the head to the floor or to a mat |
| Handstand scissor balance | seconds | In a handstand near a wall, the legs split, then brought together away from the wall |
| Handstand shoulder tap | reps | In a handstand against the wall or with the feet on a box, one hand touches its shoulder |
| Assisted pistol squat | reps | A pistol squat with one hand on a post or a band |
| Jump without rope | reps | The jump of the skill without a rope: low for singles, high for doubles |
| Lying-to-standing rope climb | reps | Lying under the rope, a pull hand over hand to standing, the body rigid, and back down |

Some skills named as a regression have no movement of their name: the catalogue has no Kipping pull-up (only Pull-up), Bar dip, Ring dip, Hanging knee raise, Rope climb, Pistol squat or Triple under. Whether a transfer Renfo shows the skill, or needs a movement for it, is not decided.

## What the codes rest on

| Code | Regression | What the source shows | Limit | Sources |
| --- | --- | --- | --- | --- |
| weakTraining | Negative pull-up | Among 30 climbers, 5 weeks of lowerings of 5 seconds raised the pull-up 1RM by 5 % and the power of a strict pull; body-weight holds at fixed elbow angles raised the 1RM by 2 % and little else | Athletes who could already do pull-ups, lowerings loaded at 95 % of the 1RM, 6 to 9 per group. No trial found on athletes without a pull-up. Gains from eccentric work are partly specific to it [6] | [1] |
| weakTraining | Knee push-up | Four weeks of progressive push-up variations improved bench press 1RM and a push-up progression test, more than bench press did for the latter (23 men). The knee push-up loads the hands less than a push-up (23 subjects) | The abstract of the first does not name its variations | [16] [17] |
| emg | Box dip | Peak triceps activity was lower in a bench dip than in a bar dip; the authors call the bar dip "an appropriate progression" from it. The ring dip matched the bar dip, with three muscles higher | 13 experienced men, activation only; holds if Box dip is that bench dip | [15] |
| emg | Hanging knee raise | The hanging straight leg raise gave the highest abdominal activity of the exercises compared (14 men) | The knee raise itself was not measured there; see also source 6 of the [review](renfo-review.md) | [14] |
| coaching | Negative pull-up, negative dips, False-grip ring pull-up, Toe-assisted ring muscle-up, Ring dip | A CrossFit plan towards the muscle-up: negatives until strict pull-ups and ring dips exist, then transitions on low rings | Opinion | [21] [25] |
| coaching | Kip swing, Single-leg box pull-up | CrossFit teaches the kipping pull-up as a kip swing plus a pull, with toe-assisted pull-ups where one foot leaves the box. A kipping pull-up uses the abdominals and hip flexors much more than a strict one (11 athletes) [13] | Opinion; nothing read on the butterfly pull-up | [22] |
| coaching | Kip swing for `toes-to-bar`, Hollow hold | A CrossFit progression: hollow hold, then hanging hollow to arch, then a knee lift | Opinion | [27] |
| coaching | Pike push-up, Box pike push-up, Negative handstand push-up | The order of a CrossFit progression: pike, pike on a box, negative, strict, kipping | Opinion. CrossFit asks for strict before kipping; the tree has the reverse | [26] [23] |
| coaching | Box pike walk, Wall walk, Handstand hold, Handstand scissor balance, Handstand shoulder tap | CrossFit practice plans: box pike walks for beginners, wall walks, shoulder taps and the scissor balance after | Opinion. Balance on the hands is held mostly by the wrists [19]; a hold against a wall does not train that (inference) | [23] [24] |
| coaching | Jump without rope, Single under and Double under with a higher jump | Drills of a CrossFit Journal article: bound without a rope, alternate 10 singles and 10 doubles, exaggerate the jump before a triple | Opinion | [28] |
| coaching | Box pistol squat, Assisted pistol squat, Lying-to-standing rope climb, Single-leg box muscle-up | Scaled versions given in CrossFit workouts and coaching guides | Seen in search summaries only | [30] [31] |
| inference | all others | The skill that comes before in the tree, or the same gesture made easier | Not measured | none |

## Prescription of the skill practice

Signed off by the owner on 2026-12-14 and built in `RenfoPlanner.PracticeOf` (#361). The practice comes first, right after the warm-up, before the loaded movements.

| What is practised | Sets | Reps or time | Rest | Stop when |
| --- | --- | --- | --- | --- |
| The skill, counted in reps | 5 | half of the most reps the athlete can do in a row, rounded down, at least 1 | 2 minutes | a rep slows down or loses its form |
| The skill, counted in seconds or metres | 5 | half of the best hold or distance | 2 minutes | the position is lost |
| Single-under, Double-under, Triple-under | 5 | half of the best unbroken set | 1 minute | two misses in a row |
| A negative | 5 | 1 rep, then up to 3, each lowered in 5 seconds | 2 minutes | a lowering lasts less than 3 seconds |
| A hold | 5 | half of the best hold, between 5 and 20 seconds | 1 to 2 minutes | the position is lost |
| An assisted or easier version, or the skill before | 4 | 3 to 6 reps, at least 3 left in reserve | 2 minutes | a rep slows down |
| A drill (Kip swing, Jump without rope, Handstand shoulder tap, Box pike walk) | 5 | 5 to 10 reps | 1 minute | the rhythm is lost |

To progress: add reps or seconds up to the top of the range, then lower the box, lengthen the lowering, or move to the skill at the first rep done.

### What it rests on

| Choice | Code | What the source shows | Limit | Sources |
| --- | --- | --- | --- | --- |
| Far from failure costs no strength | training | Meta-regressions: strength gains were similar across a wide range of reps in reserve; only hypertrophy grew nearer to failure | Exploratory; reps in reserve were estimated from the descriptions of the studies | [3] |
| Stopping a set of pull-ups early | weakTraining | 29 trained men, 8 weeks: stopping at a 25 % loss of speed improved every measure but the most reps; stopping at 50 % improved none | Men doing 16 pull-ups in a row; "half of the most reps" is our reading of a 25 % loss, not a figure of the abstract | [2] |
| Several short sets instead of long ones | training | Meta-analysis of 29 studies: sets cut by short rests gave the same strength as usual sets; the authors add that they may tire less | Loaded movements | [4] |
| Practice before the loaded work, without fatigue | weakTraining | Muscle fatigue impaired the learning of a motor skill, still on later days; in a review of 43 experiments, 65 % showed a harmful effect during acquisition, local muscle fatigue most often | Laboratory tasks, none a gymnastics skill | [9] [10] |
| 2 minutes of rest | training | Systematic review of 23 studies: over 2 minutes to maximise strength in trained people, 60 to 120 seconds enough for untrained ones | Loaded movements | [5] |
| Negatives: 5 seconds, few reps | weakTraining | The climbers' protocol: 6 sets of 3 lowerings of 5 seconds, 10 seconds between them, 3 minutes between sets, twice a week. A meta-analysis of 9 studies could not tell whether a longer lowering builds more strength | See above. A CrossFit plan asks instead for 5 to 7 single negatives at maximal effort, up to 30 seconds, with 2 to 4 minutes of rest [21]: nearer to failure than proposed here | [1] [7] |
| Holds: short, at the hard position | weakTraining | Isometric training improved force whatever the intensity, and carried over to movement best at long muscle lengths (26 studies). Body-weight holds of 7 seconds did little for climbers [1] | No study of a hold as a step towards a gymnastics skill. Durations come from coaching: 30 seconds on and off, or 2 minutes in total [25] | [8] |
| Handstand: short holds, often | coaching | 25 students improved their balance time in 3 weeks and 5 sessions once taught to balance with the wrists, the least skilled only | Read as an abstract: the dose of a session is unknown | [18] [24] |
| Rope skills: short sets, 1 minute of rest | coaching | Among 10 trained athletes, the turning of the rope changed as fatigue came | No study of learning the double-under was found | [20] [28] |
| Sets of 3 to 6 for an assisted version | inference | The strength prescription of the [review](renfo-review.md), kept 3 reps from failure | Not tested | none |

Nothing was found on how many sessions a week a skill needs. Spacing practice helped a continuous task and not a discrete one in one experiment [11]; this is not enough to set a frequency.

## What the search covered, and its limits

- Searched on PubMed and the web: eccentric-only training and the pull-up, pull-up acquisition, velocity loss and reps in reserve, cluster sets, rest between sets, the length of the eccentric phase, isometric training, fatigue and motor learning, distribution of practice, handstand balance, toes-to-bar and hanging leg raise, dips, push-up variations, rope skipping, pistol squat, muscle-up, rope climb, handstand push-up.
- Nothing peer-reviewed was found on a regression of the muscle-up, the handstand push-up, the wall walk, the pistol squat, the rope climb, the butterfly pull-up or the double-under. Their regressions are coaching practice, almost all from CrossFit.
- One study trained college-age women towards a first pull-up, but its abstract does not say with what exercises [12].
- The prescription mixes strength research on loaded movements with motor-learning research on laboratory tasks. No study tests it on a gymnastics skill.
- The search was not systematic, and the sources were read mostly as abstracts.

## Sources

Read by a research agent on 2026-12-14. Source 1 and sources 21 to 28 as full pages; sources 2 to 17, 19 and 20 as PubMed abstracts; source 18 as an abstract through a search summary; sources 29 to 31 only through search summaries. The owner has not checked them.

1. Vigouroux and Devise (2024), eccentric, isometric and plyometric pull-up training among climbers: https://pmc.ncbi.nlm.nih.gov/articles/PMC10813506/
2. Sánchez-Moreno et al. (2020), velocity loss during body-mass pull-up training: https://pubmed.ncbi.nlm.nih.gov/32213783/
3. Robinson et al. (2024), proximity to failure, strength and hypertrophy, meta-regressions: https://pubmed.ncbi.nlm.nih.gov/38970765/
4. Davies et al. (2021), cluster sets against traditional sets, meta-analysis: https://pubmed.ncbi.nlm.nih.gov/33475986/
5. Grgic et al. (2018), rest interval and strength, systematic review: https://pubmed.ncbi.nlm.nih.gov/28933024/
6. Roig et al. (2009), eccentric against concentric training, meta-analysis: https://pubmed.ncbi.nlm.nih.gov/18981046/
7. Amdi and King (2025), duration of the eccentric phase, meta-analysis: https://pubmed.ncbi.nlm.nih.gov/40692176/
8. Oranchuk et al. (2019), isometric training, systematic review: https://pubmed.ncbi.nlm.nih.gov/30580468/
9. Branscheidt et al. (2019), fatigue and motor-skill learning: https://pubmed.ncbi.nlm.nih.gov/30832766/
10. Hassar et al. (2026), fatigue in motor learning, systematic review: https://pubmed.ncbi.nlm.nih.gov/42480681/
11. Lee and Genovese (1989), distribution of practice for discrete and continuous tasks: https://pubmed.ncbi.nlm.nih.gov/2489826/
12. Flanagan et al. (2003), training college-age women to perform the pull-up: https://pubmed.ncbi.nlm.nih.gov/12659476/
13. Dinunzio et al. (2019), kinematics and muscle activity of the kipping pull-up: https://pubmed.ncbi.nlm.nih.gov/29768093/
14. McGill et al. (2015), body saw, hanging leg raise and walkout: https://pubmed.ncbi.nlm.nih.gov/25111163/
15. McKenzie et al. (2022), bench, bar and ring dips: https://pubmed.ncbi.nlm.nih.gov/36293792/
16. Kotarsky et al. (2018), progressive calisthenic push-up training: https://pubmed.ncbi.nlm.nih.gov/29466268/
17. Ebben et al. (2011), kinetic analysis of push-up variations: https://pubmed.ncbi.nlm.nih.gov/21873902/
18. Rohleder and Vogt (2019), wrist strategy coaching of the handstand in novices: https://www.fsp.uni-lj.si/mma/-/20190602135714/
19. MacDonald et al. (2025), biomechanics of the handstand, systematic review: https://pubmed.ncbi.nlm.nih.gov/41473027/
20. Bruce et al. (2017), fatigue and technique in the double under: https://pubmed.ncbi.nlm.nih.gov/27556961/
21. CrossFit, Dubreucq (2024), how to muscle-up: https://www.crossfit.com/pro-coach/developing-a-muscle-up
22. CrossFit, Gagnon (2025), kipping pull-ups: https://crossfit.com/essentials/crossfit-kipping-pullups-talk
23. CrossFit, Gagnon (2025), first handstand push-up: https://www.crossfit.com/essentials/crossfit-handstand-push-up-rx-plan
24. CrossFit, Gagnon (2025), handstand walk: https://www.crossfit.com/essentials/crossfit-handstand-walking-rx-plan
25. CrossFit, Gagnon (2025), first ring muscle-up: https://www.crossfit.com/essentials/crossfit-ring-muscle-up-rx-plan
26. CrossFit (2023), strict before kipping: https://www.crossfit.com/pro-coach/strict-before-kipping
27. CrossFit, Coleman (2025), how to teach, coach and scale toes-to-bars: https://www.crossfit.com/pro-coach/ask-a-coach-how-to-teach-coach-toes-to-bar
28. CrossFit Journal, Achauer (2015), double-unders: https://www.crossfit.com/essentials/double-double-toil-and-trouble
29. CrossFit, Open training plan for the pull-up (2025), 10 sets of 2 negatives on a 3-count: https://www.crossfit.com/wp-content/uploads/2025/10/30140653/CAP_Open_Training_Plans_02_PullUp_20251027_R1-1.pdf
30. CrossFit, workout demo with rope climbs from lying to standing (2023): https://crossfit.com/essentials/workout-demo-for-230202
31. CrossFit, workout of 2018-01-04 with assisted single-leg squats: https://crossfit.com/workout/2018/01/04
