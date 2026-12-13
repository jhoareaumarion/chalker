# Kettlebell movements as support of a skill

Research on whether kettlebell movements belong in the `supportedBy` lists of `seed/skills.json` ([ADR 0026](../explanation/adr/0026-movements-that-support-a-skill.md)). The owner said on 2026-12-13 that leaving them out was not meant. **Nothing below is decided or applied.**

No study was found that tests the transfer of any kettlebell movement to a listed gym skill; the search was not systematic. A kettlebell version of a few movements is about as defensible as the dumbbell one, as an equivalent implement.

## Proposed

| Skill | Movement | Level | Evidence code | Sources | In `movements.json` |
|---|---|---|---|---|---|
| Air squat | KB Goblet squat | secondary | inference | [1] | no |
| Kipping, strict and deficit handstand push-up | KB Strict press | secondary | inference | [2] [3] | no |
| Ring row | KB Row | principal | inference | [4] | no |
| Wall handstand hold | KB Bottom-up press | support | emg | [2] [4] | no |
| Pistol squat | Front rack lunge, in place of DB Front rack lunge | secondary | inference | [5] | yes |

- **Goblet squat:** studied inside a 6-week kettlebell programme; strength and jump improved, back squat less than with barbell work.
- **Strict press:** medial deltoid activity did not differ between dumbbell and kettlebell; lower trapezius was higher with the dumbbell. Neither study tests a handstand push-up.
- **Row:** extrapolated from the dumbbell row.
- **Bottom-up press:** more upper and lower trapezius, biceps and infraspinatus than a usual kettlebell press; no transfer to the handstand tested.
- **Front rack lunge:** only removes the choice of implement; the source compares dumbbell carrying sides.

A very weak case, not proposed: Russian or American swing for the kipping and butterfly pull-up and the triple-under. It does not train the swing on the bar, and results on jumping are mixed [6] [7] [8].

## Not justified

Push-up, bar and ring dip, muscle-ups, other pull-ups (a kettlebell row would only repeat the dumbbell row), rope climbs, knee raises, toes-to-bar, freestanding handstand, handstand walk, single and double-under.

## To apply it

Four movements would have to be added to `movements.json` with their muscle levels, the new ones given a reference lift for their load ([Loads of a proposed Renfo](renfo-loads.md)), and the planner would have to choose a kettlebell weight (4 to 32 kg), which it does not do today. Listing dumbbell and kettlebell twins would use up the four places of a skill; an implement-free movement avoids this.

## Sources

Read by a research agent on 2026-12-13, mostly as abstracts. The owner has not checked them. The studies are small, mostly on young men, and measure muscle activity at one time.

1. Otto et al. (2012), weightlifting against kettlebell training: https://pubmed.ncbi.nlm.nih.gov/22344061/
2. Shoulder press with barbell, dumbbell and kettlebells, EMG (2024): https://pubmed.ncbi.nlm.nih.gov/38432822/
3. Preliminary EMG of dumbbell and kettlebell presses, 20 men: https://pmc.ncbi.nlm.nih.gov/articles/PMC9781216/
4. EMG of kettlebell and dumbbell exercises (2026): https://pubmed.ncbi.nlm.nih.gov/41944385/
5. EMG of loaded lunges with dumbbells: https://pubmed.ncbi.nlm.nih.gov/25968228/
6. McGill and Marshall (2012), kettlebell swing, 7 men: https://pubmed.ncbi.nlm.nih.gov/21997449/
7. Lake and Lauder (2012), swing training and strength: https://pubmed.ncbi.nlm.nih.gov/22580981/
8. Eight-week controlled trial of swing training and jumping: https://pubmed.ncbi.nlm.nih.gov/22843044/
