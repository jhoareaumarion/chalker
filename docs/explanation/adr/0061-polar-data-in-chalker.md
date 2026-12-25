# 0061. Watch data in Chalker: Open Wearables' common model first, Polar's details apart; each value has a page and a use

- Status: accepted by the owner on 2026-12-21, by merging its pull request (#880); section 5 amended on 2026-12-21 by the owner, from mockup #908, by #920 (#909): the suggestion shows only on « Ta séance » and adjusts the session there, and the nocturnal RMSSD is shown in ms on a gauge; section 2 completed on 2026-12-22 by #955: for Polar, the nightly RMSSD comes from its Nightly Recharge; section 5 amended on 2026-12-22 by the owner, from mockup #956: the card shows whatever the nights, its title says what to do, folded on a normal day; amended by [0062](0062-garmin-through-open-wearables.md): Garmin's zones, two watches at once, no 6-hour limit for Garmin, one screen for every watch, which names its source; the section « Tendances » of the home page and the calendar week of the load (section 6) superseded by [0064](0064-home-page-in-three-sections.md) on 2026-12-22 (« Forme »; the load over the last 7 days); amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site; section 5 amended for the app by [0070](0070-good-to-know-before-the-session.md) on 2026-12-25
- Date: 2026-12-21
- Issues: #864, for the stories of M38 and the milestones after it (epic #865); archive #877, mockup #878, watch trial #861
- Amends: [0037](0037-session-rpe.md) (« the rating counts in no other figure »: it counts in the session load); [0048](0048-home-page-of-the-day.md) (the session-RPE load « left out on purpose » comes back, as its own condition foresaw: runs store their duration)
- Builds on: [0005](0005-per-athlete-isolation.md), [0018](0018-session-time-of-day.md), [0025](0025-offline-mode.md), [0029](0029-planned-sessions-and-proposed-renfo.md), [0031](0031-planned-session-reminders.md), [0032](0032-run-a-planned-session.md), [0036](0036-estimated-muscle-fatigue.md), [0043](0043-time-zone-per-athlete.md), [0050](0050-milestone-versions.md), [0058](0058-withings-through-open-wearables.md)

## Context

Polar is connected since M37 (#862, ADR 0058), and since #877 (v1.8.4, ADR 0058 « Polar archive ») Chalker archives them raw in `wearable_records`, every hour, before Polar's 30 days of workouts and 28 of nights run out: each workout once, with its samples (heart rate every second, RR intervals when the strap records them) and zones, never its route; each night with its heart rate, RMSSD and breathing rate, read again during its first 3 days. The archive stays after « Déconnecter Polar »; the reset deletes it. Nothing is read, shown or counted from it yet. The owner wants Polar data to give context to a done session, to help prepare the next one, and to show trends over weeks (#865).

A literature review done with the owner on 2026-12-21 rated 31 Polar indicators: [Polar indicators](../../reference/polar-indicators.md) (French). In short:

- **No Polar indicator is validated for CrossFit or strength training.** Polar's composite scores (Nightly Recharge, ANS charge, Cardio Load and its status, sleep score, SleepWise) rest on Polar's white papers only.
- **Session load: session-RPE × duration** (Foster) is the best marker of internal load in high-intensity functional training. It follows Edwards' zone TRIMP closely (r = 0.83–0.89), Banister's TRIMP, which is Polar's Cardio Load, poorly (r = 0.56). Heart rate misses heavy, short and isometric work.
- **Sensor.** A chest strap is valid even in agitated exercise; a wrist sensor is poor in resistance work (±5 bpm only 34.5 % of the time in a circuit). No optical sensor is validated during a WOD.
- **Readiness.** Nocturnal heart rate (ICC 0.93–0.998) and nocturnal RMSSD (ICC 0.93, but a mean error of 16 % at Polar's wrist) are reliable as trends against one's own baseline, not as values. The one randomised trial in functional training ([DeBlauw 2021](https://pmc.ncbi.nlm.nih.gov/articles/PMC8705715/), n = 55) got the same gains with half the high-intensity days, with a published rule on the 7-day mean of ln RMSSD against a 14-day baseline. Sleep duration is accurate, sleep stages are not; a short night costs about 10 % of strength-endurance and 3 % of maximal strength.
- **Trends.** Weekly session-RPE load is valid. The acute:chronic ratio behind Polar's Cardio Load status is refuted as an injury predictor and never studied in CrossFit.

What Open Wearables gives, checked in 0.11.0 and its [coverage matrix](https://github.com/the-momentum/open-wearables/blob/main/docs/providers/coverage.mdx) (#861, #864):

- **Its common model**, the same for Polar, Garmin and Suunto (and Oura, Whoop, Google Health; Strava has workouts only): a workout's type, start, end, mean and maximum heart rate, distance; a night's sleep start, end and duration, its mean RMSSD and its mean heart rate. Polar gives a night's mean heart rate, not a resting heart rate.
- **Polar's pass-through only** (`GET /api/v1/providers/polar/users/{id}/workouts?samples=true&zones=true`), within Polar's 30 days: a workout's heart rate samples, its time per zone and, recorded with a chest strap, its RR intervals. Open Wearables does not keep them; #877 does.

Chalker has no session duration today (`sessions` holds a date and a wall-clock time, ADR 0018), the rating of effort counts nowhere (ADR 0037), and there is no page of trends: the home page and the muscle review (ADR 0039, 0048) are what the `insights` area covers.

## Decision

### 1. Generic first, Polar apart

**Chalker reads Open Wearables' common model**, and keeps on every received value the provider it comes from (`polar` today). Everything in sections 3 to 5 that comes from that model works the same for another provider once it is connected; nothing there names Polar.

**What only Polar's pass-through gives is a part of its own**: the heart rate graph, the time per zone, Edwards' TRIMP and the source of the heart rate inferred from RR intervals. A workout of another provider shows without them, with no empty place.

**A baseline never mixes two providers.** When the provider of an athlete's nights changes, the baseline starts again (section 5).

Another provider is a connection decision of its own (ADR 0058 pattern): Garmin needs an approved developer program and a public webhook address, Suunto refuses personal use.

### 2. Storage

**The raw archive, `wearable_records` (#877), stays**, as the only copy once Polar's windows have passed. It is never shown. It allows a figure to be worked out again when a rule changes, and a value left out now to be added later from what is already kept (the breathing rate of the nights is; skin temperature is not archived).

**Chalker draws what it uses into its own typed tables**, so that the shape of Open Wearables' answers, which changes before its 1.0, stays in the code that draws, and no page reads `jsonb`. Both are athlete-owned (ADR 0005), drawn by the hourly pass of #877 right after it archives: a workout once, as it is archived once; a night again each time its row is replaced during its first 3 days.

| Table | One row per | What it holds |
| --- | --- | --- |
| `workouts` | athlete, provider and provider's workout id (unique) | sport (Open Wearables' type), start and end (`timestamptz`), duration, mean and maximum heart rate, distance; from the pass-through: seconds in each of the five zones (null when not given), the zone limits as given, the heart rate every 5 seconds (a `smallint[]`, the mean of the samples in each 5 s; null when not given), the source of the heart rate (`chest`, `wrist` or null); the session it is linked to (`session_id`, null, unique, set to null when the session is deleted); the session for which its proposal was dismissed (null) |
| `nights` | athlete, provider and date of waking up in the athlete's zone (unique) | sleep start and end, sleep duration, mean RMSSD, mean heart rate |

- **Where the nightly RMSSD comes from** (#955, 2026-12-22). Open Wearables 0.11.0 holds no RMSSD series for Polar, only heart rate and steps. It holds Polar's Nightly Recharge as a recovery score (`/health-scores?category=recovery`), one a night, whose `heart_rate_variability_avg` is the RMSSD of about the first four hours of sleep and `heart_rate_avg` the heart rate over the same window. The hourly pass archives that score with the night of the same day of waking up (under `recovery` in its `wearable_records` row), and a night takes the score's values when its series give none. The series stay the first source, for the providers that give them. This uses the two components as values, not Nightly Recharge or the ANS charge as scores (section 7).

- **Every 5 seconds** is enough for a graph of a phone's width (720 values an hour) and for a time in zone; the samples per second stay in the archive.
- **Nothing derived is stored**: the session load, Edwards' TRIMP, the pace, the bands and the trends are worked out on each view, as the fatigue of ADR 0036.
- **No GPS trace** is kept anywhere (#877).
- **After « Déconnecter »** the archive, `workouts`, `nights` and the links stay, as the weigh-ins received from Withings (ADR 0058); the athlete can still dissociate. **« Réinitialiser mon compte »** deletes all of them, and its question names them.
- No health value is written in a log, an error sent elsewhere or a bug report (ADR 0057).

### 3. A done session

**A session has a duration of its own**: `sessions.duration_seconds` (integer, null), and where it comes from, `duration_source` (`run` or `typed`). The watch's duration stays on its workout and is never copied there. The duration that counts is chosen in this order: a typed one, then a linked workout's, then the run's.

- The whole session counts, rests, warm-up and cool-down included (Foster).
- **A run** writes the time from its start to its end. The end is taken on the phone, so that a run saved later from the outbox (ADR 0025) is not lengthened by the wait.
- **A linked workout** gives its duration, which counts in place of the run's: the watch is what the athlete started and stopped on purpose.
- **The athlete can correct it** (the duration wheel of M31, where the rating is asked); a typed duration is never overwritten. The watch then offers its own value, it does not replace.
- When the watch covers only the WOD, its duration is short and the session load too: the duration says where it comes from (« d'après la montre »), and the athlete corrects it. No rule guesses it.
- A session without a duration has no session load. A plan has none (ADR 0029).

**The session load is the rating of ADR 0037 × the duration in minutes**, in arbitrary units, rounded to a whole number. It is the main load figure, shown on the detail of a done session that has both, watch or not. It amends ADR 0037: the rating now counts in this figure, and only in it and the weekly load (section 6). Its figures do not compare with published CR-10 loads, as ADR 0037 already says. **The rating is used as the athlete gave it, 1 to 10**, not turned back into OMNI's 0 to 10 (owner, 2026-12-21): Chalker shows only the athlete's own trends, with no threshold from the literature. The scale would only matter for a comparison with published loads, which no scale here allows anyway (the anchors of CR-10 and OMNI differ), and the rating as it is keeps all ten levels.

**The « Montre » block** of a done session linked to a workout (its detail, and a line on its card):

| Shown | From | Rule |
| --- | --- | --- |
| Start, end, duration | common model | in the athlete's zone (ADR 0043) |
| Session load | Chalker | as above |
| Mean and maximum heart rate | common model | the maximum only when the source is not the wrist: a single wrist artefact sets it |
| Heart rate graph, coloured by zone | pass-through | drawn by the server, as the PR chart |
| Time per zone | pass-through | a histogram of the five zones on the detail; one stacked bar on the card of a linked session (100 % of the duration, Z1 to Z5). The zones keep Polar's colours (grey, blue, green, yellow-orange, red), always with their labels, so that colour is never alone (owner, 2026-12-21) |
| Edwards' TRIMP, « dose cardio » | Chalker | Σ minutes in zone *i* × *i*, *i* = 1 to 5, beside the session load, never in its place |
| Distance, pace | common model | for a cardio sport only (run, row, bike, swim, ski erg and walk, by Open Wearables' type): min/km, min/500 m, km/h, min/100 m |
| Source of the heart rate | inferred | « ceinture » or « poignet » when known; the wrist adds « peu fiable en force et en WOD »; unknown shows nothing |

- **Edwards' TRIMP** uses the zones as the watch gives them. Polar's default zones (50–60 % … 90–100 % of the maximum heart rate) are Edwards' zones; with zones the athlete set otherwise, the figure is the same sum on other limits. *To confirm in #861: whether the zones come through the pass-through for a real workout, and with which limits.*
- **The source of the heart rate.** Polar does not say which sensor measured a workout. RR intervals are recorded only with a chest strap (H6–H10): with RR intervals, the source is `chest`. *To confirm in #861: that RR intervals appear with the chest strap (the owner always uses one) and not with the wrist, and whether the sport profile needs a setting.* If it holds, a Polar workout without RR intervals is `wrist`. **The athlete can also set it** (owner, 2026-12-21): the Polar row of « Applis et appareils » in Profil opens Polar's settings, where the heart rate sensor is chosen: « Déduire automatiquement » (the default, from the RR intervals; offered only if #861 confirms they tell), « Ceinture » or « Poignet ». A chosen sensor applies to every Polar workout of the athlete, past ones included, and wins over the inference. Without inference or choice, the source is unknown. A workout of another provider has an unknown source. This page needs a mockup (#878).
- **Heart rate samples.** *To confirm in #861: that the pass-through returns them for a real workout, and at which interval.* Without them, no graph.

Not read for a session: calories, Polar's Cardio Load and Training Load Pro, Muscle Load, Running Index, the heart rate recovery after the effort.

### 4. Associating a workout and a session

**A workout is proposed, the athlete confirms.** Nothing is linked without them.

- **Proposed** for a done session when their times overlap: the session from its date and time (wall-clock in the athlete's zone, ADR 0018, 0043) for its duration, or 2 hours without one, widened by 30 minutes on each side for a watch started late or stopped late. With two sessions on a day, a workout is proposed to the one whose start is closest to its own only. A session at 00:00 (one saved before ADR 0018) gets no proposal, only the list. A plan is never proposed a workout; once validated, it is a done session.
- **Linked**: a workout to one session at most, a session to one workout at most (owner, 2026-12-21: two watch workouts for one session does not happen).
- **« Dissocier »** deletes nothing: the workout goes back to the list. The session load falls back to the session's own duration, the run's or the one typed in, as for a session that never had a watch. With no duration of its own, the session has no load.
- **A dismissed proposal** is not made again for that session; the workout stays in the list.
- Changing a session's date or time keeps its link: the athlete confirmed it.

**The views**, each with its mockup before its story (#878 for the first three):

1. **A done session**, its detail and its card. Linked: the « Montre » block, with « Dissocier ». Not linked, a workout proposed: « Séance Polar de 18 h 05, 52 min : l'associer ? », accepted or dismissed. Not linked, nothing proposed, Polar connected: « Associer une séance Polar », which opens the list. **Every done session's detail has three sections**, with a sticky anchor bar « Contenu · Effort · Corps » above them (owner, 2026-12-21, #878). The bar uses plain text links to `#seance-contenu`, `#effort` and `#corps`, in equal parts of the width, with the current one underlined. **The bar is tabs** (owner, 2026-12-23, #1027): the script shows one section at a time, from the top of the page, without fetching anything, so offline too; the title, the bar, the date and its icons stay above every section. It adds no step to the history, and the address keeps the section, so an address with one opens on it. Without the script, the three sections show one after the other and the links are plain.
   - « Contenu » is the parts of the session, with everything else that is neither « Effort » nor « Corps ». Its anchor is `#seance-contenu`, because `#contenu` is already the target of the « Aller au contenu » skip link on every page.
   - « Effort » is in every done session. It holds the session's RPE, moved there from where the detail shows it today, or « RPE non noté » when it is not rated. When rated, it also holds the session load with its calculation. With a watch app connected (Polar now, others later through Open Wearables), it also holds the offer to link a workout, or the linked workout's « Montre » block (heart rate, zones, dose cardio, « Dissocier »). Without a connected app, it shows the RPE and the load only, with no mention of watches.
   - « Corps » is the muscle map. A session can lack one: one with Free-form parts only, such as a session created from a cardio workout, or one whose movements reach no level. « Corps » and its link are then left out.
   - « Contenu » and « Effort » are always there, so the bar shows on every done session's detail, with two or three links.
2. **The workouts not linked**, of the last 30 days: date, sport, duration, mean heart rate. One is chosen to associate with the session it was opened from. From the list opened by itself, a cardio workout can be « Créer une séance »: a done session at the workout's start, one Free-form part naming the sport and the distance, linked to the workout, the rating asked as at the end of a run.
3. **The end of a run**, when Polar is connected: the athlete first syncs the watch with Polar Flow, then taps « Chercher ma séance Polar ». Chalker then checks at once (below) and offers the overlapping workout, ticked. If none is found, it says « Pas encore là », with a retry, or later from the card. The check never blocks « Valider la séance ». No state says that a workout has not arrived unless the athlete asked.

**Checking at once** (owner, 2026-12-21). A workout reaches Chalker through four steps: the watch syncs with Polar Flow (only the watch or its app can do that), Polar has the workout, Open Wearables reads it (hourly), and #877's archive reads it (hourly). Chalker shortens the last two on demand. For the athlete alone, it reads Polar's workouts through the pass-through list of #877, which is live: there is no need to wait for Open Wearables' pass, and `POST /api/v1/providers/polar/users/{id}/sync` is there if needed. It archives what is new, draws it into `workouts`, and matches as above.
- It runs when the athlete asks at the end of a run.
- It also runs when the card or the detail of a done session is opened and nothing is linked to it yet.
- **Asked by the athlete** (« Chercher ma séance Polar », « Réessayer »): it runs every time, at most once every 15 seconds per athlete, to absorb a double tap; within those 15 s the page shows the last result (owner, 2026-12-21).
- **Started by opening** the card or the detail of a done session with nothing linked: at most once every 5 minutes per athlete, so that a page view does not hammer Polar.
- It waits a few seconds at most. If Polar or Open Wearables does not answer, the page shows what is already archived, and the hourly pass tries again.

*To confirm in #861: whether workouts done before the connection arrive at all (AccessLink documents only those uploaded after registration).* The list shows what has arrived, whatever the answer.

### 5. Preparing a session

**Personal bands** from the nights of the common model, per athlete and provider:

| Value | Rule |
| --- | --- |
| Nocturnal RMSSD | the mean of ln RMSSD over the last 7 nights (at least 4 of them) against the baseline: the mean and standard deviation of ln RMSSD of the 28 nights before those 7, at least 14 of them. Shown in ms (`exp` of the 7-night mean) and as a gap in % (`exp` of the difference of the means, minus 1), on a scale against the usual values: from `exp(mean − 0.5 SD)` to `exp(mean + 0.5 SD)` of ln RMSSD over the 28 nights before (owner, 2026-12-21, #908; a row of the card since #956) |
| Nocturnal heart rate | the same, on the mean heart rate, without the log; read beside the RMSSD, it does not change the suggestion |
| Sleep | last night's duration against the median of the 28 nights before; its start and end against their median times. Last night is shown among the last 7 nights as bars from bedtime to wake-up on a clock scale, with the usual window marked (#956: every night, not only a short one; #985, #986: the nights in bars, timing as context only) |

- **Active after 3 weeks** of nights (14 for the baseline, 4 of the 7), within the 2 to 4 weeks the review found; before that, one line says how many nights are still needed (« Encore 6 nuits avant tes valeurs habituelles », owner, 2026-12-22, #956); with no night at all, nothing.
- **The baseline starts again** when the provider changes (section 1), and after 14 nights in a row without data (a break, a watch left in a drawer). A new watch of the same provider does not reset it: Open Wearables' common model does not say the device reliably.
- **Suggestion**, from the rule of DeBlauw 2021 on the RMSSD, below the band only:
  - within 0.5 SD of the baseline, or above it: keep the session. **Above the band nothing is signalled**: it reads as a good sign (owner, 2026-12-21). The literature saw HRV rise in functional overreaching, which is why it is never read alone, but no advice comes from it;
  - 0.5 to 1 SD below: lighten the volume and the loads by about 25 %;
  - more than 1 SD below: active recovery, about 20 minutes easy;
  - a short night (under 85 % of the median duration, or under 6 hours): keep the strength, lighten the WOD's volume; with the RMSSD below the band, the RMSSD's suggestion wins.
- **Wording**: a help to decide, measured on the athlete, not a diagnosis; the athlete chooses. No colour of alarm, no « fatigue » or « surentraînement ».
- **Where** (owner, 2026-12-21, #908): only on « Ta séance », the start screen of the run of a planned session of today (ADR 0032), in a card « Avant ta séance ». It is not on the plan's card, on the home page or later in the run. The text of the notification does not change: it shows on a locked screen and names no more than the time (ADR 0031). There is no notification of its own, so nothing at night.
- **The card** (owner, 2026-12-22, #956, restructured by #985 and built in #986) shows whatever the nights, once the bands are active. It is always a fold (a `details`, without script): **open when something is suggested**, so that the reasons are read before choosing, and folded otherwise, a normal session or an adjustment already applied. Folded, it shows « Avant ta séance », its title saying what to do (« Séance normale », « Allège ta séance », « Passe en récup active », « Allège le WOD »; once applied, « Séance allégée », « Récup active », « WOD allégé »), the main reason in a few words (« VFC basse sur 7 nuits », « Nuit courte », « VFC et nuit dans tes valeurs ») and the watch's name. Open, the conclusion comes first, then what supports it: « Pourquoi », with one finding per measure written as a sentence (« Ta VFC est sous tes valeurs », « Ta nuit a été courte », « Ta nuit est habituelle »), an arrow down in the colour of the measure when it weighs in the conclusion and a green check when it does not, the finding that decides first (the night first on a short night with a usual HRV); under each, its figures in small, then its chart. Then, with a suggestion, « Ce que ça change », or once applied « Ce qui a changé » with « Annuler l'ajustement »; last, the method on one line. Each measure has a colour of its own, violet for sleep and plum for the RMSSD, used again on « Tendances ». Hours are written without spaces (« 7h30 », « 23h10 », « 22h »).
- **The charts** (owner, 2026-12-22, from mockup #985). The HRV gauge takes the whole width of the card, on a thicker track. The nights are the last 7 as floating bars from bedtime to wake-up on a clock scale from 22h to 10h (the wake day's letter under each bar): last night in the sleep colour, the 6 before in its soft tint, and the usual window behind them, from the median bedtime to the median wake-up of the 28 nights before (at least 14, the same nights as the usual duration; clock times counted from noon so that 23h30 and 0h30 sit together), drawn neutral with a dashed edge, a reference and not a measure, named by a legend (« Habituel : 23h20 – 6h40 »). Last night's bedtime and wake-up are written above and below its bar. A night without a duration leaves its slot empty. **The timing is context only**: it changes no suggestion, a shifted night suggests nothing (the rules above, and the studies behind them, rest on the RMSSD and the duration). Each chart has its words (`aria-label`, with the times of each night); nothing is logged (ADR 0057).
- **Nothing to adjust** (within the band, above it, no short night): the card is folded, and « Commencer » stays the one button.
- **The suggestion adjusts the session** (owner, 2026-12-21, #908):
  - The main button applies it to this session before it starts: « Alléger la séance », « Passer en récup active », or « Alléger le WOD » for a short night alone.
  - « Commencer » becomes « Commencer quand même ».
  - Once applied, the card says what was done and offers « Annuler l'ajustement », and « Commencer » is the only button. The parts show the old value struck and the new one (« 100 → 75 kg », « 5 rounds → 4 »).
  - Nothing is saved before « Commencer ». The run then follows the adjusted plan, as if the plan had been written so.
- **Adjustment rules:**
  - **Lighten:** loads and WOD volume (reps, rounds, the duration of a timed WOD) about −25 %.
  - **Active recovery:** about 20 easy minutes in place of the parts.
  - **Short night alone:** lightens the WOD only; the strength is kept.
  - **Rounding:**
    - barbell loads to 2.5 kg below;
    - other loads to the athlete's standard just below, from Profil's standards (a kettlebell of 24 kg becomes 20 kg; dumbbells too: 22.5 kg becomes 20 kg; owner, 2026-12-22, #954);
    - reps and rounds to the whole number below, never under 1;
    - a timed WOD (AMRAP, EMOM, cap) to the whole minute.
- **Values to tune.** The 7, 28, 14 and 4 nights, the 0.5 and 1 SD, the 85 % and 6 hours, the 25 % and 20 minutes, and the rounding steps are conventions, constants of the domain. They change as those of ADR 0036, recorded in a reference page of values written with the story; changing the method needs an ADR.

### 6. Trends over weeks

**A section of the home page sums them up** (owner, 2026-12-21): this week's session load against the mean of the 4 weeks before, and the gap of the nocturnal RMSSD, with a link to the page « Tendances », which holds them all. A line that has no value is left out, and so is the section when no line has one. The weeks run Monday to Sunday in the athlete's zone. The page shows:

| Shown | Rule |
| --- | --- |
| Weekly session load | the sum of the week's session loads, described against the mean of the 4 weeks before: « +40 % par rapport à ta moyenne sur 4 semaines »; no threshold, no risk, no label; says how many sessions of the week have no load |
| Weekly Edwards' TRIMP | beside it, as the cardio dose, from the linked workouts that have zones |
| Nocturnal RMSSD and heart rate | their 7-day means as gaps in %, drawn over the weekly load, so that a drop reads in its context |
| Sleep | mean duration of the week and its regularity (the spread of the bedtimes) |

### 7. Not read

Calories; sleep stages and sleep score (mislabelled in Open Wearables); Nightly Recharge and ANS charge as scores; Cardio Load and its status; Muscle Load; Running Index; the VO2max estimate; SleepWise; SpO2; continuous heart rate; daily activity. They may sit in the raw archive; no page shows them. Later perhaps, as a sign of possible illness and with weak evidence: breathing rate (already archived) and skin temperature (would need archiving) off one's baseline.

### 8. Athletes without a watch

They see no « Montre » block, no « Associer », no band, no TRIMP and no sleep line, and nothing invites them to connect a watch outside Profil's catalogue. The session duration and the session load are Chalker's own, Foster's method, which needs no heart rate (owner, 2026-12-21): they see them when the session has a duration, from a run or typed, and a rating.

### 9. Order

Everything is in M38 (owner, 2026-12-21), one minor (0050). The stories follow in this order, each screen after its mockup (CLAUDE.md):

1. **Session and association** (area `sessions`): #877; the session duration from the run; `workouts` drawn from the archive, with the matching; mockup #878 (with Polar's settings in Profil); the « Montre » block, the session load, associate and dissociate on the detail and the card; the list and « Créer une séance »; the end of a run; the heart rate sensor in Polar's settings.
2. **Preparing** (area `insights`): `nights` drawn from the archive; its mockup (#908); the bands, and the suggestion that adjusts the session on « Ta séance ».
3. **Trends** (area `insights`): one mockup for the section of the home page and the page « Tendances »; then the page « Tendances »; then the section of the home page, which links to it.

The duration from the run and the drawing of `workouts` and `nights` show nothing and need no mockup. No story changes the notifications.

## Alternatives considered

- **Show Polar's own scores** (Nightly Recharge, Cardio Load status, sleep score). Ready-made, but validated by Polar alone, Polar-only, and the load status rests on a refuted ratio.
- **Read the raw archive on each view, no drawn tables.** One table less, but every page would follow the shape of Open Wearables' answers before its 1.0.
- **Drop the raw archive once drawn.** Less health data kept, but a rule changed later could not be applied to past workouts, and nothing left out now could be added from past nights.
- **Link a workout by itself, on overlapping times.** Fewer taps, but two sessions a day, a warm-up recorded apart or a watch left running would link the wrong one silently.
- **Work out the zones from the samples and the maximum heart rate.** Works for any provider with samples, but Open Wearables drops Polar's maximum heart rate, and Chalker would need it asked or estimated.
- **Polar's Cardio Load in place of Edwards' TRIMP.** Stored by Open Wearables, but it follows session-RPE poorly in functional training (r = 0.56).
- **A notification of its own for the suggestion.** Seen earlier, but one more message, a risk at night, and health information on a locked screen.

## Consequences

- `sessions` gains two nullable columns; nothing is converted: older sessions have no duration and no load until corrected.
- The run sends its end time with the session; the outbox keeps it.
- `workouts` and `nights` need a stub of Open Wearables' answers in the tests, and isolation tests (0005). The reset deletes them explicitly.
- Polar's pass-through details exist only for workouts archived within Polar's 30 days, from #877 on: workouts before it show without graph, zones or source.
- A Garmin or Suunto connection later brings workouts and nights without new pages; only the Polar part stays Polar's.
- If Open Wearables is given up, what was drawn stays; the archive keeps its `jsonb` as received.
- `data-model.md`, `features.md` and the reference page of values follow with each story.

## To be decided by the owner, by accepting this ADR

1. Generic first, Polar apart; a baseline never mixes two providers (agreed 2026-12-21).
2. The raw archive (`wearable_records`) is kept; Chalker draws `workouts` (heart rate every 5 s) and `nights` into its own tables; all of it stays after « Déconnecter », the reset deletes it.
3. A session has a duration, from the run, the watch or typed; the session load is rating × duration, for every athlete with a duration and a rating (2026-12-21; amends 0037). The rating is used as given, 1 to 10 (2026-12-21).
4. A workout is proposed and confirmed, one session per workout and one workout per session (2026-12-21); « Dissocier » deletes nothing; the heart rate sensor can be set in Polar's settings in Profil (2026-12-21).
5. The bands, the suggestion and their conventions, nothing signalled above the band (2026-12-21); the notification unchanged.
6. A section of the home page sums up the trends (this week's load, the gap of the RMSSD) and links to the page « Tendances » (2026-12-21).
7. The list of section 7 is not read.
8. Everything in M38, in the order of section 9 (2026-12-21).
9. A check at once on demand: « Chercher ma séance Polar » at the end of a run, after syncing the watch, and on opening an unlinked done session. Asked by the athlete, it runs every time, at most once every 15 s per athlete; started by opening a page, at most once every 5 minutes per athlete; it waits a few seconds at most and never blocks the save (2026-12-21).
10. Time per zone: a histogram on the detail, a stacked bar on the card, in Polar's zone colours with labels (2026-12-21).
11. A done session's detail has the sections « Contenu », « Effort » and « Corps », with a sticky anchor bar on every done session. « Effort » holds the RPE (or « RPE non noté »), the load and its calculation, and, with a watch app connected, the offer to link a workout or its block. « Corps » is left out when there is no muscle map (2026-12-21).
12. Preparing a session, from mockup #908 (2026-12-21). The suggestion shows only on « Ta séance », and its button adjusts the session before it starts (« Commencer quand même », « Annuler l'ajustement »), with the adjustment and rounding rules of section 5. The nocturnal RMSSD is shown in ms and in %, on a gauge against the usual values. A short night is shown in hours. There is no card when there is nothing to adjust.
13. The card « Avant ta séance », from mockup #956 (2026-12-22): it shows whatever the nights once the bands are active, with what to do as its title, one row per measure in a colour of its own (violet for sleep, plum for the RMSSD), folded to « Séance normale » when there is nothing to adjust; before 3 weeks, a line says how many nights are still needed. It replaces the « no card » of item 12.
