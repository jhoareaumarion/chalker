# Suggesting one next goal on the home page

Research for B7 (#606, epic #607): whether the home page should suggest one next goal computed from the athlete's data, such as « Ton dernier PR de Back squat date de 5 mois : prévoir une séance PR ? », and by which rule it would choose between a skill to do, a lift whose PR is old and the muscle priority. Nothing here is decided: the owner decides after reading, and an ADR of #608 records what is kept.

In short: research gives a rate of strength gain and a size of day-to-day noise, from which a minimum age for a lift's PR before suggesting a retest can be inferred, about 3 months for a trained athlete. No study measured whether a prompt to test makes athletes test too early or too often, nor whether a single automatic suggestion in an app improves adherence; goal setting works in general, app prompts have small effects that fade. Nothing measures how long a gymnastics skill takes once its prerequisites are met. Two of the three sources of the suggestion are already on the home page. The page ends with a recommendation for a reduced form.

## What Chalker already shows

- **Skills.** Each skillset tile of the home page already lists "À travailler": the started skills first, with their best set, then the available ones (features.md, Home). A started skill stores its best unbroken set and its date (`skill_achievements.level`, `achieved_on`).
- **Muscles.** The "Bilan musculaire" tile already shows the muscles of high, medium and low priority (ADR 0039).
- **Lifts.** The PR board shows each PR with its date. Since ADR 0045, any Force set heavier than the PR becomes a record by itself, so a PR that grows old means no heavier Force set was logged for that lift and rep count, not merely that no test was typed.
- **Nothing** on the home page tells how old a PR is, or that a started skill has not been retried for a while.

## How fast strength progresses, by level of training

| Question | What the sources show | Kind | Source |
| --- | --- | --- | --- |
| Untrained adults | 14,690 adults (aged 48 ± 11) training once a week on machines gained about 30 to 50 % in the first year, then reached a practical plateau after 1 to 2 years (about 50 to 60 % above baseline at 6 years) | Measured, retrospective records of one company, minimal dose | [9] abstract |
| Novices, repeated tests | Beginners gain 4 to 11 % across repeated 1RM tests from learning alone; athletes with more than two years of training do not | Measured, 30 men | [3] abstract (already in [pr-attempts.md](pr-attempts.md)) |
| Novices, testing as training | 38 untrained people who only did 1RM attempts at each visit for 8 weeks gained as much 1RM strength as a group doing 4 sets to failure | Measured | [5] abstract |
| Competitive powerlifters | Over 2003–2018, 1,897 lifters gained on average 0.15 kg of total a day for men, 0.12 for women; the strongest quarter of men about half as fast as the weakest (0.102 against 0.211 kg a day). Time between first and last meet was about 1.7 years on average | Measured, competitors, meet results | [7] full text |
| Per lift | In the same lifters, the largest gains were 20.2 to 25.4 kg a year on the squat, 18.1 to 21.1 on the deadlift, 10.5 to 12.8 on the bench press | Measured, extrapolated per year from daily rates | [8] abstract |
| Training status and dose | 140 studies: trained people respond differently from untrained ones (best at 80 % rather than 60 % of the 1RM, 2 rather than 3 days a week) | Measured, meta-analysis | [10] abstract |

No study was found of strength gains in recreational CrossFit athletes on a given lift. They train each lift less specifically than powerlifters, so the powerlifters' rates are probably an upper bound for a lift trained regularly. This is inference.

## Noise between two tests

| Measure | Value | Source |
| --- | --- | --- |
| Day-to-day variation of a 1RM, resistance-trained people | Median coefficient of variation about 3.3 % | [1] full text (in [pr-attempts.md](pr-attempts.md)) |
| Smallest real change, back squat and power clean | About 5 % | [2] abstract |
| Minimal detectable change, 14 trained men tested 5 times in 7 weeks | 10.0 kg on the squat, 5.6 kg on the bench press | [4] full text |
| Benchmark WODs (for comparison) | Fight Gone Bad: ICC about 0.9, standard error about 6 % | Epic #598, from the M22 research; not re-read here |

### Time before a retest is likely to show a real gain

Dividing the noise by the rates above (inference, not a published figure):

- **A trained athlete, squat or deadlift.** 10 kg of minimal detectable change at about 20 kg a year is about 6 months; 5 % of a 100 kg squat (5 kg) is about 3 months.
- **Bench or press.** 5.6 kg at about 11 kg a year is about 6 months; 5 % of a 70 kg bench (3.5 kg) is about 4 months.
- **A novice.** At 30 to 50 % in the first year, 5 % takes 1 to 2 months, and repeated tests alone add 4 to 11 % [3].

So for an athlete past their first months, **a PR younger than about 3 months has a good chance of being beaten only within the noise, or not at all**, unless the athlete trained that lift on purpose. These bounds come from powerlifters, who progress at least as fast on their three lifts as a CrossFit athlete does.

### How often to test, according to coaches

No study compares testing intervals for recreational athletes. Coaching articles give conventions: a 1RM every 3 to 5 weeks for a beginner, every 9 to 12 weeks for an intermediate (four to five times a year), two to three times a year for an experienced lifter, without a source [11]. The research only shows what testing costs and gives:

- **Testing often does not harm strength.** Weekly 1RM tests in 14 trained men neither raised nor lowered the squat and bench 1RM over 7 weeks (time effect p = 0.53, all standardised differences 0.23 or less) [4]. In untrained people, practising the test was itself as good as training for the 1RM [5]. In 10 powerlifters, a near-maximal single every session for 10 weeks gave totals from −5 % to +4.8 %, with some lifters losing, against +2 to +6.5 % with periodised training [6].
- **Testing often gives no PR.** In [4] the trained men gained nothing across weekly tests: a test without training in between measures noise.

## Does a prompt to test make athletes test too early or too often?

No study was found of a prompt, in an app or from a coach, to attempt a maximum, nor of its effect on how often athletes test, on failed attempts or on injury. What can be said from the sections above:

- **Too often is cheap in strength** [4][5][6], but **too early gives failures or noise-level PRs.** A suggestion at a fixed age of the PR, without checking that the lift was trained since, would often send the athlete to a failure: a heavier set was not logged since, which is what "old PR" means in Chalker after ADR 0045.
- **A noise-level PR is recorded as a PR.** Chalker records any heavier Force set (ADR 0045), and the PR session targets 2.5 % above the PR, inside the 3.3 % of day-to-day variation (pr-attempts.md). A good-day PR then sets the bar higher for the next attempt. This is regression to the mean, inferred, not measured on athletes.
- **Failure and motivation.** Self-determination theory links lasting exercise to a sense of competence [16]. A suggestion that leads to repeated misses goes against it. This is an inference from theory, not a measure.
- **Injury.** No study of injuries caused by 1RM testing in recreational barbell athletes was found by this search, which did not look systematically. The reliability studies of the 1RM report it as feasible with a protocol ([1], pr-attempts.md).

## Does one automatic suggestion help adherence?

| Question | What the sources show | Kind | Source |
| --- | --- | --- | --- |
| Goal setting and physical activity | Across 52 interventions (n = 5,912), multi-component goal setting increased physical activity, d = 0.55 (95 % CI 0.43 to 0.67) | Measured, meta-analysis; goals set by or with the person, with other techniques | [12] abstract |
| Goal setting alone | Across 384 effect sizes (n = 16,523), the unique effect of setting a goal was d = 0.34; larger when the goal was difficult, public or a group goal | Measured, meta-analysis, all behaviours | [13] abstract |
| SMART goals | A narrative critique: not based on theory, not consistent with evidence, with "a risk of potentially harmful effects" | Opinion of a review | [14] abstract |
| Autonomous motivation | Across 66 studies, more autonomous motivation goes with more exercise; intrinsic motivation and competence predict long-term adherence | Mostly correlational | [15] abstract |
| SDT-based interventions | 65 trials: small effect on health behaviour, d = 0.23 (0.15 after correction for bias), mediated by autonomous motivation and perceived competence | Measured, meta-analysis | [16] abstract |
| Suggestions pushed by an app | 44 adults, 6 weeks, up to five walking suggestions a day: +35 steps in the next 30 minutes on average (p = 0.06), +167 at the start, an effect that "diminished over time" | Measured, micro-randomised trial, walking | [17] abstract |
| Apps for physical activity | 6 trials, no significant increase in steps (+477 a day, 95 % CI −230 to 1,183); apps worked better over less than 3 months | Measured, meta-analysis | [18] abstract |
| Design for autonomy | Choice and personalisation support autonomy; rewards contingent on engagement or performance undermine intrinsic motivation, positive feedback does not; challenge should be neither too easy nor too hard | Theory and reviewed evidence | [19] most of the full text |
| Wording | Instructions worded to leave a choice ("you may") gave more perceived choice, self-efficacy and better learning of a throwing task than controlling wording ("you must") | Measured, one laboratory task | [20] abstract |
| Letting learners choose | Two experiments (n = 228) found no benefit of letting learners choose their practice conditions, and no gain in perceived autonomy | Measured, laboratory | [21] abstract |

What this says for B7:

- **Goal setting works, but the goals studied are set by or with the person**, often with planning, feedback and support. A goal chosen by an app and shown as one line is not what [12] and [13] measured.
- **Pushed suggestions have small effects that fade** [17][18]. B7 is not pushed (it is a line on a page the athlete opens), which makes it less intrusive and, probably, less effective. No study of an in-page suggestion in a training log was found.
- **The wording matters more than the rule** for autonomy: a question the athlete can ignore, never an order, no reward for following it [19][20]. Evidence that choice itself improves learning is mixed [21].
- **A suggestion repeated every day until acted on** is what [17] saw fade. Derived and never stored, B7 cannot remember that the athlete ignored it; a « Pas maintenant » would need a stored date. That is a choice for the owner.

## Time to acquire a gymnastics skill

| Skill | What was found | Kind | Source |
| --- | --- | --- | --- |
| Pull-up, women who could not do one | After three months of training three times a week, 4 of 17 women did one pull-up; those who succeeded had a higher strength to mass ratio and less body fat | Measured, one study; the counts come from press coverage, the abstract gives none | [22] abstract, [23] |
| Handstand | 25 novice students improved their balance time in 3 weeks and 5 sessions once taught a wrist strategy; the least skilled only | Measured, one study | [24] in [skill-regressions.md](skill-regressions.md) |
| Ring muscle-up, handstand push-up | CrossFit plans give a three-week block, three times a week, with no expected time to the skill and no numeric prerequisite | Coaching | [25][26] |
| Order of the tree | No study tests any order of progression of the skill tree; every prerequisite rests on coaching material or judgement | Convention | ADR 0038 |
| Practice frequency | Nothing was found on how many sessions a week a skill needs | — | [skill-regressions.md](skill-regressions.md) |

Nothing measures how long a skill takes once its prerequisites are achieved. The one figure, 4 of 17 women in three months for a first pull-up, shows how widely it varies. "Prerequisites achieved" is itself a convention of the tree (ADR 0038), not a measured readiness.

**Proposing "the nearest skill" therefore has no basis for choosing which skill or when.** The skillset tiles already list the started and available skills. What Chalker does know is the athlete's own progress on a started skill: its best set against its goal, and the date of that best. A started skill whose best set is old, and that the athlete has practised since (a done Renfo planned for it, `planned_skills`), is a candidate as concrete as an old PR: « Ton meilleur en Strict pull-up : 3 sur 5, il y a 2 mois. Retenter ? ». Its age threshold would be a pure convention.

## Benchmarks (M22)

A benchmark not redone for a while is the same kind of suggestion as an old PR: a retest. The same considerations apply. A retest is worth suggesting only when a change beyond the day-to-day noise is likely (about 6 % for a benchmark according to the M22 research, against 3 to 5 % for a 1RM), and only if the athlete trained in between. The first repeats of a benchmark improve mostly through pacing (epic #598), which makes an early retest look like progress.

This page does not design benchmarks. If both B7 and M22 are built, a benchmark to redo can be one more candidate of the same rule, after M22 has decided which comparisons are valid; until then B7 ignores benchmarks. Showing at most one suggestion keeps the two from competing on the home page.

## A proposed rule

Every line says whether it rests on a measure or is a convention.

**Candidates**, derived on each view, never stored:

1. **A lift to retest.** A lift and a rep count (1, 3 or 5) where the athlete has a record, whose current PR is at least **12 weeks** old, and that the athlete has trained since: at least **3 done sessions** since the PR with a Force part of that lift, or one done Renfo planned for it (`planned_lifts`, ADR 0046).
   - The 12 weeks are a convention placed at the low end of the 3 to 6 months inferred above, and inside the coaches' 9 to 12 weeks for an intermediate [11].
   - "Trained since" rests on [4]: without training in between, a retest measures noise. The 3 sessions are a convention.
   - The suggestion opens « Prévoir une séance PR » with the lift and rep count chosen (ADR 0045, `?lift=<id>:<reps>`).
2. **A started skill to retry** (optional). A started skill whose level is at least **6 weeks** old and that has a done Renfo planned for it since. Pure convention: nothing measured supports the 6 weeks. It opens the skill, where the athlete updates their best set.
3. **Not the muscle priority.** The "Bilan musculaire" tile already shows it on the same page. Repeating it as a goal adds nothing and is itself a suggestion, not a measure (ADR 0039).
4. **Not the nearest available skill**, for the reasons above; the skillset tiles already list them.

**Choosing one** (all conventions):

- **No suggestion** when the home page already has a plan for today (A1, #610) or a PR offer waiting (A2, #611). The athlete already has something to do.
- Otherwise, **the candidate trained most recently** wins: the athlete's own recent choice of what to train is the best available sign of what they care about now (an autonomy argument from [15][19], not a measure). On a tie, a lift before a skill, since only the lift has measured rates behind it.
- Among lifts trained on the same day, the oldest PR; then the lowest rep count.
- **One line, worded as a question**, with the age and the figure: « Ton PR de Back squat (5RM, 100 kg) date de 4 mois. Prévoir une séance PR ? » No counter, no reward, no streak.
- With no candidate, no line.

**What this rule cannot see**: training done outside Chalker; injury or a deliberate pause; a PR that is old because the lift is no longer a goal. The first and last are why "trained since" is required. A beginner, who progresses faster, gets their PRs from ordinary sessions anyway (ADR 0045, pr-attempts.md), so a single threshold is kept.

## Recommendation

**Keep a reduced form of B7**: one line on the home page suggesting a retest of a lift whose PR is at least 12 weeks old and that was trained since, opening the PR session. Optionally, the same for a started skill retried since its last best. **Drop the muscle priority and the nearest skill** as sources: both are already shown on the home page, and nothing measured tells which skill is nearest or when it would be acquired. Add a benchmark to redo as a candidate only after M22.

What supports it: the rate of strength gain and the size of the noise (measured), and the fact that it reuses the PR session (ADR 0045). What does not: no study shows that such a suggestion improves adherence or performance. The available evidence on app prompts is of small effects that fade, and on goal setting of goals the person sets. The cost is low if the line is a question, hidden when nothing qualifies, and never pushed.

If the owner prefers not to show anything that research cannot back on adherence, **dropping B7** loses little: A3 (#612) will already show the latest PRs and their dates.

## What the search covered, and its limits

One agent searched on 2026-12-17, through PubMed, Europe PMC and the web, for: rate of strength gain by training status and over years; test-retest reliability and learning effects of the 1RM; the effect of repeated or frequent 1RM testing; testing frequency guidance; goal setting and physical activity; self-determination theory and exercise; activity suggestions and apps; autonomy-supportive wording and self-controlled practice; time to learn a pull-up, a muscle-up, a handstand or a double-under. Most papers were read as abstracts; the reading of each is given below. Facts already in [pr-attempts.md](pr-attempts.md) and [skill-regressions.md](skill-regressions.md) were reused, not re-read.

Not used: the percentages of strength gain by training status often attributed to the ACSM position stands (about 40 % for untrained down to 2 % for elite people) could not be checked in the text, which could not be extracted, and are left out. Locke and Latham's goal-setting theory is used only as the meta-analyses [12][13] apply it.

The search was not systematic. No study is of CrossFit athletes. No study tests a suggestion inside a training log, a prompt to attempt a maximum, or the time to acquire a gymnastics skill once its prerequisites are met. The 3 to 6 months of the rule are an inference from powerlifters and small trials.

## Sources

1. Grgic et al. (2020), test-retest reliability of the 1RM, systematic review, 32 studies: <https://pubmed.ncbi.nlm.nih.gov/32681399/>. **Full text**, read for [pr-attempts.md](pr-attempts.md).
2. Comfort and McMahon (2015), reliability of the back squat and power clean 1RM, 44 athletes: <https://pubmed.ncbi.nlm.nih.gov/25559912/>. **Abstract**, read for pr-attempts.md.
3. Ritti-Dias et al. (2011), training experience and reliability of the 1RM, 30 men: <https://pubmed.ncbi.nlm.nih.gov/21522076/>. **Abstract**, read for pr-attempts.md.
4. Micke F, Isenmann E, Geisler S, Held S. Effects of repeated 1RM testing on strength, velocity, and load-velocity profiling: a repeated measurement trial. J Sports Sci Med. 2025;24:303-310. <https://www.jssm.org/jssm-24-303.xml-Fulltext>. **Full text.** 14 trained men (2.1 ± 2.0 years of training), squat and bench, five tests: four a week apart, the fifth four weeks later.
5. Mattocks KT, Buckner SL, Jessee MB, Dankel SJ, Mouser JG, Loenneke JP. Practicing the test produces strength equivalent to higher volume training. Med Sci Sports Exerc. 2017. doi:10.1249/MSS.0000000000001300. <https://pubmed.ncbi.nlm.nih.gov/28463902/>. **Abstract.** 38 untrained people, knee extension and chest press, 8 weeks.
6. Androulakis-Korakakis P, Fisher JP, Kolokotronis P, Gentil P, Steele J. Reduced volume 'daily max' training compared to higher volume periodized training in powerlifters preparing for competition: a pilot study. Sports. 2018;6(3):86. <https://pmc.ncbi.nlm.nih.gov/articles/PMC6162635/>. **Abstract.** 10 lifters, 5 per group.
7. Latella C, Teo WP, Spathis J, van den Hoek D. Long-term strength adaptation: a 15-year analysis of powerlifting athletes. J Strength Cond Res. 2020;34(9):2412-2418. <https://pmc.ncbi.nlm.nih.gov/articles/PMC7448836/>. **Full text.**
8. Latella C, Owen PJ, Davies T, Spathis J, Mallard A, van den Hoek D. Long-term adaptations in the squat, bench press, and deadlift: assessing strength gain in powerlifting athletes. Med Sci Sports Exerc. 2022;54(5):841-850. <https://pubmed.ncbi.nlm.nih.gov/35019902/>. **Abstract.**
9. Steele J, Fisher JP, Giessing J, Androulakis-Korakakis P, Wolf M, Kroeske B, Reuters R. Long-term time-course of strength adaptation to minimal dose resistance training through retrospective longitudinal growth modeling. Res Q Exerc Sport. 2023;94(4):913-930. <https://pubmed.ncbi.nlm.nih.gov/35591809/>. **Abstract.**
10. Rhea MR, Alvar BA, Burkett LN, Ball SD. A meta-analysis to determine the dose response for strength development. Med Sci Sports Exerc. 2003. doi:10.1249/01.MSS.0000053727.63505.D4. <https://pubmed.ncbi.nlm.nih.gov/12618576/>. **Abstract.**
11. Ramos T. How often should you max out your lifts? BarBend. <https://barbend.com/news/how-often-should-weightlifters-max-out-lifts/>. **Full text.** A coaching article; its intervals cite no study.
12. McEwan D, Harden SM, Zumbo BD, et al. The effectiveness of multi-component goal setting interventions for changing physical activity behaviour: a systematic review and meta-analysis. Health Psychol Rev. 2016;10(1):67-88. <https://pubmed.ncbi.nlm.nih.gov/26445201/>. **Abstract.**
13. Epton T, Currie S, Armitage CJ. Unique effects of setting goals on behavior change: systematic review and meta-analysis. J Consult Clin Psychol. 2017;85(12):1182-1198. <https://pubmed.ncbi.nlm.nih.gov/29189034/>. **Abstract.**
14. Swann C, Jackman PC, Lawrence A, et al. The (over)use of SMART goals for physical activity promotion: a narrative review and critique. Health Psychol Rev. 2023;17(2):211-226. <https://pubmed.ncbi.nlm.nih.gov/35094640/>. **Abstract.**
15. Teixeira PJ, Carraça EV, Markland D, Silva MN, Ryan RM. Exercise, physical activity, and self-determination theory: a systematic review. Int J Behav Nutr Phys Act. 2012;9:78. <https://pmc.ncbi.nlm.nih.gov/articles/PMC3441783/>. **Abstract.**
16. Sheeran P, Wright CE, Avishai A, et al. Self-determination theory interventions for health behavior change: meta-analysis and meta-analytic structural equation modeling of randomized controlled trials. J Consult Clin Psychol. 2020;88(8):726-737. <https://pubmed.ncbi.nlm.nih.gov/32437175/>. **Abstract.**
17. Klasnja P, Smith S, Seewald NJ, et al. Efficacy of contextually tailored suggestions for physical activity: a micro-randomized optimization trial of HeartSteps. Ann Behav Med. 2019;53(6):573-582. <https://pmc.ncbi.nlm.nih.gov/articles/PMC6401341/>. **Abstract.**
18. Romeo A, Edney S, Plotnikoff R, et al. Can smartphone apps increase physical activity? Systematic review and meta-analysis. J Med Internet Res. 2019;21(3):e12053. <https://pmc.ncbi.nlm.nih.gov/articles/PMC6444212/>. **Abstract.**
19. Peters D, Calvo RA, Ryan RM. Designing for motivation, engagement and wellbeing in digital experience. Front Psychol. 2018;9:797. <https://pmc.ncbi.nlm.nih.gov/articles/PMC5985470/>. **Full text, except its last fifth.**
20. Hooyman A, Wulf G, Lewthwaite R. Impacts of autonomy-supportive versus controlling instructional language on motor learning. Hum Mov Sci. 2014;36:190-198. <https://pubmed.ncbi.nlm.nih.gov/24861925/>. **Abstract.**
21. St Germain L, McKay B, Poskus A, et al. Exercising choice over feedback schedules during practice is not advantageous for motor learning. Psychon Bull Rev. 2023;30(2):621-633. <https://pubmed.ncbi.nlm.nih.gov/36163607/>. **Abstract.**
22. Flanagan SP, Vanderburgh PM, Borchers SG, Kohstall CD. Training college-age women to perform the pull-up exercise. Res Q Exerc Sport. 2003;74(1):52-59. <https://pubmed.ncbi.nlm.nih.gov/12659476/>. **Abstract**, which gives no count of women nor of successes.
23. Smithsonian Magazine. Women can't do pull-ups? Not so fast. <https://www.smithsonianmag.com/smart-news/women-cant-do-pull-ups-not-so-fast-94631658/>. **Full text.** Press coverage of the University of Dayton study, the source of "4 of 17" and "three months, three times a week"; it does not name the paper, assumed to be [22].
24. Rohleder and Vogt (2019), wrist strategy coaching of the handstand in novices: <https://www.fsp.uni-lj.si/mma/-/20190602135714/>. **Abstract**, read for skill-regressions.md.
25. CrossFit, Gagnon (2025), first ring muscle-up, Rx plan: <https://www.crossfit.com/essentials/crossfit-ring-muscle-up-rx-plan>. **Full text.** Coaching.
26. CrossFit, Gagnon (2025), first handstand push-up, Rx plan: <https://www.crossfit.com/essentials/crossfit-handstand-push-up-rx-plan>. **Full text.** Coaching.
