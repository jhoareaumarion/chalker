# Features

What Chalker does today, screen by screen, with the rules that shape each feature and the decision behind it. The interface is French; this page names its screens and controls in French, as the athlete sees them.

Status: as built on 2026-12-13. Keep this page in step with the code: a pull request that adds, changes or removes a feature updates it.

## Access

| Feature | Rules | Decision |
| --- | --- | --- |
| Sign-in | Through Keycloak (OIDC). Only members of the required group get in; anyone else sees "accès refusé". A sign-in lasts `Chalker__Auth__SessionLifetime`. | [0004](../explanation/adr/0004-oidc-server-side-session-and-group-gate.md) |
| Isolation | An athlete sees only their own sessions, records and profile. Another athlete's page answers 404. The movement catalogue is shared. | [0005](../explanation/adr/0005-per-athlete-isolation.md) |
| Language | French only, fixed culture `fr-FR`, one time zone for everyone (`Chalker__TimeZone`). | [0009](../explanation/adr/0009-french-only-ui-and-fixed-locale.md) |

## Home (`/`)

The date and a welcome line, then one section per area. Between them, when the seed has completed movements the athlete added (#429), an information message names them, « Ton mouvement « X » est maintenant complet : il compte dans tes cartes musculaires. » (one message for all of them), with « J'ai vu », which hides it for good. With notifications on, each such movement also sends one notification to its author's devices, which names no movement and opens the home page. Only the author is told; no other athlete learns who added a movement (#430, an exception to #27 decided by the owner on 2026-12-15). Skills is the first, then the muscle review; sections for PRs and sessions are to follow.

| Feature | What it shows | Decision |
| --- | --- | --- |
| Skills | The achieved count out of the total, then one tile per skillset, on one line swiped sideways on a phone, with "<" and ">" to step one tile (#335), three to a row from 50rem. A tile shows the skillset's ring (achieved out of its total), "Ton niveau" (the achieved skills that no other achieved skill follows: the top of each branch; "Pas encore" if none) and "À travailler" (the started skills first, with their best set, then the available ones; "Famille complète" if none). The count and "Ton niveau" are of full unlocks; the ring also shows the started share, and opens the skillset's tree (#176). | [0007](../explanation/adr/0007-catalogues-and-derived-state.md) |
| Muscle review | The tile "Bilan musculaire", styled like a skillset tile, with a button "Voir le détail" and the word "Provisoire" beside the title under 21 days of history; both open the detail view. It shows a blue body map of the muscles to strengthen first and names them under "Priorité haute", "Priorité moyenne" and "Priorité faible", with a note that it is a suggestion, not a measure. The priority of a muscle is `max(0, 1 − weekly volume / 10) × max(0, 1 − fatigue / "Élevée" fatigue)`, high from 0.6, medium from 0.3, low from 0.1. With none, "Rien à signaler."; without a done session, a sentence that says to record one (#386, #388). | [0039](../explanation/adr/0039-muscle-review.md) |

## Muscle review (`/muscles`)

"Bilan musculaire", reached from the home tile, with a way back to the home page. Both maps follow a sentence that says the home tile combines them. It reads only my own sessions ([0005](../explanation/adr/0005-per-athlete-isolation.md)) and stores nothing.

| Feature | What it shows | Decision |
| --- | --- | --- |
| Volume | "Volume d'entraînement", above the fatigue: a blue-green body map and the muscles "Élevé" (a weekly score of 10 or more), "Moyen" (5 to under 10) and "Faible" (under 5), then "Aucun" for those not worked. A muscle's volume is its session scores of today and the 20 days before, per week of history: the days since the first done session, today included, no less than 7 and no more than 21, over 7. Each session is scored with the records as of its date. Planned sessions, warm-up work and Free-form parts count nothing. Under 21 days of history it says "Provisoire" and over how many days; without a done session, one sentence says to record one (#387). | [0039](../explanation/adr/0039-muscle-review.md), [research](muscle-volume.md) |
| Estimated fatigue | "Fatigue estimée": a body map and the muscles "Élevée", "Modérée" or "Légère", from the done sessions of today and the 6 days before, each counting half as much every 1.5 days. Planned sessions, warm-up work and Free-form parts count nothing. "Élevée" from a score of 10, "Modérée" from 5, "Légère" from 2 (#391). Without a fatigued muscle, one sentence and no map (#374, moved here from the home page by #386). | [0036](../explanation/adr/0036-estimated-muscle-fatigue.md) |
| By muscle | "Par muscle": one folded section per muscle of the map, with the number of sessions, in the order of the map. Each lists the done sessions of the last 21 days that worked the muscle, most recent first, each a link to the session's page, with only the movements that gave it a score, the one that gave most first, marked "principal" or "secondaire" by the catalogue. A muscle no session worked says so. The movements add up to the scores of the volume and the fatigue. A first version, without a mockup (#400). | [0039](../explanation/adr/0039-muscle-review.md) |

## Sessions (`/sessions`)

### List

- Newest first, 20 at a time, with "the next 20" adding to the list.
- Each session is a card that opens and closes. Its title is the type and duration or cap of each part, joined with "+". Closed, each part has its title and score, then one tile per movement: the figure of the movement (the neutral one for a movement an athlete added), its name and its sets or reps; the score of a Strength part is left out, its sets already give the loads (#402). Tiles that do not fit scroll sideways, with "<" and ">" beside them to step one tile, as on the home page (#450). A lift with a 1RM on the date of the session has the effort pill of its heaviest set under its tile, as the open card has one for each set. The figures are written once in the page and used by reference; the script adds those of the older sessions it loads. Open, each movement has its figure before its name.
- The "⋯" menu of the card holds "Modifier", "Refaire un autre jour" and "Supprimer"; a plan whose day has come has "Valider" on the card in place of "Modifier". The card keeps the action of the moment: run or validate a plan, rate the effort of a session just done.
- "Modifier" opens the session on its own page (`/sessions/{id}/edit`), with "Précédent" back to the list at that session ([0030](../explanation/adr/0030-sessions-calendar-and-edit-page.md)).
- "Refaire un autre jour" opens a new session (`/sessions/new?from={id}`) with the parts of that one, without their result or the notes, and nothing is saved until it is confirmed. Without an AMRAP, For Time or EMOM part it is dated the next day at the same time, so that it saves as a plan; a plan holds no such part, so with one it starts now.
- Older sessions load as the end of the list comes near; "Afficher les 20 suivantes" is the way without script.
- Each day heads its sessions as a separator, today marked "Aujourd'hui". Planned sessions of later dates sit above today; the list opens at today.

### Calendar

- A week strip stays above the list and unfolds into a month (#211). The day of the card in view is marked and the strip follows the scroll; choosing a day with a session scrolls the list to it, loading older sessions if needed.
- A day shows one dot per session, 4 at most: filled when done, hollow when planned. Today is outlined.
- In the week strip, a day with a single session names its type: WOD (AMRAP, For Time or EMOM), FORCE or RENFO, the first of these it holds; a free-form one has no name.
- A period shows how many sessions were done in it.

### Start from a photo of the whiteboard

When `Chalker__PhotoReading__*` is set (ADR [0041](../explanation/adr/0041-whiteboard-photo-reading.md)), "Nouvelle séance" opens a sheet with three rows: take the board in photo, choose a photo, enter by hand (the last is the link the button holds without the script). A photo row sends the photo as soon as it is chosen; offline the two photo rows are unavailable. The answer is the ordinary new-session form: dated by the photo's EXIF date (today when it has none or it is in the future), one part per block read, of the type read (AMRAP, For Time, EMOM, Strength, Renfo, else Free-form) with the parameters the board gives when they fit the rules of the part (AMRAP duration, For Time cap, EMOM interval and count; an out-of-range value is left empty), and the text of the board in its description, including any prescriptions (a Strength part, which has no description, keeps it in its note and, when long, in the session notes). The movements listed in an AMRAP, For Time, EMOM or Renfo block become movement lines (at most 15), linked to the catalogue by their name or by another name listed in `seed/movement-aliases.json` (French and English names; the owner extends the file, there is no screen for it), with a plural accepted. The name is first reduced to the movement alone (#489): the model is asked for it without "Max", quantity, load, implement count or side (`max`, `unit`, `side` are apart), and the server removes what is left with the rules of `seed/board-name-rules.json` (leading words, quantities and loads, a trailing part in parentheses); a name still unknown is offered as cleaned, and a movement read as "max" gets no reps ([how to amend the filter](../how-to/amend-the-board-name-filter.md)). The reps of each set are read (21-15-9 is three sets) and, on a movement loaded in kg, a load when the board gives one single load. A movement the catalogue does not know is flagged "inconnu" above the lines: the athlete creates it (it joins the catalogue for everyone, as the picker's "new movement" does) or replaces it with a catalogue movement, and the session cannot be saved while one is left. My result is taken from the entry of the board that carries my first name, the `given_name` Keycloak gives (case and accents ignored), sent to the reading with the photo: AMRAP rounds and extra reps, For Time time (or the reps at the cap), EMOM result, and the load written next to it, which fills the loads of the matching lines (and the AMRAP load). The load of a line is only ever that one: none written, none filled, and no load of the board is chosen. A first name that is not found, found twice or not readable leaves the score empty; other athletes' scores are never asked for. Abbreviations are other names in `seed/movement-aliases.json` too (`T2B`, `TTB`, `DU`, `SU`, `single`, `HSPU`); adding one is a change of that file, not of the reading. An abbreviation with several meanings (`PU`: pull-up or push-up) lists them with the words of the workout that point to each; when exactly one meaning has such a word in the block, it is chosen, otherwise the line is flagged unknown, the possible movements are offered first ("Peut-être"), and the session cannot be saved. An adaptation written next to my score ("box pull-up" for "pull-up") replaces the movement of the line. Nothing is saved until the athlete saves; the photo is read in memory and never kept. When the reading fails, a message appears above the empty form. Each athlete may read ten photos an hour.

### Planned Renfo

- A planned Renfo is named « Renfo » followed by the skillsets of the skills chosen for it, in tree order (« Renfo Tirage + Inversion »), in place of the titles of its Renfo parts: in the session list, the delete confirmation and the entries waiting to be sent. Parts of another type follow the name. The name stays when the plan is edited and once done. A session with no kept choice is named by its parts (#306).
- "Prévoir un renfo", on `/skills` and beside the Skills heading of the home page, asks for 1 or 2 skillsets, then 1 or 2 skills in each, among those started (#15) or whose prerequisites are all achieved, the started ones first. Locked skills are not shown; achieved ones only after ticking "Afficher aussi les skills acquis", so a skillset fully achieved can be chosen too (#204, #297). Air squat is never offered: a loaded session does not help it (`noRenfo`, #353). A skillset with no skill to offer is not shown: the legs, until Air squat is achieved or Pistol squat started.
- Each chosen skill has a type, base, strength or transfer, which Chalker proposes from the progress on the skill and which is never stored (#355, [0035](../explanation/adr/0035-types-of-renfo.md)): strength for a skill with no rep done yet, or started with a goal of 5 or fewer, when one of its movements can take strength; base for an achieved skill, for Single-under, Double-under and Triple-under, and otherwise. The proposal shows the type and sets of each skill above it, with a link to « Type de travail » (`/sessions/plan/types`), where the athlete chooses base or strength; strength cannot be chosen when no movement of the skill can be loaded heavy, and a sentence then names the PR to record. The choice travels in the address as `type[<skill>]`; changing it makes the proposal again (#356).
- A movement takes a prescription from its skill's type: base is 4 times 12 reps (target 12 to 15) at about 65 % of the 1RM with a 1:30 rest; strength is 5 times 5 reps (target 3 to 6) at 85 % with a 2:30 rest. A movement of a skill in strength takes strength when a known or estimated 1RM gives it a load, unless it is an isolation movement (Bicep curl, Wrist curl...), a held one, or a dumbbell or kettlebell one whose load would be over the heaviest standard bell: those stay in base. A movement that builds towards two chosen skills, one in strength, is proposed once, in strength.
- The proposal (`/sessions/plan`) fills the session form: a warm-up of the muscles it works (#220), then at most 6 movements that build towards the skills, one at most of a family of variants (Bench press or DB Bench press, not both: for a skill in base the first of its list, for a skill in strength the first that can take strength, so Pendlay row rather than DB Row when the dumbbell would be too light; for two skills the variant of the one in strength, else of the first; #351, #355), in supersets of two movements of the same prescription or alone, the strength parts first, then the power parts, then the base parts; a held movement keeps 30 s (30 to 45); Farmer carry, Overhead hold and Front rack hold are proposed with a load from a 1RM, which their line holds in place of the time (#358). The run times such a hold for up to 45 s and notes how long it was held, beeping at 30 s; done from a plan before, the load steps up when every set reached 45 s and down when one fell under 30 s. Barbell loads are in steps of 5 kg; dumbbells and kettlebells are estimated from a barbell lift, at the closest standard weight. Each part starts with the name of its prescription (« Force · 3 à 6 reps… », « Superset A · Base · 12 à 15 reps… »). The length counts each part with its own sets and rest (a set of strength or power is counted 30 s, one of base 45 s): an hour at most, except that three strength movements alone in their parts keep their sets and may take a minute more. A power movement (Hang power clean, Hang power snatch, Push jerk) is alone in its part, before the others: 5 times 3 reps at 65 % of the 1RM with a 2:00 rest, and its part says « 3 reps rapides, loin de l'échec. » (#354, [0035](../explanation/adr/0035-types-of-renfo.md)). Each movement of a proposed part, warm-up and rest left out, has "Modifier" (the picker) and a die button (#252, #261): first the other variants of the family of the movement it replaces, then a movement whose family is not in the session, from those the chosen skills depend on, else from those of any skill that share a principal muscle; the die is disabled when there is none. Either gives the line the reps or hold time and the load the proposal would; a movement alone in its part also gives the part its sets, its rest and its target when they differ (a power movement in place of another, or the reverse), and in a superset the die only offers movements of the prescription of the part. A movement that no chosen skill lists takes the type of the one it replaces. Everything can be changed before saving ([0029](../explanation/adr/0029-planned-sessions-and-proposed-renfo.md)).
- The proposal is made for a place (#313, #314, [0034](../explanation/adr/0034-training-places.md)): the last step of the Renfo choice asks for the area (Chez moi, CrossFit MVP · Floor or Mezzanine, from `seed/places.json`), kept in the address (`area=`) and in `sessions.area_key`, and shown on the session card. The proposal, a movement drawn again and the warm-up only hold movements the area allows; on the mezzanine a barbell movement whose proposed load is over 60 kg is left out, not lightened. A skill none of whose normal movements can be done there takes its `"fallback": true` movements of `supportedBy`, in order; a fallback never completes a short session. When nothing can be done, the page says so and shows no form. An address without `area`, and a session saved before, are not filtered. Known gap: `strict-chest-to-bar-pull-up`, `ring-handstand-push-up`, `rope-pull-to-stand`, `rope-foot-lock`, `pegboard`, `box-step-up`, `box-jump` and `box-jump-over` are not in the approved fallback list and have nothing to do at home yet.
- Transfer (#361) is proposed for a skill with a first rep or in progress, and can be chosen for any skill but those of the cardio skillset. The proposal then opens, right after the warm-up, with a part of its own: the skill itself when a rep is done (half of the best amount, 5 sets, 2 minutes of rest; 1 minute for the rope skills), else its first regression with the prescription of its kind (a negative, a short hold, an easier version, a drill), the instruction of the regression in the note of the part. One or two loaded movements of the skill follow, as in strength, and none without a 1RM. The die on that part offers the other regressions of the skill. « Type de travail » shows three tiles, the third with the figure of the skillset on the barbell of strength.
- The load of a movement done from a plan before follows what was lifted, judged against the target it was planned with: 12 to 15 reps in base, 3 to 6 in strength (every set at the top: a step up; a set short of the bottom: a step down). A movement done in strength then proposed in base, or the reverse, starts again from its 1RM. A power movement stays at 65 % of its 1RM (#323, #357; [Loads of a proposed Renfo](renfo-loads.md)).
- A planned session is dated today or later, has no AMRAP, For Time or EMOM part, and shows "Planifiée", no score and no muscle map. From its date on, "Modifier" reads "Valider", and saving makes it done, unless the date and time are still to come.
- "Nouvelle séance" with a date and time to come plans the session (#257); with an AMRAP, For Time or EMOM part it is refused. A done session cannot be moved to the future.
- With notifications on, each device is reminded an hour before the time of a plan (the notification opens its card), and an hour after it to complete it (it opens the page that validates it). The text under each title is one of a dozen, drawn at random. A done or deleted session reminds nobody ([0031](../explanation/adr/0031-planned-session-reminders.md)).
- From its day, a planned session offers "Faire la séance" (`/sessions/{id}/run`): the parts as a row of chevrons with their state, one set at a time with the next step under it, rests that start by themselves and efforts started on a tap. Under the main button, which keeps the action of the step, one row holds the previous set (over the rest), pause (always there; it stops a running timer), "+ 15 s" and skip; on a phone the bar stays at the bottom edge. Yellow moves forward, blue acts on the timer, orange skips. « Passer le repos » jumps to the countdown of the rest, pressed again to its end. The rest shows its countdown alone. The last set of a part leads to the next part, and the last one to the recap. A part done several times shows a bubble a round, filled as its sets are done, in the colour of the skillset each movement works towards among the skills the Renfo was proposed for (#298). Progress is kept on the phone ([0032](../explanation/adr/0032-run-a-planned-session.md)). Once the run is begun, « Quitter » asks « Quitter sans enregistrer ? »: confirmed, the progress is dropped and the session stays planned. Without JavaScript the page lists the steps. Reps and load are corrected with − and +; « Valider » saves a done session holding only what was done, dated when the run started (#266). A plan done as written keeps its structure. Timers beep twice at 10 s, once each second of the countdown and higher and longer at the start; before an effort the athlete starts, a get-ready countdown of 3 or 5 s, chosen and heard in the profile (#267). Under the parts a gauge shows the planned time covered over the planned total ("mm:ss/mm:ss") and « Fin prévue à HH:mm »; a set is planned at 45 s, a working part adds a minute to set up, and the warm-up counts its ten minutes (#268). Before a Renfo, « Matériel » lists what to gather, warm-up included, each item once: dumbbells and kettlebells by weight with their number, the barbell, and box, rings, pull-up bar, bands and wall (#295). They are tiles: the bar has its own (« 1 × Barre 20 kg »), with « Changer de barre » to take a bar of 10, 15 or 20 kg for this run instead of the one of the profile; the plates to take out, on their tiles, and the plates of each set and of the rest screen follow that bar. The choice is kept on the phone with the progress of the run and changes nothing in the profile; without the script the list is that of the profile's bar (#340). A plan due today is kept on the phone with the other pages, so it can be run without network; validated then, it waits in the outbox and is sent when the app is open again, and a notification says it is synchronised (#269).
- Without a network, a new session is written from the page kept on the phone, dated with the current time in the athlete's zone, with a movement the catalogue lacks if need be; it waits in the sessions list, marked as not sent, and is sent once the server answers. What is typed there is kept on the phone until saved, network or not ([0025](../explanation/adr/0025-offline-mode.md)).
- Without a network, sessions of the last 3 months, records and skill achievements are also corrected and deleted. A change made from an older state of an entry overwrites nothing, online or offline: both are shown and the athlete chooses ([0025](../explanation/adr/0025-offline-mode.md)).

### A session

- A date and a time of day ([0018](../explanation/adr/0018-session-time-of-day.md)), optional notes, and 1 to 10 parts in the athlete's order. Parts can be added, moved up or down, removed and changed in type. Everything is one form.
- A part can be done several times, 1 to 10 ("2× AMRAP 12′"); a Libre part is always done once (#101).

### Part types

| Type (French label) | Fields | Score |
| --- | --- | --- |
| Libre | Free text | none |
| AMRAP | Duration, movement lines or text, optional load | rounds + reps |
| For Time | Optional time cap, movement lines or text, optional load | time, or reps at the cap |
| EMOM | Interval length and count, movement lines or text, optional load | intervals held, out of the total |
| Force | One or more lifts, 1 to 20 sets of reps and load, a required cap (0:01 to 120:00), a note | the heaviest load of each lift |
| Renfo | Movement lines | none |
| Effort of a session | A done session can be rated from 1 to 10, with a coloured button and a sentence for each value: at the end of a run, in the session form, or from the card of a session of today or yesterday ("Noter l'effort"). A rated card shows "RPE 6 · Assez difficile". Optional; it counts in no other figure yet (#391). | [0037](../explanation/adr/0037-session-rpe.md) |

Force parts: [0017](../explanation/adr/0017-force-part-several-lifts-and-a-cap.md). Parts in one table: [0006](../explanation/adr/0006-session-parts-in-one-table.md).

### Movement lines (AMRAP, For Time, EMOM, Renfo)

- Up to 15 lines per part, each a catalogue movement ([0015](../explanation/adr/0015-structured-movement-lines.md)).
- A line holds 1 to 20 sets, each with its reps and its own value ([0019](../explanation/adr/0019-sets-on-movement-lines.md)). Units: kg, cal, cal/h, m, cm, s, min.
- Dumbbell and kettlebell loads can be a pair ("×2").
- Box, dumbbell and kettlebell values are offered as standard choices, starting from the athlete's defaults ([0016](../explanation/adr/0016-movement-implements-and-standard-values.md)).
- A rest line holds a duration only.
- A movement missing from the catalogue can be added from the picker; it is shared with every athlete and usable at once, without muscles. When a bug report token is set, the operator is asked for its data through a `data-request` issue in the feedback repository, which names the movement and nobody else (#418, [0024](../explanation/adr/0024-bug-reports-as-github-issues.md)). The athlete is never blocked by it.
- The same movement can be on several lines: ticked again in the picker, or with "Dupliquer" in the line menu, which copies the line just below it with its sets, reps, loads, rest and warm-up marks. The copy is a line of its own; changing one leaves the other as it was (#470).
- The movement of a line can be replaced. Sets, reps, loads and warm-up marks stay; a rest has only its duration, and a line with no value typed takes the new movement's unit.

### Session card

- A session has no page of its own: it is read on its card in the list, and saving it leads there.
- Open, the card holds the session notes, then each part (title, EMOM intervals, workout text, movement lines, score, note), then the muscle map of the session (below).

### Effort against the 1RM

- Next to each lift of a Force part, and on each movement line of a lift with reps and a kg load, the athlete's 1RM on the session's date: "1RM 140 kg", or "1RM ≈ 121 kg (3RM)" when estimated.
- Each set group shows a pill: the percentage of the 1RM, filled, and coloured by effort zone.
  - Green: 2 or more reps in reserve.
  - Yellow: near the predicted maximum.
  - Red: 2 or more reps beyond it, or a load above the 1RM.
- No record, no 1RM and no pill.
- 1RM estimate: [0020](../explanation/adr/0020-muscle-load-by-hard-sets-and-one-rep-max.md), part A. Zones: [0021](../explanation/adr/0021-effort-zones-of-a-set.md).

### Muscle map

- One map per session, on each card of the list: muscles at "principaux", "secondaires" or "en soutien".
- Derived from the hard sets against fixed thresholds, never stored ([0020](../explanation/adr/0020-muscle-load-by-hard-sets-and-one-rep-max.md), part B).
- A light session can show no map.

### Warm-up

- A Strength or Renfo part, or one of its sets, can be marked as warm-up: it then counts nothing in the map. AMRAP, For Time and EMOM parts have no warm-up mark and count in full.
- On by default, behind `Chalker__Features__Warmup` ([0028](../explanation/adr/0028-warm-up-for-strength-and-renfo.md)). See [Turn a feature on or off](../how-to/turn-a-feature-on-or-off.md).

### Deferred

Pasting a workout as text to get its parts proposed ([0008](../explanation/adr/0008-workout-text-parsing.md)).

## Lifts (`/lifts`)

| Feature | Rules | Decision |
| --- | --- | --- |
| Catalogue | Every lift, alphabetically, filtered by part of the name. Seeded lifts come from `seed/movements.json`. | [0007](../explanation/adr/0007-catalogues-and-derived-state.md), [0013](../explanation/adr/0013-one-movement-catalogue.md) |
| Add a lift | Shared with the whole group. A duplicate name is refused and the existing lift offered. The author is kept for the operator, never shown. The operator is asked for its data through a `data-request` issue, as for a movement added from the session form, when a bug report token is set (#418, [0024](../explanation/adr/0024-bug-reports-as-github-issues.md)). | |
| Lift page | Its muscle card, then the athlete's records for one rep count, with their PR marks. | |

## PRs (`/prs`)

| Feature | Rules | Decision |
| --- | --- | --- |
| PR board | The current 1RM, 3RM and 5RM per lift, one card per family, then "Autres lifts". | [0007](../explanation/adr/0007-catalogues-and-derived-state.md) |
| Record | Lift, reps (1, 3 or 5), load (up to 500 kg, 2 decimals, comma or point), date (not in the future), note. After saving, the athlete is told whether it is a new PR, equals the PR, or is not one; a backdated record says whether it was a PR at its date. | |
| Correct, delete | Any of the athlete's records; delete asks for confirmation on its own page. | |
| PR | The heaviest record for a lift and rep count, derived and never stored. A session set never creates a record. | |

## Profile (`/profile`)

The athlete's name and join date, then a menu of settings pages: each row shows the current values and opens a page with the way back and one « Enregistrer », which returns to the profile with its confirmation (#363). « Réglages » holds « Séance » (`/profile/run`: countdown, bar, rest between parts), « Standards par défaut » (`/profile/standards`) and « Fuseau horaire » (`/profile/time-zone`); « Cet appareil » holds « Notifications » (`/profile/notifications`, only where they are set up); « Application » holds « Nouveautés » and « Signaler un bug ».

The standards are default values for a box height, a dumbbell and a kettlebell, used to pre-fill movement lines. The athlete's time zone (the configured one until they choose) defines "now" and "today" and the day shown for when they joined; dates and times already saved do not change.

## Changelog (`/changelog`)

"Nouveautés", opened from the "Application" rows of the profile: the installed version, then what each version changed, newest first, grouped by day; the latest day is open. Each entry names one or two pages, or "Application". Versions that change nothing an athlete can see are not listed ([0033](../explanation/adr/0033-changelog-from-pull-requests.md)).

## First arrival (`/start`)

The starting level of a new athlete, in two steps and a recap, which they can leave at any time ([0044](../explanation/adr/0044-skill-tree-declaration-mode.md), epic #444).

| Feature | What it does | Decision |
| --- | --- | --- |
| Step 1, "Tes skills" (`/start/skills/{skillset}`) | "Étape 1 sur 2", the skillset picker and one skillset's tree, as in Skills, in declaration mode: each node is a button. A tap on a skill not achieved, locked or not, marks it achieved at its goal with every prerequisite not yet achieved, in any skillset, dated today; a started skill becomes achieved and keeps its note. A tap on an achieved skill removes it and every achieved skill that depends on it, directly or not; a started one keeps its level. No confirmation step. Each tap is saved at once and the page comes back on the same skillset, at the node, with a status line ("Bar muscle-up acquis !", "Avec ses 15 prérequis, dont 6 dans d'autres skillsets.", "Ring dip retiré, avec 2 skills qui en dépendent."). A reference node opens that skillset's tree and declares nothing. "Continuer" leads to step 2. | [0044](../explanation/adr/0044-skill-tree-declaration-mode.md) |
| Step 2, "Tes maxes" (`/start/maxes`) | "Étape 2 sur 2" and, in a grid of tiles, one optional load field in kg for Back squat, Front squat, Deadlift, Strict press, Clean and Snatch (each with its pictogram), then one "Date approximative", pre-filled with today and not after it, the same for every field. "Terminer" saves each filled field as a 1RM record at that date, with the rules of "Enregistrer un max" ([PRs](#prs-prs)), so the PRs derive from them as usual, and leads to the recap (`/start/done?on=<date>`). An empty field creates nothing. One invalid value saves nothing: the form comes back with the values typed, an error summary and a message under the field. "Terminer" with nothing filled and "Passer cette étape" lead to the recap without a date. 3RM, 5RM, other lifts and notes are entered from PRs. | [0044](../explanation/adr/0044-skill-tree-declaration-mode.md) |
| First sign-in | The sign-in that creates the athlete's account opens step 1 (`/start/skills`) instead of the page asked for. Later sign-ins, and athletes who already have an account, keep the usual return URL. Nothing is stored: the athlete leaves at any step through the navigation and is not sent back, and there is no link to the flow from Profil. | [0044](../explanation/adr/0044-skill-tree-declaration-mode.md) |
| Recap, "Ton carnet est prêt" (`/start/done`) | A success alert "N skills acquis, M maxes enregistrés" and "Tu en as déclaré X ; les Y autres sont leurs prérequis." ("declared": the achieved skills no other achieved skill requires, `SkillCatalogue.Level`; the others are prerequisites). A skills section with a tile per skillset (figure, name, progress bar, "10 sur 13") and the link "Modifier mes skills" (step 1). With `?on=<date>`, a maxes section "Enregistrés au <date>" with a tile per lift having a 1RM at that date (pictogram, name, load) and the link "Voir mes PRs"; without `on`, or with no record at that date, the section is left out. With no skill achieved, the skills section says "Aucun skill déclaré. Tu pourras les marquer depuis Skills." With no skill and no `on` (both steps skipped), the page redirects to the home page. Actions: "Noter ma première séance" (`/sessions/new`) and "Aller à l'accueil". Everything is derived, nothing is stored. | [0044](../explanation/adr/0044-skill-tree-declaration-mode.md) |

## Skills (`/skills`)

The 65 skills of the seeded tree (`seed/skills.json`), in 7 skillsets: what CrossFit prescribes as Rx with bodyweight, the jump rope and the rope, and the steps towards it ([0038](../explanation/adr/0038-skill-tree-covers-rx.md)). Each skill is achieved, in progress, at its first rep, available (every prerequisite achieved, or none) or locked, computed for the signed-in athlete. Its levels go from the first rep up to the goal; only the goal unlocks what follows. Each has a goal, an unbroken set to reach, written under its name in the tree and on its page; the athlete records it, nothing checks it.

| Feature | What it does | Decision |
| --- | --- | --- |
| Skill (`/skills/{key}`) | The state, the prerequisites and the skills it leads to, each with its state. | [0007](../explanation/adr/0007-catalogues-and-derived-state.md) |
| Tree (`/skills`, `/skills/tree/{skillset}`) | The only view of all the skills. One skillset per page, easier above harder, each skill a link to its page; a link to another skillset shows as a reference; `/skills` opens the first skillset. `/skills/tree/all` draws every skillset and is offered on wide screens. | [0023](../explanation/adr/0023-skill-tree-one-family-at-a-time.md) |
| Record a level | On the skill page, a native slider on the levels of the skill (position 0 is "not yet"), with today's date or another and a note (#15). A locked skill asks for confirmation; its prerequisites are left unchanged. Reaching the goal announces what became available; a lower level announces the level. Either way one of a dozen short lines, drawn at random, follows. Only the current level keeps a date and a note. | [0007](../explanation/adr/0007-catalogues-and-derived-state.md) |
| Change, clear | The date and note of the current level; lowering it on the slider corrects a mistake. Saving 0, or "Retirer", asks for confirmation and clears the level, date and note. States are recomputed. | [0005](../explanation/adr/0005-per-athlete-isolation.md) |
