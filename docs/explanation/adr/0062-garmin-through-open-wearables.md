# 0062. Garmin enters Chalker as another watch: pushed to Open Wearables, read from its common model, named wherever it shows

- Status: accepted by the owner on 2026-12-22, by merging its pull request; amended the same day by the owner (#949): the screens are the same for every watch (section 6); amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-22
- Issues: #946, for #947, #948, #949, #950 and #951 (epic #952)
- Amends: [0058](0058-withings-through-open-wearables.md) (a provider that pushes its data to a public webhook); [0061](0061-polar-data-in-chalker.md) (sections 2 to 5: Garmin's zones come from the common model, two watches at once, no 6-hour limit for Garmin, the source named)
- Builds on: [0005](0005-per-athlete-isolation.md), [0057](0057-body-measurements.md), [0058](0058-withings-through-open-wearables.md), [0061](0061-polar-data-in-chalker.md)

## Context

The owner wants athletes with a Garmin watch to connect it as a Polar one, on Garmin's consent page, with no key to copy (2026-12-22). Garmin has granted access to its Connect Developer Program, Starter tier, Health and Activity APIs (#945). ADR 0061 already decides what a watch's data does in Chalker, for any provider. This ADR decides only what differs for Garmin.

**What the studies say** ([Garmin indicators](../../reference/garmin-indicators.md), French). No Garmin indicator was found validated for CrossFit, and Garmin's own scores have no independent validation found against performance or recovery. The useful values are the same as Polar's. Two differences matter here: Garmin overestimates sleep, by 28 to 47 minutes in five studies of adults; and its RMSSD covers the whole night, Polar's about the first four hours of sleep.

**What Open Wearables does with Garmin**, read in the code of 0.11.0 and not tried with a real watch:

- Garmin **pushes** the data to a public webhook. Nothing can be asked from it on the Starter tier, neither the past nor a missed value.
- A workout has its type, start, duration, mean and maximum heart rate and distance in the common model. Its time per zone is there too (`hr_zones`), drawn from the FIT file, which arrives separately and may come later.
- The heart rate during a workout is only kept with `INGEST_WORKOUT_SAMPLES`, a setting for every provider that also keeps the GPS positions. RR intervals are not read.
- A night has its start, end and duration, and series of RMSSD and heart rate. `NightDrawing` already reads those series.
- A workout sent again is ignored: a correction made at Garmin does not arrive.
- In 0.11.0 the webhook trusts a client ID that is public. A secret token in its address was merged later ([#2064](https://github.com/the-momentum/open-wearables/pull/2064)), and is in no release yet.

**What Garmin asks for** ([API brand guidelines](https://developer.garmin.com/brand-guidelines/api-brand-guidelines/), version of 2025-06-30): its data is always shown with « Garmin [device model] », or « Garmin » when the model is unknown, next to the title of the view, never in a footnote, a tooltip or something to unfold. A figure worked out from its data names Garmin as a source. Not doing so can end the access.

## Decision

### 1. What is read

**The same values as for Polar, and nothing else**: workouts, their time per zone, nights with their duration, RMSSD and mean heart rate.

Not read: stress, Body Battery, sleep score and stages, Garmin's resting heart rate (the lowest 30 minutes of the day, not a night's mean), VO2max, fitness age, calories, SpO2, breathing rate, skin temperature, steps, menstrual cycle. **At Garmin, only the data types needed are enabled** (activities, activity details, activity files, sleep, HRV, and the daily summary, which carries the heart rate of the night), with Deregistrations and User Permissions. What is not enabled is never received.

### 2. How it is read

**The hourly pass reads Garmin from Open Wearables' common model** (`/events/workouts` with its zones, the sleep sessions and the series), never from Garmin and never through the pass-through.

- **Archived raw** in `wearable_records` with provider `garmin`, then drawn into `workouts` and `nights`, as 0061 section 2. No GPS position is kept in Chalker, and `INGEST_WORKOUT_SAMPLES` stays off.
- **A workout is read again during its first 3 days**, as the nights are, since its zones can come after it. Drawing it again keeps its link to a session, or the proposal that was dismissed.
- **The device model is kept** (`workouts.device`, null when unknown), because it must be shown. Open Wearables gives none for a night.
- **After « Déconnecter Garmin »**, Open Wearables withdraws the access at Garmin and deletes its data; what Chalker received stays. « Réinitialiser mon compte » deletes it, as for Polar.
- **Nothing from before the connection arrives**, and what Garmin could not deliver is lost once it stops trying again. The connection page says the first; #947 watches for the second.

### 3. A session with a Garmin workout

- **Zones and « dose cardio »** show when the five zones are certain. Open Wearables numbers Garmin's from 0, and the first one seems to be the time below zone 1. *To confirm on a real workout in #951, by their limits.* Until then the mapping is written defensively: any other shape than the one expected gives no zones, rather than shifted ones (#935). Time below zone 1 counts nowhere.
- **No heart rate graph.** The block shows without it, with no empty place.
- **The sensor is chosen by the athlete** in Garmin's settings in Profil, with the same three choices for every watch (#949): « Automatique », « Ceinture cardio », « Poignet ». « Automatique » names the sensor when the watch's data tells it, as Polar's RR intervals do. Nothing tells it for Garmin, so the source stays unknown until the athlete chooses. The wrist hides the maximum and shows « peu fiable en force et en WOD », as in 0061.
- **« Chercher ma séance Garmin »** stays, after « Synchronise ta montre avec Garmin Connect ». It reads again what Open Wearables received, with the limits of 0061 (15 seconds, 5 minutes). It cannot hurry Garmin, and « Pas encore là » says that it can take a few minutes.

### 4. Preparing a session

- **The bands, their activation and their suggestion are those of 0061**, on Garmin's nights alone.
- **For Garmin, a short night is only one under 85 % of the usual duration.** The 6-hour limit does not apply: with the overestimate, it would miss real short nights. No fixed correction is taken off, since one person's error can pass 80 minutes.

### 5. Two watches connected

- **Workouts.** The two records of one session are both archived. One is proposed; at the same distance from the session's start, the one with its zones first. Once one is linked, the other is not proposed to another session it overlaps less, and stays in the list, where it can be chosen instead.
- **Nights.** When both watches gave the last night, the bands follow the one with more nights in the current baseline, not the first by name as today. Wearing a new watch beside the old one therefore resets nothing; stopping the old one does, as 0061 says.
- **Texts name the watch the data comes from**, and « Chercher ma séance » reads both.

### 6. One screen for every watch, which names its source

**A screen does not change with the brand** (owner, 2026-12-22, #949): same places, same components, same wording. Only what comes from the watch differs.

- **The source is a line of the template**: the brand, then the model when it is known, as text. « Polar », « Garmin Forerunner 265 », « Garmin ». Garmin requires it, so every watch has it.
- **Where**: under the title of the linked session, of its card, of « Avant ta séance » (folded card included), of « Tendances » and of its home section; beside the title of each card of « Tendances »; on the proposal and each line of the list. It is not repeated beside the figures: Garmin's rules accept one mention for a view.
- **With two watches**, a card names the one or ones its data comes from.
- **What has no data is left out, whatever the brand**: the heart rate graph without samples, the zones when they are not certain, the model when it is unknown. The graph is the one block a Garmin session never has.
- **What a brand needs to say** (a refused permission, nothing from before the connection) takes a place every watch's page has.
- **The rules behind the figures** may differ by watch, as the 6-hour limit does (section 4); the card that shows them does not.

No Garmin logo, which has rules of its own. Each app's tile keeps its own name and icon, unaltered: « Garmin Connect » in full.

### 7. Connecting

As Polar (0058), with the same Open Wearables user: own column (`athletes.garmin_connected_at`), own consent cookie, own `form-action` origins, the return through Chalker.

- **A refused permission is said.** Garmin lets the athlete refuse activities or health data one by one, then or later. Open Wearables keeps what was granted: Profil says which of the two does not arrive.
- **One switch opens Garmin to everyone** (`Chalker__Wearables__GarminEnabled`, off by default). Off, the tile stays « Bientôt » and Garmin's addresses answer 404. It is turned on once #947 is done and « Confidentialité » describes Garmin. No list of testers: Chalker is a private app between friends, and the first of them with a Garmin is the trial (#951).

### 8. The webhook

**It is not opened before Open Wearables checks the secret token of its address**, with `GARMIN_ACCEPT_WEBHOOKS_WITHOUT_TOKEN=false`. Only `POST` on that path is routed. The address is a secret: never in an issue, a commit or a log excerpt.

**An official release is waited for.** If none has come when #948 is ready to ship, the owner decides whether to pin one of the project's nightly images by its digest, after a dump and a trial of its migrations on a copy of the database.

## Alternatives considered

- **Garmin's Personal API.** No webhook and no approval, but each athlete would create, copy and renew a key: refused by the owner (2026-12-22).
- **Chalker receives the webhook itself.** It would not wait for a release, but would build again the consent, the tokens and the FIT reading that Open Wearables does, against 0058.
- **A secret address translated by the gateway, on 0.11.0.** The secret would be in the public `homelab-kubernetes-apps`.
- **Keep the heart rate samples for the graph.** The setting also stores GPS positions, for every provider. To look at again if Open Wearables separates them.
- **Show Body Battery or Training Readiness**, which Garmin users know. Not validated; the second is not in Open Wearables.
- **Infer the wrist when nothing is said.** Most often right, but wrong for those who wear a strap, and it would hide a correct maximum.
- **One baseline for both watches.** Their RMSSD do not cover the same part of the night: changing watch would look like a change of form.

## Consequences

- The provider constraints of `wearable_records`, `workouts` and `nights` accept `garmin`; `workouts` gains `device`; `athletes` gains `garmin_connected_at` and `garmin_sensor`.
- The hourly pass and the check at once stop being Polar's alone; what is Polar's (pass-through, Nightly Recharge) stays apart. This is most of #950, to split before it starts.
- `WearableApp`, `ConnectedWatch` and the texts « … Polar » handle several watches.
- The source line, « Automatique » and the common wording change the Polar screens already delivered: #950 does it for both brands at once.
- The page `/privacy` (#944), `features.md`, `data-model.md`, `configuration.md` and `session-preparation.md` follow with the stories.
- **Not known before a real watch**: the zones, the delays, whether the FIT file arrives on the Starter tier, and the heart rate of the night. If one is missing, its figures do not show; nothing else depends on it.
- **Not read here**: Garmin's licence agreement, which binds the owner; a rule in it on health data, retention or AI would amend this ADR.

## To be decided by the owner, by accepting this ADR

1. The same values as for Polar, none of Garmin's scores, and only the needed data types enabled at Garmin.
2. No heart rate graph for Garmin, so that no GPS position is kept.
3. The sensor is chosen by the athlete, unknown otherwise.
4. For Garmin, a short night is under 85 % of the usual one, without the 6-hour limit.
5. With two watches, the bands follow the one with the longer baseline; one workout is linked, the other stays in the list.
6. One screen for every watch, which names its source beside the titles: « Polar », « Garmin [model] » (amended on 2026-12-22, #949; the first version changed the screens for Garmin only).
7. One switch opens Garmin to everyone; no list of testers.
8. An official release of Open Wearables is waited for before the webhook opens.
