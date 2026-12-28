# Preparing a session from the nights: values

The conventions behind the card « Avant ta séance » (#909, #961, [ADR 0061](../explanation/adr/0061-polar-data-in-chalker.md) section 5): the personal bands of the nights, the suggestion read from them, and how a suggestion adjusts the session. Each value is a constant of the domain, named here; it changes by a pull request that updates this page, as the values of [ADR 0036](../explanation/adr/0036-estimated-muscle-fatigue.md) do. Changing the method needs an ADR. The research behind it is in [Polar éclaire la récupération](polar-indicators.md).

## The bands (`NightBands`)

The nocturnal RMSSD of a night is the mean of the RMSSD series of its sleep when the provider gives one; for Polar, whose series Open Wearables 0.11.0 does not hold, it is the `heart_rate_variability_avg` of its Nightly Recharge, the RMSSD of about the first four hours of sleep (#955). The nocturnal heart rate is the mean of the heart rate series, else the score's `heart_rate_avg` ([`nights`](data-model.md#nights)).

| Value | Constant | What it is |
| --- | --- | --- |
| 7 nights | `RecentNights` | The recent nights: the last 7 dates of waking, today's included |
| 4 nights | `LeastRecent` | The fewest recent nights with a value |
| 28 nights | `BaselineNights` | The baseline: the 28 nights before the recent ones; for sleep, the 28 before last night |
| 14 nights | `LeastBaseline` | The fewest baseline nights with a value; with the 4 above, about 3 weeks of nights before anything is read |
| 14 nights | `BreakNights` | So many dates in a row without a night start the baseline again |
| 0.5 SD | `BandSd` | The usual values: the baseline's mean ± 0.5 SD; within them, or above, nothing is suggested |
| 1 SD | `RecoverSd` | Further below than 1 SD, active recovery rather than lightening |
| 85 % | `ShortShare` | A night shorter than 85 % of the median of the baseline is short |
| 6 h | `ShortSeconds` | A night shorter than 6 hours is short, whatever the usual one; not for Garmin, which overestimates sleep: only the 85 % counts ([ADR 0062](../explanation/adr/0062-garmin-through-open-wearables.md) section 4) |

- **Nocturnal RMSSD.** Read on its natural log: the mean of the recent nights against the mean and the sample SD of the baseline. Shown in ms (`exp` of the recent mean), as a gap in % (`exp` of the difference of the means, minus 1), and against the usual values `exp(mean ± 0.5 SD)`.
- **Nocturnal heart rate.** The same, without the log. It is read beside the RMSSD and changes no suggestion.
- **Sleep.** Last night's duration against the median duration of the baseline. Beside it, as context only (#986, ADR 0061 section 5): the clock times of the last 7 nights in the athlete's zone (`NightSpan`, minutes from noon, so that 23:30 and 0:30 are an hour apart) and the usual window, the medians of the bedtimes and of the wake-ups of the same nights as the usual duration (`LastNight.UsualBed`, `UsualWake`; at least `LeastBaseline`). A night without a duration has no span. No suggestion reads them.
- **Which nights.** Those of the provider of the latest night (`Followed`; when two watches gave it, the one with more nights in the current baseline, #983), back to the last night of another provider (a night of another provider on a date this one also has is not a change: two watches worn together), and back to the last 14 dates in a row without a night. A new watch of the same provider does not start again: the common model of Open Wearables does not tell the device reliably.
- **A baseline that does not vary** (SD 0) suggests nothing.

## The suggestion

From DeBlauw 2021, below the band only:

| Nights | Suggestion | Main button |
| --- | --- | --- |
| RMSSD within 0.5 SD of the baseline, or above it, and last night not short | None: the card is folded, « Séance normale » | « Commencer » |
| RMSSD 0.5 to 1 SD below | Lighten the session | « Alléger la séance » |
| RMSSD more than 1 SD below | Active recovery | « Passer en récup active » |
| Last night short, RMSSD not below the band | Lighten the WOD only | « Alléger le WOD » |

With the RMSSD below the band, its suggestion wins over a short night.

The card shows whatever the nights say once the bands are active (#961, #986): a fold, open when something is suggested and folded otherwise (a normal session, an adjustment applied). Its title says what to do, with the main reason; open, one finding per measure follows (the RMSSD, then last night when known; the one that decides first, an arrow down when it weighs in the conclusion, a check when it is as usual; in the app, an « i » without colour when it is out of the usual values without weighing in the conclusion: a short night in an active recovery, an RMSSD above the usual values, #1322), its figures and its chart: the RMSSD as a gauge, the nights as bars from bedtime to wake-up on a 22h-10h clock scale with the usual window and its legend. Then what the suggestion changes, and the method. Before the bands are active it says « Encore N nuits avant tes valeurs habituelles », `NightBands.Wait`: N is the recent nights short of `LeastRecent` plus the baseline nights short of `LeastBaseline`, counted among the nights with an RMSSD of the provider the bands read; with no such night, nothing is shown.

In the app, a night that arrives while « Ta séance » is open changes the card until the athlete takes or refuses an adjustment, or begins; from then on nothing of it moves.

## The adjustment (`SessionAdjustment`)

| Value | Constant | What it is |
| --- | --- | --- |
| 25 % | `Share` | Loads of Force and Renfo parts, and the volume of a WOD, go down by about this share |
| 20 min | `RecoveryMinutes` | An active recovery: about 20 easy minutes in place of the parts |
| 2.5 kg | `LoadStepKg` | A barbell load, or a load without a standard list, goes down to a multiple of 2.5 kg, never under 2.5 kg |
| 1 min | `DurationStepSeconds` | The duration of an AMRAP and the cap of a For Time go down to the whole minute, never under a minute |

- **Lighten the session:** every load of a Force part, warm-up sets included, so that the ramp stays one; every load of a Renfo; the volume of each WOD. A warm-up part is kept.
- **The volume of a WOD:** an AMRAP's duration; an EMOM's intervals; a For Time's rounds (those of each block), or, done once, the reps of each line; and its cap. The loads of a WOD are kept. A benchmark lightened is no longer an attempt of it.
- **Lighten the WOD** (a short night alone): the same, on the WODs only.
- **Active recovery:** the parts are replaced by one Free-form part of about 20 easy minutes.
- **Rounding:** a dumbbell or a kettlebell goes to the next standard down of [`Standards`](../../src/Chalker.Domain/Standards.cs), the largest one strictly lighter than the load, else the load stays (24 kg kettlebell becomes 20 kg, 32 kg becomes 24 kg, 22.5 kg dumbbell becomes 20 kg, 12.5 kg becomes 10 kg); reps, rounds and intervals go down to the whole number, never under 1.

## A heavy day holds the rise (ADR 0075)

In the app only (#1372, `app/src/rules/heavy-day.ts`, [ADR 0075](../explanation/adr/0075-progression-of-a-renfo.md) section 6), from what is answered on « Ton ressenti », with or without a watch.

| Value | Constant | What it is |
| --- | --- | --- |
| 7 of 10 | `HEAVY_FATIGUE` | The fatigue from which the day is a heavy one |
| 4 of 6 | `HEAVY_SORENESS` | The soreness from which it is; either is enough |

- **What it does.** Each line of a proposed Renfo planned above the last time goes back to the reps and the load of that time (`risesOf`, `risesHeld`): the reps that every set reached, or those planned when one did not. « Ta séance » says « Pas de hausse aujourd’hui » and lists what changed. « Garder la séance prévue » undoes it, and can be undone, until « Commencer ».
- **Which lines.** Those counted in reps whose part says a target, and the loaded holds. Not a power movement, nor a Renfo typed by the athlete, nor a line whose last time was with the other prescription.
- **A miss does not count.** When less than planned was done on such a day (reps, sets or load), the plan kept or not, the [next loads](renfo-loads.md) follow the time before. What was done as planned counts.
- **Nothing is said** without an answer, under the thresholds, or when nothing was going up.
- **With the nights.** In a session lightened, or replaced by an active recovery, the rise is not held: the two do not add up. With the WOD alone lightened, it is.

## Beside the nights (ADR 0070)

Decided by [ADR 0070](../explanation/adr/0070-good-to-know-before-the-session.md), for the app only. The findings of « À savoir » change no suggestion. Their values are conventions: no source gives them. All four are built (#1257, #1258, `app/src/rules/to-know.ts`: `TO_KNOW_MOST`, `TO_KNOW_LOAD_ABOVE_PERCENT`, `TO_KNOW_NIGHTS`, `TO_KNOW_SHORT_NIGHTS`, `TO_KNOW_HEART_RATE_SD`, and the thresholds of the [fatigue](muscle-fatigue.md)).

- **Muscles.** The estimate is the app's, with its half-life of 1 day. « Works » is read on each movement of the plan as adjusted, its warm-ups left out: the muscles the catalogue gives it as principal or secondary, whatever its number of sets, so that a For Time without a time counts. The title names one or two such muscles; from three on, the two of the highest estimate, the highest first (at equal estimates, the order of the muscle catalogue), then how many others (« Quadriceps, fessiers et 2 autres encore chargés »), and the detail names them all (#1305). The finding names as few movements as cover them, those that work one as principal first. An active recovery has no movement, so none.
- **Short nights.** The nights the bands read (those of the watch followed), the last 4 with a duration among the last 7 dates of waking, today's included: a night without one is passed over for the one before, and with fewer than 4 nothing is said. Each is short by the rule above, against the usual duration of today (the median of the 28 nights before last night, at least 14). Whenever « Pourquoi » says that last night was short, whatever decided the suggestion, active recovery included, the count joins its finding (« 3e nuit courte sur les 4 dernières ») and leaves its place to the next finding (#1306). Else it is a finding of « À savoir ».
- **Nocturnal heart rate.** The 7-night mean and the usual values of the band, in bpm; exactly 1 SD is not said, nor anything when the baseline does not vary.
- **Nights.** Neither finding before the bands are active.
- **Load.** The figure and the gap of « Charge 7 j », and nothing when the mean of the 4 blocks is 0.
- **Which runs.** A plan of today that is not begun.

| Value | What it is |
| --- | --- |
| 2 | The most findings shown |
| « Élevée » | The estimated fatigue ([ADR 0036](../explanation/adr/0036-estimated-muscle-fatigue.md)) from which a muscle is named, when today's plan works it as principal or secondary |
| 3 of 4 nights | Short nights, by the rule above, among the last 4 that have a duration |
| 4 blocks, 20 % | The load of the last 7 days is above each of the 4 blocks before, and at least 20 % above their mean |
| 1 SD | The nocturnal heart rate over 7 nights is further above the baseline than this |

What the sources say. The search was not systematic, and no study tested this combination in CrossFit.

| Subject | What was found | Read |
| --- | --- | --- |
| Muscles | Sets to failure need 24 to 48 h more to recover ([Morán-Navarro 2017](https://pubmed.ncbi.nlm.nih.gov/28965198/), [review 2024](https://pmc.ncbi.nlm.nih.gov/articles/PMC11057610)) | abstract; in part |
| Several short nights | Can reduce the force of multi-joint movements ([Knowles 2018](https://pubmed.ncbi.nlm.nih.gov/29422383/)) | abstract |
| Load of 7 days | Rating × minutes is valid on WODs ([Tibana 2018](https://pmc.ncbi.nlm.nih.gov/articles/PMC6162408)); the acute:chronic ratio does not hold as a predictor of injury ([Impellizzeri 2020](https://pmc.ncbi.nlm.nih.gov/articles/PMC7534938)) | see [training load](training-load.md) and [Polar indicators](polar-indicators.md) |
| Nocturnal heart rate | Reliable at the wrist ([Nuuttila 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC8747571)); no trial found where it decides alone | see [Polar indicators](polar-indicators.md) |
| How the athlete feels | Follows the training load better than objective measures (56 studies, [Saw 2016](https://pmc.ncbi.nlm.nih.gov/articles/PMC4789708)) | in part |
| Asked apart | Fatigue and soreness were two markers beside the HRV and the heart rate at a given speed, in a trial with 30 runners: 10 km time −6.2 % against −2.9 % ([Nuuttila 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC9473708)). No study found compares one question with two | in part |
| Fatigue scale | Built from what participants chose among 12 descriptions and 12 drawings; follows effort on a bike, recovery and daily life ([Micklewright 2017](https://pmc.ncbi.nlm.nih.gov/articles/PMC5633636), CC BY 4.0) | in part |
| Soreness scale | Compared with a visual analogue scale in 400 runners ([Vickers 1999](https://pubmed.ncbi.nlm.nih.gov/10645112)); mean r = 0.80 with one, lower limbs ([Impellizzeri 2007](https://doi.org/10.1097/JSM.0b013e31815aed57)) | abstracts |

The figures of the two scales could not be opened at their publishers. The words of the fatigue scale come from [a copy of its chart](https://www.topendsports.com/health/tests/rating-fatigue.htm), those of the soreness scale from [a study that prints it](https://www.redalyc.org/pdf/3010/301031526007.pdf) and names Vickers.

## The same bands in « Tendances » (`Trends`, #911)

The page « Tendances » draws, for each day of its 8 weeks, the gaps that `NightBands` reads that day (`NightBand.Gap` of the RMSSD and of the heart rate), with the same constants: a day before the bands are active has no point. Its own conventions are constants of `Trends`: 8 weeks drawn (`Weeks`), the mean of the 4 weeks before this one (`MeanWeeks`), the sleep of the 4 last full weeks (`SleepWeeks`), each with 3 nights at least (`LeastSleepNights`), its regularity the population standard deviation of the bedtimes, taken as minutes from noon so that a week across midnight is not split. The home page (#912) reads the same load and today's gap through `TrendQueries`, without drawing them.
