# Bodyweight movements as a fallback support of a skill

Research on the movements a Renfo proposes for a skill when none of its usual ones can be done where the athlete trains ([ADR 0034](../explanation/adr/0034-training-places.md), #314). The owner approved the list and its evidence codes on 2026-12-14. They are not yet in `seed/skills.json`.

No study was found that tests whether any of these movements, on its own, improves the skill it is listed under; the search was not systematic.

## Fallback movements

The list covers the first 34 skills of the tree. Those added by [ADR 0038](../explanation/adr/0038-skill-tree-covers-rx.md) have no fallback listed.

In order, the most useful first. Format: movement (level, evidence code of `supportedBy`).

| Skills | Fallbacks |
| --- | --- |
| `ring-row`, `box-pull-up`, `single-leg-box-pull-up`, `strict-pull-up`, `box-chest-to-bar-pull-up`, `single-leg-box-chest-to-bar-pull-up`, `rope-climb`, `legless-rope-climb` | Arch hold (support, inference), Hollow hold (support, inference) |
| `kipping-pull-up`, `chest-to-bar-pull-up`, `butterfly-pull-up` | Hollow hold (support, coaching), Arch hold (support, coaching) |
| `box-muscle-up`, `single-leg-box-muscle-up`, `bar-muscle-up`, `ring-muscle-up`, `strict-ring-muscle-up` | Push-up (secondary, inference), Hollow hold (support, coaching) |
| `push-up` | Knee push-up (principal, weakTraining), Scap push-up (support, emg), Plank (support, inference) |
| `bar-dip`, `ring-dip` | Push-up (secondary, inference), Plank (support, inference) |
| `half-wall-walk`, `wall-walk` | Inchworm (secondary, inference), Hollow hold (support, coaching), Plank (support, inference) |
| `wall-handstand-hold` | Wall walk (principal, inference), Hollow hold (support, coaching) |
| `kipping-handstand-push-up`, `strict-handstand-push-up`, `deficit-handstand-push-up` | Pike push-up (principal, coaching), Handstand hold (secondary, inference), Push-up (support, inference), Hollow hold (support, inference) |
| `freestanding-handstand`, `handstand-walk` | Handstand hold (principal, coaching), Hollow hold (support, coaching) |
| `box-knee-raise`, `hanging-knee-raise`, `toes-to-bar` | Hollow hold (principal, coaching), Dead bug (secondary, emg), L-sit (secondary, coaching) |
| `air-squat` | Back lunge (secondary, inference), Cossack squat (secondary, inference), Wall sit (support, inference) |
| `assisted-pistol-squat`, `pistol-squat` | Back lunge (secondary, inference), Cossack squat (secondary, inference), Wall sit (support, inference) |
| `single-under`, `double-under`, `triple-under` | none: `Standing calf raise` can already be done at home |

## What the codes rest on

| Code | Movement | What the source shows | Limit | Sources |
|---|---|---|---|---|
| weakTraining | Knee push-up | Four weeks of progressive push-up variations improved bench press 1RM and a push-up progression test, in 23 moderately trained men | The abstract does not name the variations; that they included a kneeling level comes from a search excerpt of the author's thesis | [1] |
| emg | Scap push-up | The standard push-up plus gave the highest serratus anterior activation of the variants compared, in 30 subjects | Activation only; the variant on the knees was not the one that scored highest | [2] |
| emg | Dead bug | It mainly recruits the abdominals, in 12 subjects | The authors judge the intensity probably too low to strengthen healthy people | [3] |
| coaching | Hollow hold, Arch hold | A coaching progression places them before kipping toes-to-bar | Opinion; extended here to other kipping skills | [4] |
| coaching | L-sit | Builds trunk and hip flexor compression | Opinion; seen in a search summary that did not attribute it clearly, and the page refused to be read | [5] |
| coaching | Pike push-up | Presented as building towards overhead pressing | Opinion, read as a search excerpt | [6] |
| coaching | Handstand hold | A step before the freestanding handstand | No source kept: usual coaching progression | none |
| inference | all others | Anatomy and movement pattern | Not measured | none |

`Glute bridge` was proposed for the air squat and replaced by `Back lunge`: it does not go through the range of motion of a squat, and no study of a transfer was found. This is reasoning, not a measurement.

## Known gap

Without a bar or rings nothing pulls. The fallbacks of the pulling skills only train the body line.

## Sources

Read by research agents on 2026-12-14. Sources 1 to 3 as PubMed abstracts, source 4 as a full page, sources 5 and 6 only through search summaries. The owner has not checked them.

1. Kotarsky et al. (2018), progressive calisthenic push-up training: https://pubmed.ncbi.nlm.nih.gov/29466268/
2. Ludewig et al. (2004), serratus anterior and upper trapezius during push-up exercises: https://pubmed.ncbi.nlm.nih.gov/14977678/
3. Souza et al. (2001), EMG of trunk muscles in the dying bug and quadruped exercises: https://pubmed.ncbi.nlm.nih.gov/11689975/
4. CrossFit, how to teach, coach and scale toes-to-bars (2025): https://www.crossfit.com/pro-coach/ask-a-coach-how-to-teach-coach-toes-to-bar
5. GMB, L-sit: https://gmb.io/l-sit/
6. NASM, pike push-up: https://www.nasm.org/resource-center/exercise-library/pike-push-up
