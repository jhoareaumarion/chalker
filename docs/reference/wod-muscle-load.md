# Muscle load of a WOD

Research behind [ADR 0055](../explanation/adr/0055-wod-muscle-load-by-reps.md) (proposed): can the reps of an AMRAP, For Time or EMOM be turned into sets per muscle? Read on 2026-12-20. The search was not systematic.

**Short answer:** no published method was found. Counting sets near failure is supported for ordinary strength training; converting the reps of a mixed WOD into such sets is Chalker's own convention.

## What the sources show

| Question | What was found | Read |
| --- | --- | --- |
| Are sets a fair measure of volume? | The number of sets to failure, or near it, "seems to be an adequate method to quantify training volume" for 6 to 20+ reps, other variables being constant [1] | Abstract |
| Does the distance from failure matter? | Growth tends to increase as sets end closer to failure; strength gains hardly depend on it [2] | Search summaries only: the pages refused access |
| How many reps are possible at a load? | About 15 at 70 % of the 1RM and 5 at 90 %. It varies between people, more at light loads (SD 2.5 reps at 80 %, 4.4 at 60 %), and between exercises: more on the leg press than on the bench press. Estimates are less precise at light loads [3] | Full text, without the table in its figure |
| Does a WOD tire the muscles? | After Cindy, 32 trained young men jumped 7.3 % lower, 3 minutes after the end. Only the legs were measured [4] | First half of the text |
| Is there a method for CrossFit? | The part read of a systematic review gives none, per muscle or for the whole workout [5] | First third of the text |

## What other applications publish

| Application | Method | Read |
| --- | --- | --- |
| Strava | Working sets, not reps or weight; 1 for the primary muscle, 0.5 for a secondary one; shades relative to the most worked muscle of the session. CrossFit activities have a map, but how a WOD becomes sets is not said [6] | Full page |
| Fitbod | Weekly targets count sets, 1 and 0.5. Its recovery percentage uses sets, reps and load, by a formula it does not publish [7] | Search summaries |
| WHOOP | Volume and intensity from logged sets and motion sensors; formula not published [8] | Search summaries |
| WODCAT, WOD Tracker | A muscle map per WOD; method not published | Search summaries |

## What is not shown

- **Dividing reps by the reps of a hard set.** It assumes that 5 reps out of 10 possible are worth half a hard set, however they are spread. No source read tests it.
- **The value of a hard set of a bodyweight movement.** 10 pull-ups, 20 push-ups and 40 air squats are judgements.
- **A set equivalent for running, rowing or cycling.** The values keep the rate of one set per 2 minutes of ADR 0020, itself a convention.
- **The effect of short rests** on the load of each muscle in a WOD.

## Sources

1. Baz-Valle E, Fontes-Villalba M, Santos-Concejero J. Total number of sets as a training volume quantification method for muscle hypertrophy: a systematic review. J Strength Cond Res. 2021;35(3):870-878. doi:10.1519/JSC.0000000000002776. 14 studies, at least one year of training experience.
2. Robinson ZP, Pelland JC, Remmert JF, Refalo MC, Jukic I, Steele J, Zourdos MC. Exploring the dose-response relationship between estimated resistance training proximity to failure, strength gain, and muscle hypertrophy: a series of meta-regressions. Sports Med. 2024;54(9):2209-2231. doi:10.1007/s40279-024-02069-2. To check against the paper before relying on it.
3. Nuzzo JL, Pinto MD, Nosaka K, Steele J. Maximal number of repetitions at percentages of the one repetition maximum: a meta-regression and moderator analysis of sex, age, training status, and exercise. Sports Med. 2024;54(2):303-321. doi:10.1007/s40279-023-01937-7. <https://pmc.ncbi.nlm.nih.gov/articles/PMC10933212/>
4. Maté-Muñoz JL, Lougedo JH, Barba M, et al. Cardiometabolic and muscular fatigue responses to different CrossFit workouts. J Sports Sci Med. 2018;17:668-679. <https://www.jssm.org/volume17/iss4/cap/jssm-17-668.pdf>. No CrossFit experience; the order of the workouts was not random.
5. Malheiro A, Forte P, Rodríguez-Rosell D, Marques DL, Marques MC. Biomechanical and physiological demands of CrossFit: a systematic review. J Hum Kinet. 2026;103:161-183. doi:10.5114/jhk/214743.
6. Strava Help Center. Muscle map for strength activities. 2026-09-22. <https://support.strava.com/en-us/articles/15401529-muscle-map-for-strength-activities>
7. Fitbod Help Center. [Weekly set targets](https://help.fitbod.me/hc/en-us/articles/24739986755223-Weekly-Set-Targets); [Muscle recovery](https://help.fitbod.me/hc/en-us/articles/360006269014-Muscle-Recovery).
8. WHOOP. How WHOOP measures muscular load. <https://www.whoop.com/ca/en/thelocker/how-whoop-measures-muscular-load/>

The pages were fetched through a tool that summarises them: check a figure against its source before relying on it.
