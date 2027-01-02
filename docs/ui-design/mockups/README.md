# Chalker UI mockups

Static HTML mockups of the Chalker screens, drawn before any application code exists. They show how each screen looks and behaves from the athlete's side: layout, states, and the French copy. They are illustrations, not application code: nothing here is imported by the application, and the markup is a guide, not a template to copy verbatim.

Status: first pass, 2026-12-04, moved onto the [design system](../design-system/README.md) the same day. Not rendered in a browser by the author (no browser was available in the authoring environment); see [What was checked](#what-was-checked).

The mockups are built from the design system: every token, component, icon and the display font come from `../design-system/`. This folder holds the screens, their French copy and the choices made while drawing them. How things look, and why, is documented there, not here.

## How to open them

Open `index.html` straight from the file system. There is no build step and no network request: the display font is a local file.

- `index.html` is the gallery: every page, grouped by area, with the issues it illustrates.
- To see the phone layout, narrow the window to 360 px or use the browser's device toolbar. Above 800 px the bottom tab bar moves into the top bar.
- The pages follow the system light or dark setting. The three buttons on the gallery force a theme for all mockup and specimen pages in that browser; this is a reviewing tool, not part of the design.
- The folder must stay next to `../design-system/`: the pages link its stylesheets by relative path.
- Links, buttons and forms lead to the mockup of the next state. Forms use `GET` so that this works from files; in the product every change of state is a `POST` with an antiforgery token. Nothing is stored.

## Files

```
index.html            gallery (English)
README.md             this file
assets/mockup.css     mockup-only: the black strip, the notes, the gallery, and the styles of the deferred paste pages
assets/withings.png   the icon of the Withings application, as on the Play Store
*.html                one page per screen or state (French UI)

Linked from ../design-system/ by every page, in this order:
css/tokens.css             the design tokens
css/chalker.css            base, layout, components, skill tree
review/theme-preview.css   reviewing aid: forces a theme through data-theme
review/theme-preview.js    reviewing aid: the gallery's theme buttons
assets/fonts/              the display font, loaded by chalker.css
```

Icons are inline SVG symbols repeated at the top of each page, because a shared sprite file referenced with `<use>` does not load from `file://` in Chromium. They are exact copies of the canonical sprite, `../design-system/assets/icons.svg` (the check script compares them); the deferred paste pages add one icon of their own, `i-paste`. In the product the sprite is one self-hosted file.

Things that exist only for the mockups and must not reach the product: the black `mock-bar` strip at the top of each page, the dashed `mock-note` boxes, everything in `assets/mockup.css`, and the theme preview (`../design-system/review/`, with the `data-theme` attribute).

The pages were produced with a throwaway script that is not kept in the repository; the shell markup is therefore repeated in each file. Edit the files by hand.

## Rules the mockups follow

From `docs/explanation/architecture.md`, "Rules for the user interface":

- Every screen is a complete page with its own URL. Interactions are links and form submissions.
- No inline script, no event-handler attribute, no `style` attribute, no `<style>` block. Linked stylesheets and one linked script only.
- Nothing from another origin: one display font file shipped with the app, system fonts for the rest, inline SVG icons.
- Native form controls only: `type="date"`, text inputs with `inputmode="numeric"` or `inputmode="decimal"`, radio buttons, selects, textareas.
- Validation is shown by the server after a submit. Forms carry `novalidate` so the browser does not show its own messages (the `max` on date inputs only greys out future days in the native picker).
- Deleting, removing an achievement and marking a locked skill are confirmation pages, not script dialogs.
- The session form is one form; add, remove, move, change type and add a set are submit buttons that return the same form.
- Sign-out is a button in a form.
- The skill tree is static SVG with links, panned by native scrolling.
- `lang="fr"`, French dates, decimal comma, kilograms; AMRAP, EMOM, For Time, PR, 1RM, 3RM, 5RM and lift and skill names stay in English.

## Design principles, tokens, components

These moved to the design system, which is now their only source:

- [Principles and status](../design-system/README.md)
- [Colour](../design-system/foundations/colour.md), [typography](../design-system/foundations/typography.md), [spacing, shape and layout](../design-system/foundations/layout.md), [icons](../design-system/foundations/iconography.md), [accessibility](../design-system/foundations/accessibility.md)
- [Components](../design-system/components/), [patterns](../design-system/patterns/), [voice and copy](../design-system/content/voice-and-copy.md)
- [Specimens](../design-system/specimens/index.html): every component in every state

Class names changed when the mockups moved onto the design system; the old-to-new table is in the [design system README](../design-system/README.md#migration-from-the-first-pass).

## Screens and the issues they illustrate

### Shell, navigation and access

| File | Shows | Issues |
| --- | --- | --- |
| `home.html` | Home after sign-in: date, display name, then the Skills section: one tile per skillset with its ring, "Ton niveau" and "À travailler" | #53, #168, #176 (shell: #17, #23) |
| `home-first.html` | Home after the very first sign-in, with "Bienvenue": every tile at "Pas encore", the starting skills to work on | #53, #168 (shell: #17, #23) |
| `section-blank.html` | Blank page of a tab whose feature is not built yet (here Séances): title and navigation only | #53 |
| `profile.html` | Display name and join date, the settings rows grouped with their current value, « Sexe », height and weight, sign-out | #23, #20, #706, #827 |
| `profile-run.html` | Run settings: countdown, bar, rest between parts | #267, #332, #333 |
| `profile-standards.html` | Default box height, dumbbell and kettlebell | #98 |
| `profile-time-zone.html` | Time zone | #124 |
| `profile-notifications.html` | Notifications of this device: state, test, turn on or off | #215, #216 |
| `profil-mesures-vide.html` | Profil before any height or weight is given | #827, #828 |
| `profil-taille.html` | The height, one value, on the wheel | #827, #828 |
| `profil-poids.html` | The weights, newest first, after a save | #827, #828 |
| `profil-poids-ajout.html` | Add a weight, on the wheel | #827, #828 |
| `profil-poids-erreur.html` | A weight refused: day to come | #827, #828 |
| `profil-poids-modifier.html` | Correct a weight | #827, #828 |
| `profil-poids-supprimer.html` | Delete a weight, confirmation | #827, #828 |
| `profil-withings.html` | Withings: not connected. Profil with a section « Applis et appareils », one row each; Withings with « Connecter ». | #830, #832 |
| `profil-withings-connecter.html` | Withings: before leaving. What Chalker will receive, then « Continuer vers Withings ». | #830, #832 |
| `profil-withings-connecter-erreur.html` | Withings: could not leave. Open Wearables does not answer. | #830, #832 |
| `profil-montre-connecter.html` | The watch, before leaving: what Chalker will collect, then « Continuer vers Polar » or « Garmin ». | #862, #943, #949 |
| `profil-withings-connecte.html` | Withings: back, connected. Profil; the first weigh-ins are on their way. | #830, #832 |
| `profil-withings-refus.html` | Withings: back, refused. Profil says that nothing is connected. | #830, #832 |
| `profil-withings-echec.html` | Withings: back, failed. An expired link or a failure of Withings: try again. | #830, #832 |
| `profil-withings-synchro.html` | Withings: connected, every day. Last sync, weight from Withings, composition. | #830, #833 |
| `profil-withings-poids-seul.html` | Withings: the weight alone. A scale without body composition. | #830, #833 |
| `profil-withings-poids.html` | Withings: weight history. Received and typed weights together, several on a day. | #830, #833 |
| `profil-withings-pesee-supprimer.html` | Withings: delete a weigh-in. Somebody else on a shared scale. | #830, #833 |
| `profil-withings-composition.html` | Withings: body composition. The latest weigh-in and the trend over 90 days, an estimate of the scale. | #830, #833 |
| `profil-withings-etat.html` | Withings: the connection. State, last sync, « Déconnecter Withings ». | #830, #832, #833 |
| `profil-withings-perdue.html` | Withings: connection lost. Its row in Profil asks to connect again. | #830, #833 |
| `profil-withings-etat-perdue.html` | Withings: connect again. « Reconnecter Withings ». | #830, #833 |
| `profil-withings-deconnecter.html` | Withings: disconnect. What stays in Chalker, and where the access is withdrawn. | #830, #832 |
| `profil-withings-deconnecte.html` | Withings: disconnected. Profil, with what is left to do at Withings. | #830, #832 |
| `profile-reset.html`, `profile-reset-confirm.html`, `profile-reset-done.html` | Reset my account: the entry set apart at the bottom of Profil, the confirmation dialog with the typed word, the signed-out page that leads to the onboarding | #553, #554 |
| `profile-reset-echec.html` | Profile: reset failed. Open Wearables does not answer: nothing is erased. | #830, #832 |
| `confidentialite.html` | « Confidentialité », the public page at `/privacy`, in two parts, the Android app and the site: what is kept and where, who else gets it, the bug reports of the app, disconnecting, erasing; then the account, the logs and the rights. Linked from `access-denied.html`, `signin-unavailable.html`, `profile-reset-done.html`, `profile.html` and each connection page; opened in the browser by the Android app. | #943, #944, #1138, #1134 |
| `access-denied.html` | 403 "no access" with sign-out button | #19 |
| `signin-unavailable.html` | Sign-in unavailable | #17 |

### Trends over weeks

ADR 0061 section 6, mockup #910. Weeks run Monday to Sunday; every figure is described against the athlete’s own weeks, with no threshold, risk or label. Charts on `.load-chart`, bars in `assets/mockup.css` (`.tr-*`).

| File | What it shows | Issues |
| --- | --- | --- |
| `tendances-accueil.html` | The section « Tendances » of the home page: this week’s load against the mean of the 4 weeks before, the gap of the « VFC de nuit », « Voir les tendances »; a line without value left out, the section left out when none has one. | #910, #949 |
| `tendances.html` | The page « Tendances »: « Charge par semaine » (sum, gap to the 4-week mean, sessions without load, dose cardio), « Nuits » (7-night gaps of the VFC and the nocturnal heart rate over the weekly load), « Sommeil » (mean duration, spread of the bedtimes); without a watch, the load only; fewer than 4 weeks. | #910, #949 |

### Home in three sections (M46)

Epic #1001, ADR #1002, mockup #1003. From the top: the date and welcome line, the message on completed movements, then « À faire », « Forme », « Progression »; nothing else. They supersede, for the home page, `home.html`, `home-first.html`, `home-muscle-review.html`, the pages of « Home page of the day » below, `tendances-accueil.html`, `accueil-pr-a-tenter.html` and `accueil-pr-a-tenter-etats.html` (kept, marked in the gallery). The few styles of the new blocks are in `assets/mockup.css` (`.todo-*`, `.home-lines`, `.prog-*`) until #1004 to #1006 move them into the design system; `assets/a-faire.js`, mockup only, moves the row and its count.

| File | Shows | Issues |
| --- | --- | --- |
| `accueil-trois-parties.html` | The whole page with a watch app: the outbox banner above « À faire », three cards (plan of today, a session to rate, a plan of a past day), « Forme » in four tiles (Séances, Charge, VFC de nuit, Sommeil) with small charts, « Progression » in three; the open choices as notes | #1003 |
| `accueil-trois-parties-etats.html` | « À faire » with one card, four, none, and nothing today but sessions waiting; without a watch app; the other tiles of Forme and lines of Progression (target reached, retest question, latest PR, provisional muscles); a new account; from 50rem | #1003 |
| `pr-a-tenter-liste.html` | The page « PR à tenter », from the tile « Force »: every PR to attempt, one card per lift, the largest expected gain in % first, with « Prévoir » and « Ignorer »; then « À retester »; no empty page, it sends back to the home page. | #1003 |

### Home page of the day

ADR 0048, mockup #609. The new blocks' few styles are in `assets/accueil.css`, hooked by `data-home` and `data-retest` attributes, until #610 to #623 move them into the design system.

| File | Shows | Issues |
| --- | --- | --- |
| `accueil-matin.html`, `accueil-calme.html`, `accueil-nouveau.html` | The whole page: a busy morning, a quiet day, a new athlete | #610, #611, #612, #613, #614 |
| `accueil-aujourdhui-etats.html` | Aujourd'hui: at most one card of the sessions list (the plan of today, the session done today with or without its RPE), nothing today; « Nouvelle séance » (ADR 0052) | #610, #604, #693 |
| `accueil-en-attente-etats.html` | En attente: the session to rate as its list card with a full-width RPE button, each line alone, several | #611 |
| `accueil-regularite-etats.html` | Régularité: without and with a target, reached or not, over 8 weeks or fewer | #613 |
| `accueil-mes-pr-etats.html` | Mes PR: recent PRs, « Premier PR », the retest question and when it is held back | #612, #614 |
| `profile-objectif.html` | The weekly target in the profile (its row is in `profile.html`) | #613 |
| `seance-pr-1-lifts-a-retester.html` | The PR session picker with the lifts worth retesting marked | #623 |

### One « Nouvelle séance » button

ADR 0052, mockup #703. « Nouvelle séance », on the home page and in the sessions list, asks the kind of session first; Renfo Haltéro, PR and Renfo Skill lead to their existing first steps (`renfo-pr-1-lifts.html`, `seance-pr-1-lifts.html`, `renfo-2-families.html`). The choice pages are link tiles (`a.pick`), in ink. The five form pages follow their date with `assets/nouvelle-seance.js`, mockup only, where "now" is 18 December 2026, 18:30.

| File | Shows | Issues |
| --- | --- | --- |
| `nouvelle-seance-1-type.html` | « Quel type de séance ? »: Opened by « Nouvelle séance » of the home page and of the sessions list: « Ta séance » (WOD, Renfo libre), then « Séance proposée » (Renfo Haltéro, Renfo Skill, PR). | #704 |
| `nouvelle-seance-2-wod.html` | « Quel WOD ? »: Benchmark, Libre, and the photo of the whiteboard. | #704 |
| `nouvelle-seance-2-wod-sans-photo.html` | « Quel WOD ? » without the photo: Photo reading off, or no script. | #704 |
| `nouvelle-seance-2-wod-hors-ligne.html` | « Quel WOD ? » offline: The photo rows unavailable, with the reason. | #704 |
| `nouvelle-seance-libre.html` | Libre: the form, dated now: Score and RPE asked. Interactive: change the date and the form follows. | #704 |
| `nouvelle-seance-libre-a-venir.html` | Libre: a date to come, a score already typed: Score and RPE hidden, the message that says so, « Planifier ». | #704 |
| `nouvelle-seance-benchmark.html` | Benchmark: the form, dated now: Fran Rx, its result and the RPE asked. | #704 |
| `nouvelle-seance-benchmark-a-venir.html` | Benchmark: a date to come: Fran Rx as a plan, nothing typed, so no message. | #704 |
| `nouvelle-seance-renfo-libre.html` | Renfo libre: the empty form: A new session with a Renfo part, nothing proposed. | #704 |
| `nouvelle-seance-refus.html` | A score refused for a session to come: Without the script: the server's answer. | #704 |

### WOD Libre, step by step

ADR 0053, mockup #740. One question per page, in the manner of the preparation of a Renfo; `wod-libre-1-type.html` is the first. In the product they are steps of one page. `assets/wod-libre.js`, mockup only, moves the counters and the wheels and applies the choices. The duration controls are new in the design system ([forms](../design-system/components/forms.md#duration-tiles-and-wheel)).

| File | What it shows | Issues |
| --- | --- | --- |
| `wod-libre-1-type.html` | The type of the first part: Seven types on one screen. The same page asks the type of each part added. | #741 |
| `wod-libre-amrap-1-temps.html` | AMRAP 1: the time: Duration, how many times, and the switch to the buy-in. | #741, #750 |
| `wod-libre-amrap-2-buyin.html` | AMRAP 2: the buy-in: Movements done once, left out of the score. | #750 |
| `wod-libre-amrap-3-tour.html` | AMRAP 3: one round: The movements of a round, each with its figures. | #741 |
| `wod-libre-amrap-3-max-reps.html` | AMRAP 3, variant: max reps after a buy-in: 15 cal of Echo bike, then max reps of burpees. | #750 |
| `wod-libre-mouvements.html` | Choosing movements: search, tap, set: Interactive: the whole catalogue as tiles; a tap asks the figures of that movement at once. | #741 |
| `wod-libre-mouvement-reps.html` | Figures of a movement: reps and load: A count with minus and plus, the load in one tap. | #741 |
| `wod-libre-mouvement-cal.html` | Figures of a movement: calories or metres: The unit, then the volume. | #741 |
| `wod-libre-mouvement-max-reps.html` | Figures of a movement: max reps: Offered when the movement is alone in the round. | #750 |
| `wod-libre-emom-1-temps.html` | EMOM 1: the time: The total time, in minutes. | #743 |
| `wod-libre-emom-2-mouvements.html` | EMOM 2: the movements in turn: Each with its duration, two of them sharing a minute. | #743 |
| `wod-libre-emom-3-mouvement.html` | EMOM 3: one movement: Its duration, 1 minute by default, and its load. | #743 |
| `wod-libre-emom-2-erreur.html` | EMOM 2, refused: a minute not filled: A refused value, said on its own page. | #743 |
| `wod-libre-fortime-1-cap.html` | For Time 1: the cap: Minutes, or no cap. | #744 |
| `wod-libre-fortime-2-bloc.html` | For Time 2: a block of rounds: The number of rounds, then one round. | #744 |
| `wod-libre-fortime-3-bloc-2.html` | For Time 3: a second block: The first block stays in view, on one line. | #744 |
| `wod-libre-force-1-temps.html` | Force 1: the time | #745 |
| `wod-libre-force-2-lift.html` | Force 2: the sets of a lift: Equal sets on one line, with their % and their load. | #745 |
| `wod-libre-force-3-series.html` | Force 3: a group of sets: Sets, reps, % of the 1RM; the load follows and can be corrected. | #745 |
| `wod-libre-force-3-sans-1rm.html` | Force 3, variant: a lift without a 1RM: The load is typed. | #745 |
| `wod-libre-renfo-1-bloc.html` | Renfo 1: a block of rounds: By rounds at first, or by sets; movements in reps or in time. | #746, #811 |
| `renfo-wod.html` | A Renfo in « WOD libre », side by side: For the owner’s review. | #811 |
| `wod-libre-renfo-1-series.html` | Renfo 1, by sets: Each movement has its own sets; no other block. | #811 |
| `wod-libre-renfo-3-series.html` | Renfo 3: the sets of a movement: One row per set, as in « Renfo libre ». | #811 |
| `wod-libre-renfo-1-bloc-2.html` | Renfo: a second block: By rounds only; the first block stays on one line. | #811 |
| `wod-libre-renfo-1-deux-blocs.html` | Renfo: the first block opened again: One line says why the choice is not there. | #811 |
| `modifier-mix-partie-renfo-nouveau.html` | A Renfo added to a session: In a correction: the same choice. | #811 |
| `modifier-mix-partie-renfo-nouveau-series.html` | A Renfo added to a session, by sets: Each movement opens its sets. | #811 |
| `wod-libre-renfo-2-mouvement.html` | Renfo 2: a movement in reps or in time: The choice, then the count or the duration, and the load. | #746 |
| `wod-libre-repos.html` | Rest: One page: minutes and seconds, or one tap. | #747 |
| `duree-roue.html` | The duration wheel, its three cases: Minutes, seconds, or both; it scrolls on its whole width. `assets/duree.css` only colours the areas that scroll, for the review. | #773 |
| `home-muscle-review.html`, `muscle-review.html`, `lift.html`, `seance-page.html` | In the dark theme, every muscle map is darker for more, as in the light theme, on a light grey silhouette. The values are in the design system's `tokens.css`. | #778, #779 |
| `wod-libre-texte.html` | Free text: The part without fields. | #748 |
| `wod-libre-parties.html` | The parts entered so far: One card per part, with the movement tiles and the arrows of the sessions list. | #742 |
| `wod-libre-fin-amrap.html` | End of an AMRAP: rounds + reps: Date and score on one page; the unfinished round by movement. | #741 |
| `wod-libre-fin-amrap-total.html` | End of an AMRAP: the unfinished round in total: The same page after « Au total ». | #741 |
| `wod-libre-fin-amrap-reps.html` | End of an AMRAP: a number of reps: The same page after « Reps »; chosen already for max reps. | #741, #750 |
| `wod-libre-fin-emom.html` | End of an EMOM: Date, then one number, reps and calories together. | #743 |
| `wod-libre-fin-fortime.html` | End of a For Time: finished: Date, then the time. | #744 |
| `wod-libre-fin-fortime-cap.html` | End of a For Time: capped: Date, then the reps missing, « cap+15 ». | #749 |
| `wod-libre-fin-plusieurs.html` | End of a WOD of several parts: The date once, then one card per part that has a score. | #741, #742 |
| `wod-libre-fin-sans-score.html` | End of a WOD without a score: Only Force, Renfo, Repos or free text: the date alone. | #741, #745 |
| `wod-libre-fin-a-venir.html` | End of a WOD to come: A later date: the score goes away. | #741 |
| `wod-libre-rpe.html` | The RPE: Optional: « Passer » goes on without. | #741 |
| `wod-libre-resume.html` | The summary of a WOD done: The date, one card per part with its tiles and score, the RPE; then « Enregistrer la séance ». | #741, #742 |
| `wod-libre-resume-a-venir.html` | The summary of a WOD to come: No score, no RPE, « Planifier ». | #741 |
| `wod-libre-sans-script.html` | Without script: The steps need the script; the form does not. | #748 |
| `wod-libre-seance.html` | The session’s page, with everything a part gains: Prescribed %, a rest, a buy-in, durations, blocks of rounds, reps missing. | #743, #744, #745, #747, #749, #750 |

### Correct a session, step by step

ADR 0054, mockup #766. « Modifier » turns the session’s page into its editing state; `modifier-mix-seance.html` is the first. `assets/modifier-partie.js`, mockup only, keeps the changes of a part in the browser tab.

| File | What it shows | Issues |
| --- | --- | --- |
| `modifier-mix-seance.html` | The session’s page: « Modifier » at the top. | #766 |
| `modifier-mix-edition.html` | The editing state: The band, the tinted page, a pencil and a menu on each part. | #767 |
| `modifier-mix-edition-modifiee.html` | After a correction: What changed, before saving. | #767 |
| `modifier-mix-score.html` | Date, scores and RPE: On one page. | #767 |
| `modifier-mix-enregistree.html` | Saved: Back on the session’s page. | #767 |
| `modifier-mix-partie-1-type.html` | Adding a part: Its type first. | #767 |
| `modifier-mix-partie-mouvements.html` | Choosing a movement: It returns to the part. | #767 |
| `modifier-mix-partie-amrap-3-tour.html` | An AMRAP, whole: Time, buy-in, round. | #767 |
| `modifier-mix-partie-fortime-2-bloc.html` | A For Time, whole: Its blocks. | #767 |
| `modifier-mix-partie-emom-2-mouvements.html` | An EMOM, whole: Movements in turn. | #767 |
| `modifier-mix-partie-force-2-lift.html` | A Force part, whole: Its sets, by lift. | #767 |
| `modifier-mix-partie-renfo-1-bloc.html` | A Renfo, whole: Its rounds and movements. | #767 |
| `modifier-mix-partie-amrap-1-temps.html` | A detail: amrap 1 temps: « OK » returns to the part. | #767 |
| `modifier-mix-partie-emom-1-temps.html` | A detail: emom 1 temps: « OK » returns to the part. | #767 |
| `modifier-mix-partie-emom-3-mouvement.html` | A detail: emom 3 mouvement: « OK » returns to the part. | #767 |
| `modifier-mix-partie-force-1-temps.html` | A detail: force 1 temps: « OK » returns to the part. | #767 |
| `modifier-mix-partie-force-3-series.html` | A detail: force 3 series: « OK » returns to the part. | #767 |
| `modifier-mix-partie-fortime-1-cap.html` | A detail: fortime 1 cap: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-amrap-burpee.html` | A detail: mouvement amrap burpee: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-amrap-row-erg.html` | A detail: mouvement amrap row erg: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-amrap-wall-ball.html` | A detail: mouvement amrap wall ball: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-buyin-echo-bike.html` | A detail: mouvement buyin echo bike: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-fortime-box-jump.html` | A detail: mouvement fortime box jump: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-fortime-deadlift.html` | A detail: mouvement fortime deadlift: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-fortime-pull-up.html` | A detail: mouvement fortime pull up: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-fortime-thruster.html` | A detail: mouvement fortime thruster: « OK » returns to the part. | #767 |
| `modifier-mix-partie-mouvement-renfo-db-row.html` | A detail: mouvement renfo db row: « OK » returns to the part. | #767 |
| `modifier-mix-partie-renfo-2-mouvement.html` | A detail: renfo 2 mouvement: « OK » returns to the part. | #767 |
| `modifier-mix-partie-repos.html` | A detail: repos: « OK » returns to the part. | #767 |
| `modifier-mix-partie-texte.html` | A detail: texte: « OK » returns to the part. | #767 |
| `modifier-valider-score.html` | « Valider »: date and score: Then the RPE. | #768 |
| `modifier-valider-rpe.html` | « Valider »: the RPE: Its button saves. | #768 |
| `modifier-etat-conflit.html` | A conflict: Saved elsewhere meanwhile: the editing stays, saving again keeps it. | #767 |
| `modifier-etat-reprise.html` | A correction taken up again: The draft of a correction left without saving. | #767 |
| `modifier-etat-a-venir.html` | A plan still to come: Only its date and its parts: no score, no RPE. | #768 |
| `modifier-etat-a-venir-date.html` | The date of a plan to come: The score is asked once the date is past. | #768 |
| `modifier-etat-refus.html` | A refused value: The page that holds it opens, with the message on the field. | #767 |
| `modifier-etat-attente.html` | A correction waiting on the phone: Saved offline; « Modifier » opens what waits. | #767 |
| `modifier-ancien-reps-au-cap.html` | A For Time scored in reps done: The older score stays what it was. | #770 |
| `modifier-ancien-force.html` | The note of a Force part: With the box that marks a warm-up. | #770 |
| `modifier-benchmark.html` | A benchmark attempt: Its name stays; a changed figure makes it « modifié ». | #771 |
| `modifier-cas.html` | The cases side by side: For the owner’s review. | #769, #770 |
| `modifier-cas-seance.html` | A session of older formats: The start: « Modifier » and everything can be changed. | #769, #770 |
| `modifier-cas-edition.html` | Its editing state: One card per part. | #769, #770 |
| `modifier-cas-partie.html` | Any part, whole: Only what the part has is shown; a rest is a row. | #769, #770 |
| `modifier-cas-mouvement.html` | A movement and its sets: One row per set in a Renfo. | #769 |
| `modifier-cas-repos.html` | A rest line: Its duration. | #769 |
| `modifier-cas-temps.html` | The time of an EMOM in intervals: The length of an interval and how many. | #770 |

### Start from a filled session

ADR 0054, mockup #794. « Renfo libre », « Refaire un autre jour » and a benchmark open the steps already filled; `rempli.html` shows them side by side.

| File | What it shows | Issues |
| --- | --- | --- |
| `rempli.html` | Every page side by side: For the owner’s review. | #794 |
| `rempli-benchmark.html` | Benchmark: date and score: The first page once the version is chosen. | #797 |
| `rempli-benchmark-a-venir.html` | Benchmark: a date to come: Only the date. | #797 |
| `rempli-benchmark-rpe.html` | Benchmark: the RPE: Optional. | #797 |
| `rempli-benchmark-resume.html` | Benchmark: the summary: Fran · Rx keeps its name. | #797 |
| `rempli-benchmark-modifie.html` | Benchmark: modified: Said before saving. | #797 |
| `rempli-benchmark-resume-a-venir.html` | Benchmark: the plan: No score. | #797 |
| `rempli-benchmark-wod.html` | Benchmark: its movements: To say what was changed. | #797 |
| `rempli-renfo-vide.html` | Renfo libre: the first page: By sets, or by rounds. | #795 |
| `rempli-renfo.html` | Renfo libre: by sets: Each movement has its sets. | #795 |
| `rempli-renfo-rounds.html` | Renfo libre: by rounds: A circuit. | #795 |
| `rempli-renfo-series.html` | Renfo libre: the sets: One row per set. | #795 |
| `rempli-renfo-date.html` | Renfo libre: the date: Then the RPE. | #795 |
| `rempli-renfo-rpe.html` | Renfo libre: the RPE: Optional. | #795 |
| `rempli-renfo-resume.html` | Renfo libre: the summary: Before saving. | #795 |
| `rempli-refaire.html` | Refaire: a WOD: Now is proposed, the score comes next. | #796 |
| `rempli-refaire-a-venir.html` | Refaire: a Renfo: Planned the next day, in one tap. | #796 |
| `rempli-refaire-date.html` | Refaire: the date: To choose another day. | #796 |
| `rempli-brouillon.html` | A draft waits: Taken up again, or erased by choice. | #795, #796, #797 |

### Proposed sessions on the summary

ADR 0056, mockup #820. A PR session, a Renfo Haltéro and a Renfo Skill open on « Ta séance »; `proposee.html` shows them side by side. The buttons at the top of a page switch its options or its states.

| File | What it shows | Issues |
| --- | --- | --- |
| `proposee.html` | Every page side by side: For the owner’s review. | #820 |
| `proposee-pr.html` | PR session: the summary: The summary, each lift once, with its chart visible or folded. | #821 |
| `proposee-pr-partie.html` | PR session: a part: Its sets, as in a correction. | #821 |
| `proposee-pr-series.html` | PR session: change a load: The last set goes from 107.5 to 110 kg. | #821 |
| `proposee-pr-partie-modifiee.html` | PR session: the part changed: The last set is now 110 kg. | #821 |
| `proposee-pr-modifiee.html` | PR session: the chart follows: The chart follows: a new target, no PR in sight, or no network. | #821 |
| `proposee-pr-sans-pr.html` | PR session: without a PR: An estimate, then the search of a first PR. | #821 |
| `proposee-haltero.html` | Renfo Haltéro: the summary: The lift once, its chart folded or visible, then its supports. | #822 |
| `proposee-haltero-deux.html` | Renfo Haltéro: two lifts: Two lifts that interfere, and the way to keep one. | #822 |
| `proposee-skill.html` | Renfo Skill: the summary: Date, place and type of work, then one card per part. | #822 |
| `proposee-skill-modifiee.html` | Renfo Skill: after a draw: After a draw. | #822 |
| `proposee-skill-partie.html` | Renfo Skill: the die: The die and « Changer », before and after a draw. | #822 |
| `proposee-date.html` | The date: A past date: refused, or the session is done. | #821, #822 |
| `proposee-rien.html` | Nothing to propose: Nothing can be done in the place. | #822 |

### A watch workout on a done session

The watch screens, here and in the sections on preparing a session and on trends, are common to every watch (#949, ADR 0062): one page per screen for Polar and Garmin. The brand, with its model when known, is plain text under or beside the title of what shows its data (`.data-source`, in the design system's `chalker.css`); a value or a block without data is left out.

Proposal #864, mockup #878. The buttons at the top of a page switch its states. The few new styles (zone bands and bars, the figures, the suggestion inset) are in `assets/mockup.css` until the stories move what is kept into the design system.

| File | What it shows | Issues |
| --- | --- | --- |
| `montre-seance.html` | The session page, for every done session: the anchor bar « Contenu · Effort · Corps »; « Effort » holds the RPE (moved out of the score band) and the load = RPE × duration with its calculation, then, with a watch app connected, the suggestion or « Associer une séance Polar », or the linked workout (dose cardio = Edwards’ TRIMP, heart-rate graph with its zones, time per zone, distance and pace for cardio, the source, « Dissocier »); without a watch, RPE and load only. | #878, #949 |
| `montre-carte.html` | The session card: the suggestion with « Associer » and « Ignorer », the line and the stacked bar of time per zone of a linked session, nothing. | #878, #949 |
| `montre-a-associer.html` | The workouts not linked of the last 30 days: « Associer », « Créer une séance » from a cardio workout; empty. | #878, #949 |
| `montre-fin-run.html` | The run’s summary: sync the watch, then « Chercher ma séance Polar » or « Garmin »; searching, found and ticked, not there yet; without a watch connected. | #878, #949 |
| `profil-montre-applis.html` | Profil, « Applis et appareils » with a watch (Polar, Garmin or both): its row is a link to its page; a missing permission. | #878, #949 |
| `profil-montre.html` | The watch’s page: state and last sync, the heart-rate sensor (« Automatique », « Ceinture cardio », « Poignet »), a missing permission, « Déconnecter » and its modal. | #878, #949 |
| `seance-duree.html` | The duration of a done session where the rating is asked (« Noter l’effort », end of a run, correction): the duration that counts and where it comes from; the watch offers its value beside a typed one, never replacing it; without one; then « durée saisie » in « Effort ». | #905, #949 |
| `seance-duree-roue.html` | The short page of the duration: the M31 wheel in minutes, from the run’s, the watch’s, or none. | #905, #949 |
| `montre-deux-montres.html` | Polar and Garmin together: proposal, the two records in the list, the other left, end of run, the bands of either watch, « Tendances ». | #949 |

### Preparing a session

ADR 0061 section 5, mockup #908. The suggestion of the personal bands from the nights, on « Ta séance » only, and the adjustment it offers before starting; never an alarm.

| File | What it shows | Issues |
| --- | --- | --- |
| `preparer-suggestion.html` | « Ta séance », the start screen of a run of today's plan, with « Avant ta séance »: two gauges that read alike: the 7-night mean of the VFC (« 54 ms · −8 % ») against the usual values (56 to 62 ms, an info-blue band), the last night against its usual duration when short; the main button applies the suggestion (« Alléger la séance », « Passer en récup active », « Alléger le WOD »), « Commencer quand même » second; after it, the parts with the old value struck and « Annuler l’ajustement »; nothing to adjust: « Commencer » as today. | #908, #949 |

### Planned WODs

ADR 0049, mockup #644: their cards, their validation and their run.

| File | Shows | Issues |
| --- | --- | --- |
| `planifier-cartes.html` | Planned WODs: their cards: The planned list card in the sessions list and in Aujourd’hui, with « Lancer » on its day; Fran · Rx without comparison. | #646, #647 |
| `planifier-seance-page.html` | Page of a planned WOD: On its day: « Lancer », « Valider », Modifier, Refaire, Supprimer. | #646 |
| `planifier-valider.html` | Validate a planned WOD: On its day the score is required: the AMRAP result, empty. | #646 |
| `planifier-valider-erreur.html` | Validate: score missing: Summary and field message. | #646 |
| `planifier-run-wod.html` | Run: the WOD step: One step: type, duration, what it asks, its lines; « Terminé ». | #650 |
| `planifier-run-score.html` | Run: « Ton score »: Before the summary, the AMRAP score with the last-round tiles. | #650 |
| `planifier-run-score-etats.html` | Run: the score states: For Time finished, its time typed as digits, or « Cap », EMOM pre-filled, scores required. | #650, #812 |
| `planifier-run-recap.html` | Run: the summary: The usual summary with the score; « Valider la séance ». | #650 |
| `renfo-maintien-charge.html` | Planned Renfo: the load and the time of a hold (4 states): The line gives « 50 kg · 30 à 45 s »; an estimated load; a load to choose; a Farmer carry, for each hand. | #713, #714 |
| `run-recap-tuiles.html` | Run: the recap as movement tiles (5 states): The tiles of a session with what was done: adjusted, skipped, failed, replaced and missing sets, a first-PR search, a WOD. | #716, #717 |
| `android-seance.html` | The run in the Android app, only what differs from the web run: from the site to the native run and back, signing in, two accounts, the permission to notify, a session waiting for a network or refused, an app too old. | #1038, #1045, #1047 |

### Sessions

| File | Shows | Issues |
| --- | --- | --- |
| `sessions.html` | 20 sessions, per-part summaries, "next 20" | #30 and the summaries of #31, #32, #33, #38, #43 |
| `sessions-empty.html` | Empty state | #30 |
| `session-new.html` | Date pre-filled, one Free-form part | #26, #38 |
| `session-edit.html` | Five parts with move up, move down, remove | #34, #38, #43, #33, #32 |
| `session-part-types.html` | Every part type and variant, at the 10-part maximum | #26, #31, #32, #33, #38, #43 |
| `session-errors.html` | Refused save: summary, field messages, flagged parts | #26, #31, #32, #33, #38, #43 |
| `session-delete.html` | Delete confirmation | #34 |
| `session-movements-listed.html` | A part's movements: ordered list, move and remove | #60 |
| `session-movements.html`, `session-movements-search.html` | Movement picker under a part: groups closed with counts; search across groups | #60 |
| `session-movements-no-match.html`, `session-movement-duplicate.html`, `session-movement-added.html` | No match and adding a missing movement: form, refused duplicate, success | #60, #62 |

### Benchmarks (M22)

| File | Shows | Issues |
| --- | --- | --- |
| `benchmark-1-catalogue.html` | Benchmark picker. The seeded catalogue by type, with a search field and the athlete’s latest result. | #601 |
| `benchmark-1-catalogue-filtre.html` | Benchmark picker, filtered. By name or movement. | #601 |
| `benchmark-2-version.html` | Version Rx, Scaled or Beginner. Each version’s prescription with the loads of the athlete’s choice and their best. | #601 |
| `benchmark-2-version-charges.html` | Version step, « Sexe » not chosen. The bar asked first, nothing selected; loads hidden until chosen. | #601, #624 |
| `benchmark-3-formulaire.html` | The form filled with Fran Rx. The ordinary form, everything editable, the mark in hidden fields. | #601 |
| `benchmark-seances.html` | Sessions list with attempts. « Fran · Rx » cards; a modified one with its tag and highlighted load. | #601, #616 |
| `benchmark-seance-page.html` | Page of an attempt with its comparison. New best within normal variation; previous modified; « Précédents résultats ». | #9 |
| `benchmark-seance-modifiee.html` | Page of a modified attempt. What changed, in words and highlighted against the prescription. | #616, #9 |
| `benchmark-comparaison-etats.html` | Comparison: every case. First, new best, worse, normal variation, AMRAP, finished vs capped, capped twice, modified best. | #9 |
| `benchmark-precedents.html` | « Précédents résultats ». Fran’s sessions, every version, like the sessions list. | #9 |
| `benchmark-marquer.html` | Mark a logged part. « C’est un benchmark » under a scored part of a done session. | #602 |
| `benchmark-marquer-choix.html` | Mark: choose benchmark and version. Benchmarks of the part’s type, version bar. | #602 |
| `benchmark-marquee.html` | Marked: first attempt. Success, the part titled Jackie · Rx, « Ce n’est pas un benchmark ». | #602, #9 |
| `benchmark-profil.html` | Profil: « Sexe ». The bar and its line, nothing selected. | #624 |
| `arrivee.html` | First arrival in the local-first app, clickable: four tiles, where to start, a light starting level, backups as a choice (`assets/arrivee.js`, mockup only). | #1110 |
| `arrivee-ecrans.html` | The same, every screen and state side by side, with the choices for the owner. | #1110 |
| `carnet-du-site.html` | The logbook of the site, brought into the app, clickable: signing in, the copy, what was found, reading a copy, importing again, with switches for what goes wrong (`assets/parcours.js`, mockup only). | #1086 |
| `carnet-du-site-ecrans.html` | The same, every screen side by side: first opening, refusals, failures, a difference, the choices for the owner. | #1086 |
| `appli-android.html` | The Android app, clickable: the five tabs, the back button of Android, the offer of an important version, with a switch for no network (`assets/appli-android.js`, mockup only). | #1071, #1072 |
| `appli-android-ecrans.html` | The same, every screen side by side: light and dark, what back does, the update from offer to restart, what Google Play and Android draw, an app installed from an APK, the choices for the owner. | #1071, #1072 |
| `sauvegarde.html` | Backups of the app, clickable: the choice, the recovery key and its check, the state in Profil, restoring, a file by hand, with switches for what goes wrong (`assets/parcours.js`, mockup only). | #1087 |
| `sauvegarde-ecrans.html` | The same, every screen side by side: warning after 7 days, lost key, wrong key, backup newer than the app, the choices for the owner. | #1087 |
| `connecter-appli.html` | Connecting Polar or Withings in the app, clickable: leaving for the page of the brand and coming back, the first reading, the page of the app, a lost connection, a new phone, disconnecting, with switches for what goes wrong (`assets/parcours.js`, mockup only). | #1127 |
| `connecter-appli-ecrans.html` | The same, every screen side by side: refused, left, no network, data about to be lost at Polar, what differs from one brand to another, the choices for the owner. | #1127 |
| `seance-appli.html` | Doing a session in the app, clickable: the permission to notify, the notification on the locked phone, the timer of a WOD, the end, with buttons to lock the phone, end a timer or stop Chalker (`assets/parcours.js`, `assets/notification-seance.css`, mockup only). | #1121, #1119, #1120, #1122 |
| `seance-appli-ecrans.html` | The same, every screen side by side: each kind of timer, open and folded, by version of Android, a restart, what changes from #1037 and #1038, the choices for the owner. | #1121, #1119, #1120, #1122 |
| `avant-seance-ressenti.html` | Before a session in the app, every screen side by side: fatigue (0 to 10) and soreness (0 to 6), asked before the nights; « Avant ta séance » with the block « À savoir », with and without a watch; the choices for the owner. | #1255, #1256, #1257, #1258 |
| `max-calories-distance.html` | A max in the app, every screen side by side: calories and metres in an AMRAP, carries and handstand walk counted in metres, an EMOM and a Renfo with a max; the score of each. | #1289, #1291, #1292, #1293, #1294 |
| `cours-peppy.html` | Classes booked in Peppy, in the app, every screen side by side: connecting, a class on Accueil and in Séances, « Je n’y vais plus », preparing it with the screens of « Nouvelle séance », an Open Gym and its area, the warning of the mezzanine. | #1300, #1302, #1303, #1304, #1312 |
| `renfo-cible-reserve.html` | A proposed Renfo in the app, every screen side by side: the target during a set, the reps in reserve asked on the rest after the last set, a day of fatigue or soreness without a rise, the reason on the proposal; the choices for the owner. | #1367, #1369, #1371, #1372 |
| `force-max-charges.html` | A Force part entered in the app by its max and the loads the athlete remembers, every screen side by side: a duration or a rest between sets, the sets by their max or by the % of the 1RM, the buttons that add to the load of a set, the sets of a lift, the part on the page of the session. Replaces `wod-libre-force-*.html` in the app. | #1386, #1387 |
| `pr-cardio.html` | The cardio PRs of the app, every screen side by side: « Perfs » with its four tabs and the board, one PR with its curve and its history, the entry with its errors, the correction and the deletion, a long distance in the guided entry, a new PR at the end of a session. | #1408, #1409, #1410, #1411, #1412 |
| `depart-0-profil.html` | Onboarding, step 1 of 3: « Ton profil ». « Sexe », required, nothing preselected; height and weight, optional, behind rows that open a wheel (`assets/mesures.js`, mockup only). | #706, #707, #827, #836 |
| `depart-0-profil-rempli.html` | Onboarding, step 1: the three answers given. | #827, #836 |
| `depart-0-profil-erreur.html` | Onboarding, step 1: refused, no sex chosen. | #706, #707, #827, #836 |

### Rep-max PRs

| File | Shows | Issues |
| --- | --- | --- |
| `prs.html`, `prs-empty.html` | PR board, grouped by family, a pictogram in each lift row ("Zercher squat" shows a lift the athletes added, under "Autres lifts", without one), and its empty state | #35 |
| `lifts.html`, `lifts-filtered.html`, `lifts-no-match.html` | Catalogue, filter, no match | #25, #27 |
| `lift-add-duplicate.html`, `lift-added.html` | Add a lift: refused duplicate, success | #27 |
| `pr-record.html`, `pr-record-errors.html` | Record a rep-max and its validation errors | #28 |
| `pr-saved-new.html` | Feedback: new current PR | #28, #36 |
| `pr-saved-not-pr.html` | Feedback: saved, not the current PR | #28, #36 |
| `pr-saved-backdated.html` | Feedback: backdated record that is a past PR | #28, #36 |
| `lift.html` | Lift history: the muscle map and the muscles worked, then current PR, past PRs, gains | #36, #40 |
| `pr-edit.html`, `pr-delete.html` | Edit a record, delete confirmation | #40 |

### Skill tree

| File | Shows | Issues |
| --- | --- | --- |
| `skill-available.html` | Available skill with "mark as achieved" | #29, #37 |
| `skill-locked.html`, `skill-locked-confirm.html`, `skill-marked-locked.html` | Locked skill, confirmation, result | #29, #37 |
| `skill-marked.html` | After marking: achieved and what it unlocked | #37 |
| `skill-achieved.html`, `skill-edit.html`, `skill-remove-confirm.html` | Achieved skill, change date or note, remove | #37 |
| `skill-video.html`, `skill-video-verrouille.html`, `skill-video-acquis.html`, `skill-video-sans.html` | The page of a skill as it is today, with « Voir la démo CrossFit (YouTube) » under the set to reach: available, locked, achieved; and a skill without a video, which shows nothing. The link opens YouTube in a new tab, so a level not saved yet is kept; here it stays on the page, since a mockup holds no external address | #1029, #1030 |
| `skills-tree.html`, `skills-tree-pushing.html`, `-inversion`, `-core`, `-legs`, `-rope` | Tree view, one skillset per page, Tirage first | #41 |
| `skills-tree-map.html` | The whole tree, 34 skills and 30 links, for wide screens | #41 |

### Android app

| File | Shows | Issues |
| --- | --- | --- |
| `notification-seance.html` | The Android notification of a run: every state, the locked phone, the status bar chip, before Android 16. Android draws it, so the page settles its content, buttons and alerts only; `assets/notification-seance.css` imitates a phone and goes nowhere else. | #1037, #1046 |

### Offline and back online (proposal)

| File | Shows | Issues |
| --- | --- | --- |
| `offline-board.html` | All the states below side by side | #196 |
| `offline-home.html`, `online-home.html` | Offline and back online | #196 |
| `offline-sessions.html`, `offline-unavailable.html` | Reading offline; a page that is not on the phone | #191, #193 |
| `offline-pending.html`, `offline-outbox.html`, `online-sending.html`, `online-sent.html`, `online-signin.html` | Unsent entries and their sending | #195, #196 |

The owner chose the banner over a discreet pill (2026-12-13). Its styles are in `assets/mockup.css` until #196 moves them into the design system.

### Deferred: paste a workout as text

The owner has deferred workout-text parsing. These six pages are kept as a record and are linked only from the "Deferred" group of the gallery; no other mockup links to them and the session form has no "paste" entry point.

| File | Shows | Issues |
| --- | --- | --- |
| `session-paste.html` | Text entry inside a part | #45 |
| `session-paste-review.html` | Review: AMRAP recognised | #45 |
| `session-paste-review-missing.html` | Review: EMOM, result missing | #45, #47 |
| `session-paste-review-overcap.html` | Review: For Time, time over the cap | #45, #46 |
| `session-paste-review-fallback.html` | Review: Free-form fallback | #45 |
| `session-paste-confirmed.html` | Form after confirming, missing result flagged | #45, #47 |

No mockup: epic #5 and its stories (#7 to #15, #49), #44 (closed), and the platform tasks without a screen. There is no "signed out" page: after sign-out the browser is on the Keycloak login. A generic "not found" page (404) is not drawn.

## Design spec

### Flows

- **Log a session.** Séances, "Nouvelle séance", fill the date and the first part, optionally add parts by tapping a type, "Enregistrer la séance", land on the detail.
- **Record a max.** PRs (or a lift page), "Enregistrer un max", lift, 1RM / 3RM / 5RM, load, date, "Enregistrer le max", land on the lift page with the feedback message and the matching tab open.
- **Mark a skill.** Skills (the tree) or the home page, open the skill, "Acquis aujourd'hui": one tap. "Autre date ou une note" opens the date and note form on the same page. A locked skill adds one confirmation page.

### Sample data

One sample athlete, Enzo MUZART, on Friday 4 December 2026. 47 sessions, 9 lifts with records, 20 of 34 skills achieved. The same session (Thursday 3 December, five parts) is used by the list, the detail, the edit form, the error state and the delete confirmation.

### Vocabulary chosen (French)

| Meaning in the stories | Displayed |
| --- | --- |
| Sessions, New session | Séances, Nouvelle séance |
| Part, Add part | Partie, Ajouter une partie |
| Free-form, Strength | Libre, Force |
| Finished, Capped | Terminé, Cap atteint |
| Completed all intervals, Failed, Completed (score) | Tous tenus, Échec, Tenu |
| intervals (score) | "6/10 intervalles @ 60 kg" |
| Add set, set | Ajouter une série, série |
| Record a rep-max | Enregistrer un max |
| Lifts | Lifts |
| Achieved, Available, Locked | Acquis, Disponible, Verrouillé |
| Mark as achieved | Marquer comme acquis |
| Skillsets | Tirage, Poussée et anneaux, Inversion, Gainage, Jambes, Corde |
| Sign out, Profile | Se déconnecter, Profil |

The athlete is addressed as "tu". Sentences avoid gendered agreement where possible. The full rules (punctuation and no-break spaces, date formats, numbers, plurals) are in [voice and copy](../design-system/content/voice-and-copy.md).

### Key messages

- New PR: "Nouveau PR ! 3RM · 97,5 kg. +2,5 kg par rapport à ton ancien PR (95 kg, 2 oct. 2026)." For a first record on a lift and rep count, the same block without the gain line: "Nouveau PR ! 1RM · 60 kg. C'est ton premier 1RM enregistré sur ce lift."
- Not the current PR: "Record enregistré : 5RM à 85 kg. Ce n'est pas ton PR actuel, qui reste à 87,5 kg (18 sept. 2026)."
- Backdated past PR: the same, plus "C'était ton PR à cette date : il apparaît comme ancien PR dans l'historique."
- Future date: "La date ne peut pas être dans le futur. Aujourd'hui : 4 décembre 2026."
- Time over the cap: "Le temps (18:42) dépasse le time cap (15:00). Corrige le temps ou le cap, ou choisis « Cap atteint »."
- Duplicate lift: "« Back squat » existe déjà dans le catalogue."
- Locked skill: "Ce skill est verrouillé : il te manque 2 prérequis" then "Tu peux le marquer quand même [...] Les prérequis ne seront pas modifiés".
- 403: "Tu n'as pas accès à Chalker". Sign-in: "Connexion indisponible".

### States covered

Empty (sessions, PR board, lift without record, filter without match, no achieved skill), filled, validation error (session, record, duplicate lift), success feedback (new PR, lift added, skill marked), neutral feedback (not the current PR), confirmation (three deletions or removals, one locked skill), unavailable actions (move at the ends, remove the only part or set, add a part at 10, "Cap atteint" without a cap), long content (a four-group Strength summary, three-line skill names).

Loading states are not drawn: every interaction is a page load or a form post, and the browser's own progress indication applies. When htmx swaps a region, the button that was pressed shows the busy state of the design system (see its actions page); no mockup page draws it, the specimens do.

### Accessibility

The binding rules are in the design system's [accessibility page](../design-system/foundations/accessibility.md). What the mockups do with them:

- Target: WCAG 2.2 AA plus the house rules. Contrast is computed from the tokens by the check script.
- One `h1` per page; sections have headings; lists are lists; the PR cells are definition lists; the sets are a table with headers.
- Every input has a `<label>`, or an `aria-label` where a visible label would repeat (the minutes and seconds of a duration, the reps and load of set N). Groups are `<fieldset>` with `<legend>`.
- Hints and error messages are tied to their field with `aria-describedby`; invalid fields carry `aria-invalid`. The error summary has `role="alert"`, links to each field, and should receive focus when the page loads.
- Focus is always visible: 3 px ring, 2 px offset. A skip link leads to the content. Focus order follows the document: navigation, content, action bar.
- Every control, the wordmark, back links and jump links included, is at least 48 px tall.
- Icon-only buttons (move up, move down, remove, remove a set, filter) have an accessible name and a `title`.
- Current page in the navigation and the current tab use `aria-current`.
- Tree nodes are links named "skill: state". The scrolling container is focusable and labelled so that it can be panned from the keyboard. The links between skills are decorative for assistive technology; the same information is on each skill page ("Prérequis", "Mène à"), whose mini-tree nodes are links whose text ends with the state word, hidden on screen.
- Feedback messages after a save use `role="status"`.

### Movements and the session muscle map (added 2026-12-06)

Seven pages for #60, #61 and #62. They were generated from `session-edit.html` and a session detail mockup since removed and checked with `check.pl`. They were not rendered in a browser: none could be installed in the authoring environment. Choices made while drawing:

- The picker sits inside the part, under its movement list, and is opened, searched, filled and closed by structural buttons of the session form, like adding a part or a set (rule: the session form is one form). Nothing typed elsewhere is lost. With htmx, these buttons swap only the picker card.
- Groups are the design system's new choice groups: native `<details>`, closed while browsing, opened by a search. The three groups the box uses, in order: Cardio, Gym, Haltéro (the loaded movements and every lift), then Autres mouvements (owner, 2026-12-06).
- The search ignores case, hyphens and spaces (owner, 2026-12-06): « pull up » finds Pull-up.
- A movement already in the part stays visible in its group, checked and unavailable, instead of disappearing.
- Adding a missing movement is offered only after a search without a match, pre-filled with the search, and adds the movement to the part at once.
- The session's muscle card comes after the parts, with the lift page's markup. Its levels follow ADR 0014 (each part counts once, levels relative to the session); on the sample session, quadriceps, glutes, lower back and trapezius are principal and triceps support.

## Interpretations and points beyond the acceptance criteria

Each is a choice made while drawing, for the product owner or the developer to confirm.

Shell

1. **Home page content.** Settled by the owner on 2026-12-05: the home page is the athlete's dashboard. In the MVP (#53, milestone M2 Home page) it showed the date, the display name and blank slots; since #168 it shows the skill progress instead of the slots, and #52 adds metrics later. There is no "Nouvelle séance" action, no last sessions and no shortcuts on it: session logging comes after the MVP (M3). The navigation keeps its four tabs; a tab whose feature is not built yet opens a blank page with only its title (`section-blank.html`), which its feature's story later replaces.
2. **Navigation.** Four destinations; "Lifts" is reached from the PR board, not from the tab bar. The home page is reached by the wordmark.
3. **403 page** does not show the account name, to stay clear of "no application data is returned".
4. **Sign-in unavailable** is also proposed for a rejected callback (wrong or missing state, #17).

Sessions

5. **Summary format.** "AMRAP 12:00, 5+12" is drawn as a type tag carrying the duration or cap, then the score, not as a comma-separated sentence. An EMOM shows its total duration in the tag.
6. **Adding a part** is one tap on a type button ("AMRAP", "For Time", "EMOM", "Force", "Libre"), which adds the part with that type. #38 says "a new part is added and I can choose its type": the type can still be changed in the part ("Type" select and "Changer").
7. **"Changer" button.** The type select needs a submit button to work without script. With htmx the change can be sent on selection and the button hidden.
8. **Changing type** should keep the workout text. Not stated in the stories.
9. **Removing a set** is offered (cross button per set, unavailable when there is one set). #43 only mentions adding.
10. **"Cap atteint" without a cap** is drawn as a disabled radio with a hint, which is what the server renders when the cap is empty. See "Awkward on a phone" below.
11. **Conditional fields** (time or reps, intervals completed) are hidden by CSS while their option is not selected. The server must ignore or clear a hidden field's value (a time typed, then "Cap atteint" chosen).
12. **Error summary** at the top of a refused form, in addition to the message next to each field that the criteria ask for.
13. **Notes and part note** are shown on the detail page; Strength sets are shown grouped as in the summary.
14. **Pagination** is a link to the next 20 with "Séances 1 à 20 sur 47". The total count is an addition.
15. **Bounds used**: For Time cap 0:01 to 120:00, finishing time up to 599:59, EMOM load up to 500 kg (confirmed by the owner during this pass).

PRs

16. **Board layout.** One card per lift with the name above three cells (1RM, 3RM, 5RM), not a four-column table, so that all three "columns" fit at 360 px with a readable load and a full date (`14/11/2026`).
17. **Lift selection** when recording is a native select of the catalogue, pre-selected when coming from a lift page. The catalogue page ("Lifts") is for browsing, filtering and adding.
18. **No author on lifts**, by the owner's decision during this pass; this differs from the third criterion of #27 as it was written.
19. **Filter without match** pre-fills the "add a lift" form with the typed text.
20. **Lift history order.** Heaviest first, then by date, oldest first among equal loads, so that the top row is always the current PR (the earliest of the heaviest, as on the board). This follows the owner's decision and replaces "newest first" in #36 as it was written.
21. **Current PR and past PRs.** Top row: "PR actuel" with a star, yellow tag, larger load and a yellow left edge. Records that were a PR on their day: outlined "Ancien PR" tag. Both show the gain over the previous PR, or "premier record".
22. **Where the feedback appears.** After saving, the athlete lands on the lift page, on the tab of the rep count just recorded, with the message on top.
23. **Editing a record** does not allow changing the lift (not in the list of #40).
24. **A lift page for a lift without records** exists (reached from the catalogue).

Skills

25. **State words**: Acquis, Disponible, Verrouillé. **Skillset names**: Tirage, Poussée et anneaux, Inversion, Gainage, Jambes, Corde.
26. **Marking happens on the skill page, in one tap**: "Acquis aujourd'hui" marks the skill with today's date. Another date or a note is behind "Autre date ou une note", a `details` on the same page, open again after a refused value. A locked skill shows a warning and leads to the confirmation page, which repeats the date and note.
27. **After marking**, the message names the skills that became available.
28. **Tree layout.** The tree view draws one skillset at a time (ADR 0023): 320 units wide, at most three columns, nodes 98 by 92 px with 13 px labels wrapped at 12 characters per line. In "Tirage", "Strict pull-up" sits one row lower than its rank requires, to stay within three columns. The whole tree (ten columns, 1876 by 780 px) is offered on wide screens. Both need a placement in the seed file.
29. **Link style in the tree**: solid from an achieved skill, dashed from a skill not yet achieved. Not asked by #41.
30. **Switching skillset** is a set of links, one URL per skillset, drawn as progress rings in two swipeable groups of three. The whole tree keeps its "jump to a skillset" fragment links.
31. **Legend** of the three states on the tree.
32. **The home page has one section per area**, Skills first, PRs and sessions to follow. Skills is one tile per skillset: its ring, "Ton niveau" (the achieved skills that no achieved skill follows), then "À travailler" (the available ones), as bulleted lines; the overall count and the latest unlocks are gone (#168, #176).
33. **The skill page draws its neighbourhood as a mini-tree**: prerequisites, the skill, what it leads to, in three columns that fit 360 px (at most two prerequisites and three next skills in the seed). Each node has the colour of its own skillset, locked included (a dashed border in that colour), and a skill of another skillset also writes its skillset name. The "depuis le" date of an achieved prerequisite is on its own page only.

## Awkward on a phone, or with server-rendered forms

- **"Capped is not selectable without a cap" (#32).** The cap and the result are in the same form. Without a round trip the server cannot know a cap has just been typed, so a radio rendered as disabled stays disabled. Proposed: the first-party script enables it as soon as a cap is typed; without script the radio is rendered enabled and the save is refused with a message on the cap. The literal criterion holds only with the script.
- **EMOM total (#33)** is exact only after a round trip; the script refreshes it while typing, as the architecture foresees.
- **A lift missing while filling a Strength part (#43, #27).** Adding it means leaving the session form, which loses what was typed, since the server keeps no draft. Options: an "add a lift" field inside the Strength part as one more round trip of the same form, or accept the loss.
- **The whole tree on a phone (#41)** is 1876 px wide, more than five screens of sideways scrolling. The phone therefore gets one skillset at a time; "Poussée et anneaux" shows Chest-to-bar pull-up as a reference to "Tirage".
- **Ten parts with Strength sets (#38, #43)** make a very long form on a phone. Collapsing parts would need script or more round trips; not proposed.
- **PR board with long custom lift names (#27, up to 60 characters)**: the name wraps above its cells; fine in the card layout, it would not fit in a table.

## Open questions

- "Cap atteint" without script, and adding a lift from inside the session form: which option above? (product owner, architect)
- Tree: with one skillset per page, is "the whole tree is reachable by scrolling" (#41) still the right wording of the criterion? (product owner)

## What was checked

By script (`perl ../design-system/review/check.pl`, which covers these pages and the specimens; its output is quoted in the design system README): every class used is defined in a linked stylesheet and no retired class name is left; every `href`, `src`, `action` and `formaction` resolves to an existing file and every fragment to an existing id; no external URL; no duplicate id; every `for`, `aria-labelledby` and `aria-describedby` points to an existing id; every input, select, textarea, button and link has an accessible name; no `style` attribute, `<style>` block, inline handler or script body; one `h1` per page; the inline icon sprites are exact copies of the canonical sprite; contrast ratios of the documented token pairs in both themes.

The same script checks that tags open and close in order.

Re-checked by hand after the move: every page is linked from the gallery; no page outside the deferred group links to a deferred page. Checked by the first-pass script only (it was not kept): attributes quoted.

Not checked: rendering. No browser was available, neither for the first pass nor for the move onto the design system. Layout at 320 and 360 px, the dark theme, the `:has()` rules, the sticky bars, the theme preview, the SVG tree and the display font (its loading from the stylesheet, its metrics in the tight layouts, and whether the subset kept tabular figures) have been reasoned about and sized by calculation but not seen. The list of what to look at first is "To confirm in a browser" in the [design system README](../design-system/README.md#to-confirm-in-a-browser).
