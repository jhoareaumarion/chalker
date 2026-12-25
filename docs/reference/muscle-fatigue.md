# Muscle fatigue over 7 days

Research and reasoning behind the "Fatigue estimée" map of the home page (#374, [ADR 0036](../explanation/adr/0036-estimated-muscle-fatigue.md)).

No validated model was found that predicts the fatigue of a muscle over several days from logged sets. The search was not systematic. The formula below takes its shape from a family of models used for performance and its parameter from a judgement.

## Values

The values in use, decided by the owner as a starting point.

| Value | App | Site |
|---|---|---|
| Half-life | 1 day | 1.5 days |
| Days counted | 7, today included | 7, today included |
| High, moderate, light from | 10, 5, 2 | 10, 5, 2 |

The site is frozen and keeps its half-life: an [accepted difference](../how-to/port-a-rule-to-the-app.md#when-the-two-disagree) (#1267).

History, newest first. To change a value, follow [Tune the fatigue estimate](../how-to/tune-the-fatigue-estimate.md).

| Date | Half-life | Days | Thresholds | Why | Issue |
|---|---|---|---|---|---|
| 2026-12-25 | 1 in the app, 1.5 on the site | 7 | 10, 5, 2 | Muscles stayed coloured after they felt recovered | #1267 |
| 2026-12-14 | 1.5 | 7 | 10, 5, 2 | "Élevée" came too fast: one exercise of 5 sets reached it | #391 |
| 2026-12-14 | 1.5 | 7 | 5, 3, 1 | First version | #374 |

## Models found

| Model | What it predicts | Time scale | Why it does not fit as it is |
|---|---|---|---|
| Banister impulse-response | Performance: a fitness term minus a fatigue term, each decaying exponentially with the training load | Weeks | Whole body, not per muscle [1] |
| Three-compartment controller (resting, active, fatigued) | Endurance time of a sustained isometric effort | Within an effort | Validated on endurance times only; recovery was not validated [2] |
| Four-compartment controller | The above, plus a long-lasting fatigue | Up to 24 h | Elbow flexors, isometric, parameters measured in a laboratory [3] |

## What the sources show

### Banister [1]

Nine elite swimmers over one season. The fit was significant in all of them (R² 0.79 ± 0.13) and stable when one performance was removed. The intervals on the useful parameters were wide (fatigue time constant 19 days, 95 % CI 6 to 32), and some parameters were so correlated (0.99) that the authors call their interpretation worthless.

### Three compartments [2]

The model was fitted to published intensity and endurance-time curves of six joints, not to new measurements. The authors leave the prediction of recovery times to future work.

### Four compartments [3]

Seven healthy adults, maximal isometric elbow flexions. After 60 contractions of 5 s, mean force was back to 67.6 % at 10 min, 81.9 % at 1 h and 92.9 % at 24 h; one subject of seven had fully recovered at 24 h. A three-compartment variant calibrated on other data predicts 99.8 % at 1 h, so a model of fatigue within an effort cannot be stretched to days. The article has a later correction (Front Physiol 2025;16:1682045), which was not read.

### Recovery after sets, to failure or not [4]

Ten young resistance-trained men, bench press then squat on a Smith machine at 75 % of the 1RM, three protocols in random order.

| Protocol (sets × reps done, of 10 possible) | What happened |
|---|---|
| 3 × 5 | Jump height and bar speed back to their starting values by 6 h |
| 6 × 5 | Jump height back by 6 h |
| 3 × 10, to failure | Bench press speed against the lighter load still lower at 48 h, jump height back only at 72 h |

The protocols to failure and not to failure differ mostly between 24 and 48 h.

## The estimate

For each muscle:

`fatigue = Σ session score × 0.5 ^ (days since the session / half-life)`

The session score is the one of the muscle map ([ADR 0020](../explanation/adr/0020-muscle-load-by-hard-sets-and-one-rep-max.md)): muscle factor × effort factor, summed over sets.

| Days since the session | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|---|
| Share left in the app (1 day) | 100 % | 50 % | 25 % | 12.5 % | 6 % | 3 % | 2 % |
| Share left on the site (1.5 days) | 100 % | 63 % | 40 % | 25 % | 16 % | 10 % | 6 % |

With thresholds of 10, 5 and 2, twice those of the session map for the high and light ends, a muscle that scored 10 reads in the app high on the day, moderate the next day, light the day after, and disappears 3 days after. A muscle that scored 5 reads moderate on the day and light the next. On the site, the 10 stays light one day longer and disappears 4 days after.

## What each choice rests on

| Choice | Rests on | Kind |
|---|---|---|
| Exponential decay, contributions added | The shape of the Banister model [1], applied per muscle | Borrowed: not validated per muscle |
| Effort factor weighs a set | Sets to failure are recovered from more slowly [4] | Direction measured; values from ADR 0020 |
| Half-life of 1 day, in the app | Athletes feel recovered while 1.5 days still colours the muscle. About 12.5 % is left at 3 days, when the slowest measure of [4] had just recovered | Judgement: no study gives it |
| Half-life of 1.5 days, on the site | About 25 % is left at 3 days | Judgement: no study gives it |
| Window of 7 days | Chosen for 1.5 days: 4 % would be left after 7 days, and under 1 % with 1 day | Follows from the half-life of the site |
| Thresholds 10, 5, 2 | Chosen by the owner. Hypertrophy gains of one session become undetectable around 11 fractional sets [5], which does not measure fatigue | Convention |

## Limits

- **Non-failure sets are overstated.** In [4] they were largely recovered within 6 h, while the estimate keeps 50 % of their score the next day in the app (63 % on the site).
- **Failure is not told apart.** ADR 0020 gives the same factor from 0 to 4 reps in reserve, and 6 × 5 at 5 in reserve scores as much as 3 × 10 to failure, though [4] found very different recoveries.
- **WOD parts are rough.** Their sets come from a budget of one per 2 minutes, a convention of ADR 0020.
- **Not the whole of fatigue.** Muscle damage from unfamiliar or eccentric work, sleep, food and other sports are ignored.
- **Narrow evidence.** [4] studies young trained men and two lifts; [3] one joint and isometric work.

To tune the half-life and the thresholds, compare the indicator with what athletes report feeling.

## Sources

1. Hellard P, Avalos M, Lacoste L, Barale F, Chatard JC, Millet GP. Assessing the limitations of the Banister model in monitoring training. J Sports Sci. 2006;24(5):509-520. <https://pmc.ncbi.nlm.nih.gov/articles/PMC1974899/> (the end of the discussion was not read)
2. Frey-Law LA, Looft JM, Heitsman J. A three-compartment muscle fatigue model accurately predicts joint-specific maximum endurance times for sustained isometric tasks. J Biomech. 2012;45(10):1803-1808. <https://pmc.ncbi.nlm.nih.gov/articles/PMC3397684>
3. Michaud F, Beron S, Lugrís U, Cuadrado J. Four-compartment muscle fatigue model to predict metabolic inhibition and long-lasting nonmetabolic components. Front Physiol. 2024;15:1366172. <https://pmc.ncbi.nlm.nih.gov/articles/PMC10974637/> (the end of the discussion was not read)
4. Morán-Navarro R, Pérez CE, Mora-Rodríguez R, de la Cruz-Sánchez E, González-Badillo JJ, Sánchez-Medina L, Pallarés JG. Time course of recovery following resistance training leading or not to failure. Eur J Appl Physiol. 2017;117(12):2387-2399. <https://doi.org/10.1007/s00421-017-3725-7>
5. Per-session volume meta-regression, "Is There Too Much of a Good Thing?" (read from summaries only). <https://link.springer.com/article/10.1007/s40279-026-02590-6>
