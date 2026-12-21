# 0059. The weight beside the PRs: a 7-day mean, as a ratio, on the lift page, after a PR, in the PR session and on « Progrès »

- Status: proposed
- Date: 2026-12-21
- Issues: #867 (epic #868)
- Amends: [0057](0057-body-measurements.md) (« using the weight elsewhere is a later decision »: this is it)
- Builds on: [0005](0005-per-athlete-isolation.md), [0007](0007-catalogues-and-derived-state.md), [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md), [0025](0025-offline-mode.md), [0043](0043-time-zone-per-athlete.md), [0045](0045-pr-session-and-pr-offers.md), [0058](0058-withings-through-open-wearables.md)

## Context

Since M35 Chalker keeps a history of weigh-ins: the weight, typed or received from Withings, and the fat and muscle mass that a scale gives (0057, 0058). Only Profil shows them. The owner asked on 2026-12-21 what they could bring to the training, starting from one example: a PR read against the weight of that time.

**The literature** was read the same day, in the owner's report « Indicateurs Withings et preuves scientifiques »:

- Only the weight is precise enough to be crossed with a load: 0.1 to 0.3 kg from a reference ([Collier 2020](https://pmc.ncbi.nlm.nih.gov/articles/PMC7151625/), [Frija-Masson 2021](https://pmc.ncbi.nlm.nih.gov/articles/PMC8122302/)). Fat, lean and muscle mass are 3 to 4 kg from DEXA, in a direction that depends on the population, and a month of real change in a trained athlete (about 0.4 kg of lean mass) is below what a home scale detects.
- For an athlete compared with themselves, the plain ratio load / body weight is enough. Allometric scaling and the points scores (DOTS, IPF GL, Wilks, Sinclair) correct a bias between people of different sizes; within one person they move with the ratio, by about one plate on 140 kg over a 5 % weight loss, and are numbers nobody reads at a glance.
- Strength holds in an energy deficit while lean mass does not ([Murphy & Koehler 2022](https://pubmed.ncbi.nlm.nih.gov/34623696/)): a load kept at a lower weight is a real gain of relative strength.
- The weight follows a weekly cycle, about 0.35 % in [Turicchi 2020](https://pmc.ncbi.nlm.nih.gov/articles/PMC7192384/); the groups who study it smooth it over about a week.
- Weight and body composition are sensitive data for athletes. The IOC asks that they be treated as confidential, and that their effect on performance not be overstated ([Mathisen 2023](https://acuresearchbank.acu.edu.au/item/90497/best-practice-recommendations-for-body-composition-considerations-in-sport-to-reduce-health-and-performance-risks-a-critical-review-original-survey-and-expert-opinion-by-a-subgroup-of-the-ioc)).

**The owner's data**, read on 2026-12-21 in production (aggregates only):

| | Value |
| --- | --- |
| Weigh-ins | 78 in 90 days, all received, on 77 days; the longest gap 4 days, about 6 days weighed in any 7 |
| Weight from one day to the next | standard deviation 0.56 kg, 0.6 % of the weight; 0.52 kg around the 7-day mean |
| Weekly cycle | Monday 0.7 kg heavier than Thursday on average, 0.8 % |
| Fat and muscle mass | day-to-day standard deviation 0.29 kg and 0.52 kg; between the first and the last two weeks, −0.3 kg and +0.2 kg: inside the noise |
| Records | 9, from 2026-05-29 to 2026-12-06; 3 have a weigh-in in the 7 days before, the 6 others predate the first weigh-in (13 records for all athletes, the same 3) |
| Back squat, bench press, deadlift | back squat 1RM and 3RM, deadlift 1RM and 5RM, bench press 5RM only |

So one weigh-in moves a ratio by up to about 1 %, which is the second decimal; a 7-day mean removes the weekly cycle. And most of the records that exist today are older than any weigh-in.

## Decision

**Only the weight is used outside Profil.** Fat mass and muscle mass stay in Profil as estimates (0058) and never divide a load. No points score and no allometric score.

### The weight of a day

The weight that applies to a record, to a session or to today is the **mean of the weigh-ins of the 7 days ending on that day**, in the athlete's zone (0043): the mean of each day's weigh-ins, then of the days. Typed and received weights count alike; a deleted received weigh-in (no value) does not count. No weigh-in in those 7 days: no weight, and nothing is shown that needs one.

It is derived on each view and never stored, like a PR (0007): a weigh-in added, received late or deleted changes the ratios of the days it covers. The 7 days are a design choice that no study sets; they take one weekly cycle.

### The ratio

The ratio of a record is its load divided by the weight of its date, shown with two decimals: « 1,75 × ton poids ». It applies to every record (any lift, 1, 3 or 5 reps), never to an estimated 1RM (0020) or to a set that is not a record.

### Where it shows

1. **The lift page** (`/lifts/{id}`). Each record carries its ratio, when its date has a weight. Under the records, the weight curve (the 7-day mean) over the months the records cover, drawn by the server like the composition chart. When the best ratio of a rep count is not that of the PR, the page says so once: « Meilleur rapport : 1,82 × ton poids, 120 kg le 12/10 ». The PR stays the heaviest record. The page says in one sentence what the ratio is.
2. **After saving a record**, typed or automatic (0045): the message gives the ratio of the new PR when its date has a weight, « Nouveau PR : 140 kg, soit 1,75 × ton poids ». A session validated offline gives none when it is sent.
3. **The PR session** (`/prs/session`, its summary). On a chosen lift whose PR date and today both have a weight, and when the two differ by 2 % or more, one line: « PR de 140 kg le 12 avril, à 82,0 kg. Tu pèses 78,4 kg aujourd'hui. » Nothing more: no « plus difficile », no estimate changed. The 2 % is a design choice, above the day-to-day noise of a 7-day mean.
4. **« Progrès »**, a page of its own (area `insights`), reached from the bar of the PR board. For each lift with at least two records that have a ratio, the ratios of its records over time, with the weight curve under them. It lists nothing else and is not linked while no lift qualifies.

The PR board does not change: a ratio beside each PR would crowd it on a phone.

### The athlete's choice and the tone

- A setting in Profil, under « Taille et poids », hides the weight outside Profil: no ratio, no curve, no PR session line, no « Progrès ». It is on (shown) by default, one boolean column on `athletes`. An athlete who typed or received no weight sees none of it anyway, and no prompt to add one.
- No text presents a weight change as good or bad, and no colour marks one: a lighter weight is a fact, not a success. No level, no target, no advice (0058).

### Privacy and offline

- Nobody else sees any of it (0005). No weight, ratio or curve in a log, an error report, a bug report or a notification (0057).
- The copies kept on the phone (0025) carry no weight: offline, records show without a ratio, and the PR session line comes only with the server's answer.

### Not used

- Fat and muscle mass outside Profil; strength per kilogram of lean mass.
- Points and allometric scores; a ranking between athletes.
- The height, a BMI.
- The weight beside skills and benchmark attempts (owner, 2026-12-21): a skill is achieved once, and the day-to-day variation of a benchmark, about 6 % (0047), hides what a few kilos change.
- Later, not in M39: Linda's and Lynne's loads from the weight (#637); the load moved on a weighted pull-up or dip (after #627); a Farmer carry load from the weight.

## Alternatives considered

- **The latest weigh-in on or before the date.** Simple, but one Monday weigh-in is 0.7 kg above a Thursday one for the owner, about 1 % on the ratio.
- **The weight stored with each record.** A record would keep the weight of its day even if that weigh-in is deleted as someone else's. Derived values follow the history, as PRs do.
- **DOTS on a « Progrès » page** (the owner's first choice, dropped after the report): fitted on elite totals of the three lifts to rank people; for one athlete it says what the ratio says, less readably, and needs a PR on all three.
- **Strength per kilogram of muscle mass.** The scale's muscle mass is 4 kg off in the only independent study of a Withings scale, and moves by 0.5 kg from day to day for the owner: it would add more noise than signal.
- **Ratios on the PR board.** The board is read on a phone; the lift page has room.
- **Hidden by default, shown on request.** The athlete chose to give or connect a weight; the setting is one tap away.

## Consequences

- No new table: one column on `athletes` for the setting; the weight of a day is a domain function tested on its edge cases (no weigh-in, several a day, a deleted one, a day at the edge of the window, the athlete's zone).
- Today 3 of the owner's 9 records get a ratio. The others predate the 90 days that Open Wearables fetched at the connection. It can fetch older weigh-ins (up to 3650 days), but Chalker reads only the last 100 days; bringing them in is a separate decision (question 1).
- « Progrès » will be empty for most athletes until they have two records of one lift with a weight: it comes last.
- Open Wearables' `GET /summaries/body` names fat-free mass (Withings code 5) `muscle_mass_kg`. Chalker reads `/timeseries` with `skeletal_muscle_mass` (code 76), which is right; new code must keep it.
- At acceptance, the status line of 0057 and its row in the index point here.
- Stories, in order:
  1. Mockup: the lift page with ratios, curve and best ratio, the message after a PR, the PR session line and the setting.
  2. The lift page, the message after a PR and the setting (`rep-max`).
  3. The PR session line (`rep-max`).
  4. Mockup: « Progrès ».
  5. « Progrès » (`insights`).

## For the owner

1. **Older weigh-ins.** Fetch once, at the connection or on request, the weigh-ins older than 90 days that Withings holds, so that older records get a ratio? Proposal: yes, once, at the connection and for athletes already connected; it amends 0058 (« the first connection brings the last 90 days »).
2. **The setting**: shown by default (proposal), or hidden until the athlete turns it on?
