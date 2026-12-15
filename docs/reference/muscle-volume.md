# Weekly volume per muscle

Research behind the "Bilan musculaire" view (#383, #384): what published work says about the weekly sets per muscle, and what it does not say. The decisions taken from it are in the ADR of #385.

The search was not systematic. Most papers below could be read as abstracts only; each source says which. Figures are told apart as **measured** (a result of the study) and **convention** (a category or recommendation chosen by the authors).

## What the sources show

| Question | What was found | Kind | Sources |
| --- | --- | --- | --- |
| More weekly sets, more growth? | Yes, with diminishing returns. In one meta-regression each extra weekly set went with +0.023 in effect size, about 0.37 % more gain. Grouped as under 5, 5 to 9 and 10 or more sets, the difference was only a trend (P = 0.074) | Measured | [1] abstract, [3] abstract |
| How many sets? | 12 to 20 per muscle group per week "may be an optimum standard recommendation"; "a defensible starting range" | Convention (authors' recommendation) | [2] full text, [4] full text |
| Is more than 12 better? | In trained men, moderate (12 to 20) against high (over 20) volume: no clear difference for quadriceps (SMD -0.2, 95 % CI -0.49 to 0.10) and biceps (-0.1, -0.46 to 0.26). Triceps favoured high volume (-0.5), with a confidence interval as extracted that crosses zero | Measured | [2] full text |
| Counting indirect sets | Counting a set of a related movement as half a direct set fitted best | Convention chosen by fit | [3] abstract |
| Per-muscle tolerance | Quadriceps and elbow flexors tolerate the top of the range or more; triceps and hamstrings may saturate earlier; a pull gives about 0.5 to 1 set to the biceps | Authors' practical estimate | [4] full text |
| Minimum to gain strength | One set of 6 to 12 reps at 70 to 85 % of 1RM, 2 or 3 times a week, to failure, still raised the squat and bench 1RM (pooled +12.1 kg overall, 95 % CI 8.2 to 16.0), "suboptimal, yet significant" | Measured | [5] abstract |
| Minimum to keep what was gained | Young adults kept strength and muscle for up to 32 weeks with 1 session a week and 1 set per exercise, if the relative load stays | Reviewed studies, set per exercise, not per muscle | [6] abstract |
| Stopping altogether | Training cessation lowers strength and power on average (maximal force SMD -0.46, 95 % CI -0.54 to -0.37), more the longer it lasts. The weeks at which a decline starts were not seen | Measured | [7] abstract |
| Volume and fatigue into a priority | No publication was found that merges the two per muscle. A narrative review gives a decision tree: start at 12 to 20 sets, cut by about 20 % if recovery is impaired, add 1 or 2 if it is fine and progress stalls, reassess after 2 to 4 weeks. Its rules are "expert-derived practical decision rules rather than thresholds directly validated by intervention studies" [4] | Convention | [4] full text, except the last third |
| Adjusting sets to recovery | In 24 trained men over 10 weeks, adjusting the sets each session to perceived recovery did no better than a fixed programme for strength or muscle size | Measured (small, not randomised) | [8] full text |
| A window to look back on | Not found. The durations in these papers are the lengths of the studies (6 to 12 weeks or more), not a window to look back on | | |

## What is not shown

- **"Detrained" after 3 weeks.** No source reads shows that a muscle left for 3 weeks is detrained. Cessation lowers strength on average [7], while a small dose keeps it for months [6]. The view says "little trained", never "detrained".
- **Maintenance per muscle per week.** [6] gives a dose per exercise, not per muscle, and the dose of [9] was not seen.
- **Any threshold of 5 or 10 sets.** [1] found only a trend between the groups under 5, 5 to 9 and 10 or more.

## Counting Chalker's scores against published sets

A muscle's score is the sum, over sets, of the muscle factor (principal 1, secondary 0.5, support 0) times the effort factor (1 up to 4 reps in reserve, 0.5 from 5 to 10, 0.25 beyond) ([ADR 0020](../explanation/adr/0020-muscle-load-by-hard-sets-and-one-rep-max.md)). So:

- **Close to a hard set.** A principal set near failure counts 1, as a hard set in [2]. The half weight of a secondary muscle follows [3].
- **Lower for easy sets.** A set far from failure counts 0.5 or 0.25. The studies counted sets close to failure only, so a score is not a number of sets.
- **Support counts nothing**, as an indirect set of the studies might.
- **The WOD parts are rough.** Their sets come from a budget of one per 2 minutes, a convention of ADR 0020 that no study backs.
- **The levels of the catalogue are a ranking**, not measured shares of the work ([muscle map](../ui-design/design-system/components/muscle-map.md)).
- **The studies measure growth** in trained young men over 6 weeks or more, with controlled programmes. A rolling average over 21 days of free training is another thing, and the hypertrophy ranges [2] [4] were not made for it.

A weekly score of 10 is therefore about 10 hard sets on a principal muscle, or 20 on a secondary one. It sits below the 12 to 20 of [2] [4]; it is a convention of the ADR, not a figure from the research.

## Sources

1. Schoenfeld BJ, Ogborn D, Krieger JW. Dose-response relationship between weekly resistance training volume and increases in muscle mass: a systematic review and meta-analysis. J Sports Sci. 2017;35(11):1073-1082. doi:10.1080/02640414.2016.1210197. **Abstract only**: the publisher refused the full text.
2. Baz-Valle E, Balsalobre-Fernandez C, Alix-Fages C, Santos-Concejero J. A systematic review of the effects of different resistance training volumes on muscle hypertrophy. J Hum Kinet. 2022;81:199-210. doi:10.2478/hukin-2022-0017. **Full text.** Seven studies, trained men aged 18 to 35, at least 6 weeks; volume classes (under 12, 12 to 20, over 20) set by the authors; a set counted when taken close to failure.
3. Pelland JC et al. Sports Med. 2026. doi:10.1007/s40279-025-02344-w. Multi-level meta-regression of 67 studies and 2,058 participants; fractional weighting of indirect sets best supported; volume raises hypertrophy and strength with diminishing returns. **Abstract only**, without numeric thresholds; the full author list was not retrieved.
4. Tsartsapakis I, Trigonis I, Lyrtzis C, Zaras N, Gerou M, Lola A. Resistance training for hypertrophy in trained populations: a narrative review and fatigue-management framework (2020-2026). J Funct Morphol Kinesiol. 2026;11(4):454. doi:10.3390/jfmk11040454. <https://pmc.ncbi.nlm.nih.gov/articles/PMC13797723/>. **Full text** except its last third and the figure.
5. Androulakis-Korakakis P, Fisher JP, Steele J. The minimum effective training dose required to increase 1RM strength in resistance-trained men: a systematic review and meta-analysis. Sports Med. 2020;50(4):751-765. doi:10.1007/s40279-019-01236-0. **Abstract only.** About gaining strength, not keeping it.
6. Spiering BA, Mujika I, Sharp MA, Foulis SA. Maintaining physical performance: the minimal dose of exercise needed to preserve endurance and strength over time. J Strength Cond Res. 2021;35(5):1449-1458. doi:10.1519/JSC.0000000000003964. **Abstract only.** Narrative review; "exercise intensity seems to be the key variable".
7. Bosquet L, Berryman N, Dupuy O, Mekary S, Arvisais D, Bherer L, Mujika I. Effect of training cessation on muscular performance: a meta-analysis. Scand J Med Sci Sports. 2013;23(3):e140-e149. doi:10.1111/sms.12047. **Abstract only**: 103 studies.
8. Bartolomei S, Francesco L, Latini D, Hoffman JR. J Strength Cond Res. 2024;38(9):1535-1542. doi:10.1519/JSC.0000000000004836. <https://pmc.ncbi.nlm.nih.gov/articles/PMC11343444/>. **Full text.** Two non-randomised groups, 24 men, 10 weeks.
9. Bickel CS, Cross JM, Bamman MM. Exercise dosing to retain resistance training adaptations in young and older adults. Med Sci Sports Exerc. 2011;43(7):1177-1187. doi:10.1249/mss.0b013e318207c15d. **Abstract only**: after 16 weeks of training, older adults needed a higher weekly dose than young adults to keep fibre hypertrophy; the two doses were not seen.

The pages were fetched through a tool that summarises them: a figure in quotation marks was seen as such, the others are paraphrases to check against the paper before they are relied on.
