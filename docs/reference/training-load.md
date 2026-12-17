# Weekly regularity and training load

Research behind the proposed "regularity" block of the home page (B5, #605, epic #607): the sessions done this week against a weekly target set in the profile, the weeks in a row that met it and, from the session rating of effort ([ADR 0037](../explanation/adr/0037-session-rpe.md)), the load of the week, with a warning when a week is much heavier than the previous ones. Nothing is built; the owner decides from this page.

The search was not systematic. Each source says whether its full text, its abstract or only a summary by others was read. Full texts were read through a tool that extracts the page; for the longest ones the last part was not read, and the source says so. Figures are told apart as **measured** (a result of a study) and **convention** (a formula, a threshold or a recommendation chosen by authors).

## In short

| Part of B5 | What research supports for a recreational CrossFit athlete | Kind |
| --- | --- | --- |
| Sessions this week against a target | Setting physical activity goals raises activity (medium effect), in interventions that also had feedback and other techniques [17] | Measured |
| Weeks in a row that met it | Logged streaks keep people going while intact, and a broken one lowers later engagement unless it can be "repaired" [20]. Slack in a goal helps people resume after a miss [21] [22]; a reward for coming back after a missed workout was the best of 54 gym interventions [19] | Measured, outside CrossFit |
| Load of the week (RPE × minutes) | Valid against heart rate in many sports and on two benchmark WODs, with the CR-10 scale and a known duration [1] [4] [6] | Measured |
| Monotony and strain | Formulas of Foster; an early link with illness in 25 athletes [2]. With 2 to 6 sessions a week they mostly count rest days | Convention, weak evidence |
| Warning when a week is heavier | No evidence that warning on a ratio of loads lowers injury [10] [11]. A ratio predicts the coming load more than injury [11] | Measured absence of evidence |

## Session-RPE load

### The method

Foster's session RPE asks one rating of the whole session, on the CR-10 scale, about 30 minutes after it, and multiplies it by the session's duration in minutes: the load in arbitrary units (AU) [1] [3]. It was compared with a heart-rate method on cycling and basketball; the regressions of the two parts nearly overlapped, and the session-RPE score was higher in absolute value [1] (abstract).

| Question | What was found | Kind | Sources |
| --- | --- | --- | --- |
| Valid against heart rate? | In most sports reviewed, individual correlations with heart-rate TRIMP methods range from about 0.5 to 0.98; two studies found weak or no correlation (taekwondo r = 0.20; soccer, not significant) | Measured | [4] full text |
| Reliable? | Intraclass correlation 0.88 for resistance sessions [5]; from 0.55 (fencing) to 0.95 in the studies reviewed [4] | Measured | [4] full text, [5] abstract |
| Valid on CrossFit-type workouts? | 13 trained men, Fran (about 4 min) and Fight Gone Bad (about 17 min): session-RPE load correlated with Edwards' heart-rate TRIMP, r = 0.83 to 0.87 whatever the delay (0 to 30 min); ratings at 30 min were lower than earlier ones | Measured | [6] full text |
| Valid on resistance training? | Heavy sets of few reps were rated harder than light sets of many reps, for sessions of the same five exercises | Measured | [5] abstract |
| When to ask? | Foster asked about 30 min after; later reviews find the rating stable from 1 min to 14 days after [3]. On metcons, ratings right after were higher than at 30 min [6] | Measured | [3] abstract, [6] full text |
| Does duration already shape the rating? | Yes, more so the harder the effort: 15 against 30 min runs barely changed an easy rating and raised a hard one (Cohen's dz up to 2.5) | Measured | [8] abstract |

Limits of this evidence for Chalker: the CrossFit study is 13 trained men and two short metcons, not a whole class with a warm-up, a strength part and a WOD [6]. Its authors list these limits themselves.

### With Chalker's scale instead of CR-10

Chalker asks 1 to 10 with the words of the OMNI resistance exercise scale, shifted from 0-10 and with the odd values sharing a word ([ADR 0037](../explanation/adr/0037-session-rpe.md)).

- **No study of session RPE with OMNI-RES was found.** OMNI-RES was validated on sets of single exercises (Robertson et al. 2003, not read, as noted in ADR 0037). One study in children found session ratings on OMNI-RES higher than the mean of the ratings per set, and strongly correlated with it (r = 0.88); it was seen only in a search summary and is not listed below.
- **Another scale can be interchangeable.** CR-100 against CR-10 in 78 soccer players: mean difference -0.3 AU, correlations 0.95 between scales and 0.91 to 0.98 between changes [7] (abstract). That is a Borg scale against another, both with ratio properties; it does not show that OMNI-RES words behave the same.
- **What follows.** The product rating × minutes would be computable, and plausibly ranks an athlete's own weeks, since Chalker would compare an athlete only with themselves. It would not be a CR-10 load: its figures could not be compared with published ones (ADR 0037 already says so), and the shift of the scale (1 means "extrêmement facile", 0 in the original) adds a constant per session that inflates short easy sessions. This is a judgement, not a measurement.

### With RPE often left empty

The rating is optional, asked once, and was added on 2026-12-14: most past sessions have none.

- A weekly sum skips the unrated sessions, so a week reads lighter when the athlete forgot to rate, and a week-to-week comparison then measures how often they rated.
- Imputation has been studied for team sports, where the best simple method was the team's mean for the same session [15] (abstract). In Chalker each athlete does their own session, so that method has nothing to draw from; an athlete's own mean would hide exactly the variation the load is meant to show.
- An honest display would show the load only for a week where every session is rated, or say "3 séances sur 4 notées". This is a judgement.

### Getting a session's duration

Chalker stores no duration ([data model](data-model.md)): a session has `performed_at`; an AMRAP has its duration, a For Time its time or cap, an EMOM its intervals, a Strength part its cap; a Free-form part has nothing. A run ([ADR 0032](../explanation/adr/0032-run-a-planned-session.md)) knows its start and end on the phone but sends neither.

| Way | What it gives | Problem |
| --- | --- | --- |
| Estimate from the parts | The work time of the scored parts | Leaves out warm-up, rests between parts, skill work and Free-form parts. Foster's duration is the whole session; the reviews read do not say whether warm-up is counted ([4] notes only one study where removing rests changed little). A 12-min AMRAP in a one-hour class would count as 12 min |
| Store the run's start and end | The real duration of a run | Only for sessions done through a run; typed sessions stay without |
| Ask for it | The duration as the athlete remembers it, as in the CrossFit study of [14], which had athletes log minutes in an app | One more field, likely left empty like the rating; an estimate prefilled from the parts would bias the answer toward it |
| Drop the load | Nothing to estimate | Leaves the mean rating of the week, or the count of hard sessions, both readable without minutes |

No study was found on the accuracy of a self-reported session duration.

## Monotony and strain

Foster defined them in 1998 from daily session-RPE loads, rest days counting zero [2] (abstract):

- **Monotony** = mean daily load of the week / its standard deviation.
- **Strain** = weekly load × monotony.

In 25 experienced athletes, "a high percentage of illnesses" happened when an athlete passed their own thresholds, mostly of strain [2]. A later review cites a link of strain with illness and poor performance [4]. These are associations in small groups, and the thresholds were individual. A threshold of 2 for monotony circulates in coaching texts; no source read gives it.

With few sessions a week, monotony mostly counts the rest days. With sessions of equal load, rest days at zero and the population standard deviation (the sample one gives slightly lower values):

| Sessions in the week | 2 | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- |
| Monotony | 0.63 | 0.87 | 1.15 | 1.58 | 2.45 |

Computed here, not taken from a source. Varying the loads of 3 sessions (300, 450, 200 AU) gives 0.80, close to 0.87: the number of days off matters more than the variety of the sessions. For an athlete training 3 to 5 times a week, monotony says little more than the session count.

## Comparing a week with the previous ones

### What was proposed and what it rests on

The acute:chronic workload ratio (ACWR) divides the load of the last week by the mean weekly load of the last 4. Gabbett (2016) called 0.8 to 1.3 a "sweet spot" and 1.5 and over a "danger zone", and advised raising the weekly load by less than 10 % [9] (full text).

| Figure | Population | Kind |
| --- | --- | --- |
| About 4 % chance of injury in the next 7 days at a ratio of 0.99 or less; 2 to 4 times more at 1.5 or more | Elite cricket fast bowlers | Measured |
| Under 10 % injury risk with a weekly change from -5 % to +10 %; 21 % to 49 % with +15 % or more | Professional rugby league, 148 injuries, unpublished data | Measured, not peer reviewed |
| 0.8 to 1.3 "sweet spot", 1.5 "danger zone" | Cricket, Australian football, rugby league | Convention drawn from the above |

All from elite team sports. Gabbett warns that sports may differ [9].

### The criticism

- **Coupling.** In the usual ratio the last week is part of the 4 weeks it is divided by, which correlates the two terms [12] (article not read, its title and a summary only). In real monitoring data the coupled and uncoupled ratios differed little (effect sizes 0.04 to 0.21; correlation between the two ratios 0.88 to 0.99) [13] (abstract). Coupling is not the main problem.
- **The ratio itself.** It "fails to normalize the numerator by the denominator even when uncoupled", lacks a rationale, and is "not consistently and unidirectionally related to injury risk"; "there is no evidence supporting the use of ACWR in training-load-management systems or for training recommendations aimed at reducing injury risk" [10] (abstract).
- **Causality.** Studies report associations as if causal; in a simulation built so that the ratio had no link with injury, a link still appeared until the training day was modelled. "ACWR predicts injuries" may be better stated as "ACWR predicts the upcoming training load"; the Australian Institute of Sport advised not to use it as an indicator of injury risk [11] (full text, last fifth not read).
- **Reviews.** 27 studies, mostly elite team sports, one CrossFit study: results too varied to pool, some running the other way; "should not be interpreted with complete confidence" [16] (full text, last fifth not read). Another review of 20 studies of professional team sports found a higher risk at higher ratios, with heterogeneous methods [18] (abstract).
- **CrossFit.** Six competitive athletes over 16 weeks, ratio by exponentially weighted averages: no clear effect of the ratio alone; a high ratio with a low heart-rate variability went with more overuse problems the next week (relative risk 2.61, 90 % CI 1.38 to 4.93) [14] (full text). One of the authors develops the app that collected the data. In a review of 25 CrossFit studies, risk factors reported were age, sex, body mass index, previous injury, lack of coaching and competition; load was not among them in the abstract [23].

What the critics keep: the load shows whether the planned training was done, and practitioners should rely on progressive overload and adjust to the athlete's responses [11].

### What a warning could honestly say

Nothing in the sources supports a sentence about injury risk, a zone in colour or a threshold. A comparison stated as a fact, with no advice, stays true:

- Possible: « Semaine plus chargée que les 4 précédentes (+40 %) », shown only when every session of the 5 weeks is rated and timed.
- Not supported: « Attention, risque de blessure », « zone rouge », « réduis ta charge », any threshold of 1.3 or 1.5, the 10 % rule.

Even the factual sentence is a nudge; for an athlete returning after holidays or an injury, every week will read "heavier", which is the return [9] calls for, not a danger.

## Weekly target and streaks

| Question | What was found | Kind | Sources |
| --- | --- | --- | --- |
| Do goals raise exercise? | Multi-component goal-setting interventions: medium positive effect on physical activity (d = 0.55, 95 % CI 0.43 to 0.67; 45 articles, n = 5,912) | Measured | [17] abstract |
| Do game elements? | Gamified interventions: g = 0.42 (16 trials, n = 2,407); g = 0.15 at a follow-up of about 14 weeks | Measured | [24] abstract |
| How many sessions build a habit? | New gym members: at least 4 sessions a week for 6 weeks; consistency, simple exercises, setting and enjoyment predicted habit | Measured | [25] abstract |
| Does missing once break a habit? | A single missed day did not materially affect habit formation; very inconsistent people did not form one (Lally et al. 2010, daily behaviours; reported by its university, paper not read) | Measured | not listed |
| Do streaks help? | Seven studies: an intact streak in a log raises later engagement compared with a broken one, whatever the actual past behaviour; the drop is larger when people blame themselves, smaller when the streak can be repaired | Measured, not in exercise only | [20] abstract and summaries; the PDF could not be extracted |
| Does slack help? | Goals with "emergency reserves" (for example 2 skips a week): after a missed day, 55 % (weekly reserve) against 37 % (strict goal) came back the next day, in a one-month step challenge | Measured | [21] [22] summaries only |
| What brought people back to the gym? | 61,293 members, 4 weeks, 54 interventions: the best was a small bonus for returning after a missed workout (+27 % visits a week, likely inflated); bonuses for a consistent schedule had no effect; few effects lasted after the programme | Measured | [19] full text, last third not read |
| Rest weeks and injuries | No study was found on streaks during a planned rest week, a deload or an injury | | |

What this means for Chalker (judgement): a weekly target fits the evidence better than a daily one, since CrossFit sessions are not daily and [25] counts sessions a week. A streak that breaks at the first short week turns a holiday, a deload or an injury into a "failure", which [20] shows lowers engagement; one that tolerates a missed week, or counts "6 of the last 8 weeks" instead of an unbroken run, keeps the motivating part. None of these studies is on recreational CrossFit, and the athletes of Chalker already train regularly, while most studies here are about people starting.

The WHO recommends muscle-strengthening activity at least 2 days a week for adults, with 150 to 300 min of moderate or 75 to 150 min of vigorous aerobic activity [26] (abstract): a floor, not a target for a CrossFit athlete.

## Recommendation

**Keep a reduced form of B5: regularity only; drop the load and the warning for now.**

- **Keep:** the sessions done this week against an optional weekly target, and a regularity over recent weeks that a missed week does not wipe out (for example "6 semaines sur 8", or a streak that tolerates one short week). It rests on goal setting [17], habit [25] and streak research [19] [20] [21], none of it CrossFit-specific.
- **Drop the load:** Chalker has no session duration, the rating is optional and recent, and its scale is not the CR-10 the method was validated with. Any figure would measure how often the athlete rated and how the duration was guessed as much as the training.
- **Drop the warning:** no source supports a warning about injury from a comparison of weeks [10] [11] [16]; a factual comparison is possible only with complete data, which Chalker does not have.
- **Later, if wanted:** store the run's start and end, see how often athletes rate, then reconsider a load shown as a fact ("plus chargée que les 4 précédentes"), never as a risk.

The owner decides.

## What the search covered, and its limits

- **Searched:** PubMed (by its programming interface, abstracts), PubMed Central and publishers' open pages, web search for the behavioural papers. Terms: session RPE, functional fitness, CrossFit, CR-10, CR-100, OMNI-RES, monotony, strain, acute:chronic workload ratio, coupling, imputation, goal setting, habit, streaks, emergency reserves, gamification.
- **Not systematic:** one person, one day, English only. Papers behind a paywall were read from their abstract or not at all.
- **Not found:** session RPE with OMNI-RES; a study of training load in recreational CrossFit athletes beyond [14]; the accuracy of a remembered session duration; streaks during rest or injury.
- **Starting points of #605 checked:** Foster et al. 2001 exists as cited [1] but monotony and strain come from Foster 1998 [2]; the functional fitness study is Tibana et al. 2018 [6]; Gabbett 2016 [9]; Lolli et al. 2019 [12]; Impellizzeri et al. 2020 is two papers [10] [11].

## Sources

1. Foster C, Florhaug JA, Franklin J, Gottschall L, Hrovatin LA, Parker S, Doleshal P, Dodge C. A new approach to monitoring exercise training. J Strength Cond Res. 2001;15(1):109-115. <https://pubmed.ncbi.nlm.nih.gov/11708692/> (abstract)
2. Foster C. Monitoring training in athletes with reference to overtraining syndrome. Med Sci Sports Exerc. 1998;30(7):1164-1168. <https://doi.org/10.1097/00005768-199807000-00023> (abstract)
3. Foster C, Boullosa D, McGuigan M, et al. 25 years of session rating of perceived exertion: historical perspective and development. Int J Sports Physiol Perform. 2021;16(5):612-621. <https://doi.org/10.1123/ijspp.2020-0599> (abstract)
4. Haddad M, Stylianides G, Djaoui L, Dellal A, Chamari K. Session-RPE method for training load monitoring: validity, ecological usefulness, and influencing factors. Front Neurosci. 2017;11:612. <https://doi.org/10.3389/fnins.2017.00612> (full text, last sixth not read)
5. Day ML, McGuigan MR, Brice G, Foster C. Monitoring exercise intensity during resistance training using the session RPE scale. J Strength Cond Res. 2004;18(2):353-358. <https://doi.org/10.1519/R-13113.1> (abstract)
6. Tibana RA, Frade de Sousa NM, Cunha GV, Prestes J, Fett C, Gabbett TJ, Voltarelli FA. Validity of session rating perceived exertion method for quantifying internal training load during high-intensity functional training. Sports (Basel). 2018;6(3):68. <https://pmc.ncbi.nlm.nih.gov/articles/PMC6162408/> (full text)
7. Fanchini M, Ferraresi I, Modena R, Schena F, Coutts AJ, Impellizzeri FM. Use of CR100 scale for session rating of perceived exertion in soccer and its interchangeability with the CR10. Int J Sports Physiol Perform. 2016;11(3):388-392. <https://doi.org/10.1123/ijspp.2015-0273> (abstract)
8. Jesus RS, Batista RÉS, Santos VME, Ohara D, Alves EDS, Ribeiro LFP. Exercise duration affects session ratings of perceived exertion as a function of exercise intensity. Percept Mot Skills. 2021;128(4):1730-1746. <https://doi.org/10.1177/00315125211018445> (abstract)
9. Gabbett TJ. The training-injury prevention paradox: should athletes be training smarter and harder? Br J Sports Med. 2016;50(5):273-280. <https://pmc.ncbi.nlm.nih.gov/articles/PMC4789704/> (full text)
10. Impellizzeri FM, Tenan MS, Kempton T, Novak A, Coutts AJ. Acute:chronic workload ratio: conceptual issues and fundamental pitfalls. Int J Sports Physiol Perform. 2020;15(6):907-913. <https://doi.org/10.1123/ijspp.2019-0864> (abstract)
11. Impellizzeri FM, McCall A, Ward P, Bornn L, Coutts AJ. Training load and its role in injury prevention, part 2: conceptual and methodologic pitfalls. J Athl Train. 2020;55(9):893-901. <https://pmc.ncbi.nlm.nih.gov/articles/PMC7534938/> (full text, last fifth not read)
12. Lolli L, Batterham AM, Hawkins R, Kelly DM, Strudwick AJ, Thorpe R, Gregson W, Atkinson G. Mathematical coupling causes spurious correlation within the conventional acute-to-chronic workload ratio calculations. Br J Sports Med. 2019;53(15):921-922. <https://doi.org/10.1136/bjsports-2017-098110> (not read: title and a search summary only)
13. Coyne JOC, Nimphius S, Newton RU, Haff GG. Does mathematical coupling matter to the acute to chronic workload ratio? A case study from elite sport. Int J Sports Physiol Perform. 2019;14(10):1447-1454. <https://doi.org/10.1123/ijspp.2018-0874> (abstract)
14. Williams S, Booton T, Watson M, Rowland D, Altini M. Heart rate variability is a moderating factor in the workload-injury relationship of competitive CrossFit athletes. J Sports Sci Med. 2017;16(4):443-449. <https://pmc.ncbi.nlm.nih.gov/articles/PMC5721172/> (full text)
15. Benson LC, Stilling C, Owoeye OBA, Emery CA. Evaluating methods for imputing missing data from longitudinal monitoring of athlete workload. J Sports Sci Med. 2021;20(2):188-196. <https://doi.org/10.52082/jssm.2021.188> (abstract)
16. Maupin D, Schram B, Canetti E, Orr R. The relationship between acute:chronic workload ratios and injury risk in sports: a systematic review. Open Access J Sports Med. 2020;11:51-75. <https://pmc.ncbi.nlm.nih.gov/articles/PMC7047972/> (full text, last fifth not read)
17. McEwan D, Harden SM, Zumbo BD, Sylvester BD, Kaulius M, Ruissen GR, Dowd AJ, Beauchamp MR. The effectiveness of multi-component goal setting interventions for changing physical activity behaviour: a systematic review and meta-analysis. Health Psychol Rev. 2016;10(1):67-88. <https://doi.org/10.1080/17437199.2015.1104258> (abstract)
18. Andrade R, Wik EH, Rebelo-Marques A, Blanch P, Whiteley R, Espregueira-Mendes J, Gabbett TJ. Is the acute:chronic workload ratio (ACWR) associated with risk of time-loss injury in professional team sports? A systematic review of methodology, variables and injury risk in practical situations. Sports Med. 2020;50(9):1613-1635. <https://doi.org/10.1007/s40279-020-01308-6> (abstract, first half; conclusion from a search summary)
19. Milkman KL, Gromet D, Ho H, et al. Megastudies improve the impact of applied behavioural science. Nature. 2021;600(7889):478-483. <https://doi.org/10.1038/s41586-021-04128-4> (full text on PubMed Central, last third not read)
20. Silverman J, Barasch A. On or off track: how (broken) streaks affect consumer decisions. J Consum Res. 2023;49(6):1095-1117. <https://doi.org/10.1093/jcr/ucac029> (abstract and university summaries)
21. Sharif MA, Shu SB. The benefits of emergency reserves: greater preference and persistence for goals that have slack with a cost. J Mark Res. 2017;54(3):495-509. <https://doi.org/10.1509/jmr.15.0231> (summary by UCLA Anderson Review only)
22. Sharif MA, Shu SB. Nudging persistence after failure through emergency reserves. Organ Behav Hum Decis Process. 2021;163:17-29. <https://doi.org/10.1016/j.obhdp.2019.01.004> (summary by UCLA Anderson Review only; the figures of the step challenge come from it)
23. Rodríguez MÁ, García-Calleja P, Terrados N, Crespo I, Del Valle M, Olmedillas H. Injury in CrossFit: a systematic review of epidemiology and risk factors. Phys Sportsmed. 2022;50(1):3-10. <https://doi.org/10.1080/00913847.2020.1864675> (abstract)
24. Mazeas A, Duclos M, Pereira B, Chalabaev A. Evaluating the effectiveness of gamification on physical activity: systematic review and meta-analysis of randomized controlled trials. J Med Internet Res. 2022;24(1):e26779. <https://doi.org/10.2196/26779> (abstract)
25. Kaushal N, Rhodes RE. Exercise habit formation in new gym members: a longitudinal study. J Behav Med. 2015;38(4):652-663. <https://doi.org/10.1007/s10865-015-9640-7> (abstract)
26. Bull FC, Al-Ansari SS, Biddle S, et al. World Health Organization 2020 guidelines on physical activity and sedentary behaviour. Br J Sports Med. 2020;54(24):1451-1462. <https://doi.org/10.1136/bjsports-2020-102955> (abstract)
