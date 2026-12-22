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

The card shows whatever the nights say once the bands are active (#961, #986): a fold, open when something is suggested and folded otherwise (a normal session, an adjustment applied). Its title says what to do, with the main reason; open, one finding per measure follows (the RMSSD, then last night when known; the one that decides first, an arrow down when it weighs in the conclusion, a check otherwise), its figures and its chart: the RMSSD as a gauge, the nights as bars from bedtime to wake-up on a 22h-10h clock scale with the usual window and its legend. Then what the suggestion changes, and the method. Before the bands are active it says « Encore N nuits avant tes valeurs habituelles », `NightBands.Wait`: N is the recent nights short of `LeastRecent` plus the baseline nights short of `LeastBaseline`, counted among the nights with an RMSSD of the provider the bands read; with no such night, nothing is shown.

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

## The same bands in « Tendances » (`Trends`, #911)

The page « Tendances » draws, for each day of its 8 weeks, the gaps that `NightBands` reads that day (`NightBand.Gap` of the RMSSD and of the heart rate), with the same constants: a day before the bands are active has no point. Its own conventions are constants of `Trends`: 8 weeks drawn (`Weeks`), the mean of the 4 weeks before this one (`MeanWeeks`), the sleep of the 4 last full weeks (`SleepWeeks`), each with 3 nights at least (`LeastSleepNights`), its regularity the population standard deviation of the bedtimes, taken as minutes from noon so that a week across midnight is not split. The home page (#912) reads the same load and today's gap through `TrendQueries`, without drawing them.
