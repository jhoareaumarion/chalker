# Chalker UI mockups

Static HTML mockups of the Chalker screens, drawn before any application code exists. They show how each screen looks and behaves from the athlete's side: layout, states, and the French copy. They are illustrations, not application code: nothing here is imported by the application, and the markup is a guide, not a template to copy verbatim.

Status: first pass, 2026-12-04. Not rendered in a browser by the author (no browser was available in the authoring environment); see [What was checked](#what-was-checked).

## How to open them

Open `index.html` straight from the file system. There is no build step and no network request: the display font is a local file.

- `index.html` is the gallery: every page, grouped by area, with the issues it illustrates.
- To see the phone layout, narrow the window to 360 px or use the browser's device toolbar. Above 800 px the bottom tab bar moves into the top bar.
- The pages follow the system light or dark setting. The three buttons on the gallery force a theme for all mockup pages in that browser; this is a reviewing tool, not part of the design.
- Links, buttons and forms lead to the mockup of the next state. Forms use `GET` so that this works from files; in the product every change of state is a `POST` with an antiforgery token. Nothing is stored.

## Files

```
index.html            gallery (English)
README.md             this file
assets/chalker.css    the one stylesheet: tokens, layout, components, skill tree, mockup chrome
assets/mockup.js      mockup-only: the gallery's theme preview. Not part of the design.
assets/fonts/         the display font (WOFF2), its licence (OFL.txt) and its provenance (README.md)
*.html                one page per screen or state (French UI)
```

Icons are inline SVG symbols repeated at the top of each page, because a shared sprite file referenced with `<use>` does not load from `file://` in Chromium. In the product they can be one self-hosted sprite.

Things that exist only for the mockups and must not reach the product: the black `mock-bar` strip at the top of each page, the dashed `mock-note` boxes, every `.mock-*` and `.gallery*` class, and `assets/mockup.js` with the `data-theme` attribute.

The pages were produced with a throwaway script that is not kept in the repository; the shell markup is therefore repeated in each file. Edit the files by hand.

## Rules the mockups follow

From `docs/explanation/architecture.md`, "Rules for the user interface":

- Every screen is a complete page with its own URL. Interactions are links and form submissions.
- No inline script, no event-handler attribute, no `style` attribute, no `<style>` block. One linked stylesheet, one linked script.
- Nothing from another origin: one display font file shipped with the app, system fonts for the rest, inline SVG icons.
- Native form controls only: `type="date"`, text inputs with `inputmode="numeric"` or `inputmode="decimal"`, radio buttons, selects, textareas.
- Validation is shown by the server after a submit. Forms carry `novalidate` so the browser does not show its own messages (the `max` on date inputs only greys out future days in the native picker).
- Deleting, removing an achievement and marking a locked skill are confirmation pages, not script dialogs.
- The session form is one form; add, remove, move, change type and add a set are submit buttons that return the same form.
- Sign-out is a button in a form.
- The skill tree is static SVG with links, panned by native scrolling.
- `lang="fr"`, French dates, decimal comma, kilograms; AMRAP, EMOM, For Time, Rx, Scaled, PR, 1RM, 3RM, 5RM and lift and skill names stay in English.

## Design principles

1. **Chalk and floor tape.** The look comes from the box, not from an admin template: a chalk-dust page (light) or a slate board (dark), ink-thick borders, and one accent, floor-tape yellow, kept for the primary action, the current PR and the brand stripe under the top bar. Headings, buttons, tags and scores use Barlow Condensed Bold, in capitals for labels, like a stencilled rig or a whiteboard header.
2. **Thumbs first.** Every control is at least 48 px high. The primary action of a screen sits at the bottom, within reach of one thumb: a sticky bar above the tab bar on lists, and a sticky "save" bar on forms.
3. **Focused tasks.** Forms and confirmations drop the tab bar and show only a back link ("Annuler") and the action bar, so there is one way forward and one way out.
4. **Numbers are the content.** Scores and loads are the largest text on a card, in tabular figures. Numeric fields bring up the numeric or decimal keypad and are 18 px or more, which also avoids the zoom-on-focus of iOS.
5. **Never colour alone.** Each state has a word and an icon or shape as well as a colour: skill states (tick in a filled disc, target in an outlined disc, padlock in a dashed disc, plus the words), Rx (solid outline) and Scaled (dashed outline), "PR actuel" (star, yellow tag, larger load, tape edge) against "Ancien PR" (outlined tag), the selected segment of a radio group (inverted, with a tick), errors (icon, text, thicker border).
6. **The server is the source.** Nothing in the design needs a script. Fields that depend on a radio choice (scaling note, finishing time or reps at the cap, intervals completed) are revealed with a CSS `:has()` rule; a browser without `:has()` shows them all, which is still a correct form.

## Tokens

All tokens are CSS custom properties at the top of `assets/chalker.css`. The project had no design system; this set is new and small on purpose.

### Colour

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `--bg` | `#f3efe6` | `#131719` | page |
| `--surface` | `#fffdf8` | `#1d2326` | cards, inputs, bars |
| `--ink` | `#15181a` | `#f2efe6` | text |
| `--ink-2` | `#4a5157` | `#b7bcb8` | secondary text, locked state |
| `--line` | `#15181a` | `#9aa19e` | borders of cards and controls |
| `--line-soft` | `#cfc8b8` | `#3a4246` | decorative separators only |
| `--accent` / `--on-accent` | `#ffd400` / `#15181a` | same | primary button, current PR, brand stripe |
| `--inverse-bg` / `--inverse-ink` | `#15181a` / `#fffdf8` | `#f2efe6` / `#15181a` | type tags, selected segment, achieved skill |
| `--ok` / `--ok-bg` | `#136b3a` / `#dff2e3` | `#7ee19a` / `#173a25` | success message |
| `--danger` / `--danger-bg` | `#b3261e` / `#fbe4e1` | `#ff9a90` / `#4a1c19` | errors, destructive actions |
| `--warn-bg`, `--info-bg` | `#fff3bf`, `#e6ecf2` | `#3d3400`, `#22303b` | warning and information messages |
| `--focus` | `#0b57d0` | `#8fc7ff` | focus ring, 3 px with 2 px offset |

Computed contrast ratios (WCAG formula): body text 15.5:1 light and 15.7:1 dark; secondary text at least 7.0:1; text on the accent 12.5:1; error text at least 5.3:1 on every background it sits on; control borders and the focus ring at least 5.5:1 against the page. All text pairs pass AA (4.5:1) and all non-text pairs pass 3:1.

### Type

Two families. The decision was delegated to the designer by the owner.

- **Display: Barlow Condensed Bold, self-hosted.** Headings, buttons, tags, tab labels, scores and loads. One WOFF2 file, one weight (700), Latin subset, 22 KB, SIL Open Font License 1.1. File, licence text, source and checksum are in `assets/fonts/`.
- **Body: the system font** (`system-ui` stack). Paragraphs, hints, field labels and everything typed into a field. No download, and it is the face each phone renders best at small sizes.
- **Monospace** (system) only for mockup notes.

Why ship a display font. The identity of Chalker rests on the condensed capitals and the large condensed numbers. With system fonts only, there is no condensed face that exists on both iOS and Android: an iPhone would show Avenir Next Condensed, most Android phones would fall back to regular-width Roboto, and the two would not look like the same product. Width matters for layout too: the PR board fits three loads such as "102,5 kg" across 360 px because the digits are narrow. Barlow Condensed was chosen because its design is taken from road signs and number plates, lettering made to be read at a glance, which is the situation of a phone held at arm's length between two sets; it has every French accent and a tabular-figures feature, and its licence allows shipping it in a public repository.

What it costs, and how the cost is kept low.

- 22 KB once, then cached. The product should serve `/assets/fonts/` with a long, immutable cache lifetime and add `<link rel="preload" as="font" type="font/woff2" crossorigin>` to the layout so the file is requested with the stylesheet. The mockups have no preload because it does not work from `file://`.
- `font-display: swap`: text is never invisible. Until the file arrives, the old condensed system stack is used as fallback (it stays in `--font-display` after Barlow), so the swap is small on iOS and a visible width change on Android, on the first visit only.
- One weight. Every display use is weight 700; the stylesheet has no other weight for this family, so the browser never fakes a bolder one.
- Body text is not a web font, so reading and typing never wait for a download.
- Maintenance: one binary file and its licence in the repository; no update is expected (the family has been stable since 2020).

The alternative, system fonts only, costs nothing to download and cannot flash, but gives up a consistent identity and makes the tight numeric layouts depend on whichever fallback a phone has. A second weight or a body font was considered and rejected: more bytes for no gain in legibility.

The default digits of Barlow Condensed are proportional. Wherever numbers are compared or stacked (scores, loads, dates in lists, counts) the stylesheet sets `font-variant-numeric: tabular-nums`.

Content-Security-Policy: `default-src 'self'` already allows a font served by the app itself; no directive has to change.


| Token | Size | Use |
| --- | --- | --- |
| `--text-xs` | 13 px | tags, captions, tab labels |
| `--text-sm` | 15 px | hints, secondary lines |
| `--text-md` | 16 px | body |
| `--text-lg` | 18 px | inputs, buttons |
| `--text-xl` | 22 px | section headings |
| `--text-2xl` | 28 px (36 px from 800 px wide) | page title |
| `--text-score` | 36 px | scores and loads |

### Spacing and shape

Spacing: `--s1` 4, `--s2` 8, `--s3` 12, `--s4` 16, `--s5` 24, `--s6` 32, `--s7` 48 px. Radius 10 px (6 px for tags). Borders 2 px. Minimum touch target `--tap` 48 px; primary button 56 px. Content column up to 704 px, centred.

## Screens and the issues they illustrate

### Shell, navigation and access

| File | Shows | Issues |
| --- | --- | --- |
| `home.html` | Home after sign-in: display name, "Nouvelle séance", last sessions, two shortcuts | #17, #23 |
| `home-first.html` | Home with nothing logged (also what M0 delivers) | #17, #23 |
| `profile.html` | Display name, join date, sign-out button | #23, #20 |
| `access-denied.html` | 403 "no access" with sign-out button | #19 |
| `signin-unavailable.html` | Sign-in unavailable | #17 |

### Sessions

| File | Shows | Issues |
| --- | --- | --- |
| `sessions.html` | 20 sessions, per-part summaries, "next 20" | #30 and the summaries of #31, #32, #33, #38, #39, #43 |
| `sessions-empty.html` | Empty state | #30 |
| `session-detail.html` | Five parts in order, scores with levels, last modified, edit and delete | #26, #31, #32, #33, #34, #38, #39, #43 |
| `session-new.html` | Date pre-filled, one Free-form part | #26, #38 |
| `session-edit.html` | Five parts with move up, move down, remove | #34, #38, #43, #33, #32, #39 |
| `session-part-types.html` | Every part type and variant, at the 10-part maximum | #26, #31, #32, #33, #38, #39, #43 |
| `session-errors.html` | Refused save: summary, field messages, flagged parts | #26, #31, #32, #33, #38, #43 |
| `session-delete.html` | Delete confirmation | #34 |

### Rep-max PRs

| File | Shows | Issues |
| --- | --- | --- |
| `prs.html`, `prs-empty.html` | PR board and its empty state | #35 |
| `lifts.html`, `lifts-filtered.html`, `lifts-no-match.html` | Catalogue, filter, no match | #25, #27 |
| `lift-add-duplicate.html`, `lift-added.html` | Add a lift: refused duplicate, success | #27 |
| `pr-record.html`, `pr-record-errors.html` | Record a rep-max and its validation errors | #28 |
| `pr-saved-new.html` | Feedback: new current PR | #28, #36 |
| `pr-saved-not-pr.html` | Feedback: saved, not the current PR | #28, #36 |
| `pr-saved-backdated.html` | Feedback: backdated record that is a past PR | #28, #36 |
| `lift.html` | Lift history: current PR, past PRs, gains | #36, #40 |
| `pr-edit.html`, `pr-delete.html` | Edit a record, delete confirmation | #40 |

### Skill tree

| File | Shows | Issues |
| --- | --- | --- |
| `skills.html`, `skills-first.html` | List by family with states and progress; new athlete | #29, #42 |
| `skill-available.html` | Available skill with "mark as achieved" | #29, #37 |
| `skill-locked.html`, `skill-locked-confirm.html`, `skill-marked-locked.html` | Locked skill, confirmation, result | #29, #37 |
| `skill-marked.html` | After marking: achieved and what it unlocked | #37 |
| `skill-achieved.html`, `skill-edit.html`, `skill-remove-confirm.html` | Achieved skill, change date or note, remove | #37 |
| `skills-tree.html` | Tree view with the 27 skills and 21 links | #41 |

### Deferred: paste a workout as text

The owner has deferred workout-text parsing. These six pages are kept as a record and are linked only from the "Deferred" group of the gallery; no other mockup links to them and the session form has no "paste" entry point.

| File | Shows | Issues |
| --- | --- | --- |
| `session-paste.html` | Text entry inside a part | #45 |
| `session-paste-review.html` | Review: AMRAP recognised, with Rx | #45, #48 |
| `session-paste-review-missing.html` | Review: EMOM, result missing | #45, #47 |
| `session-paste-review-overcap.html` | Review: For Time, time over the cap | #45, #46 |
| `session-paste-review-fallback.html` | Review: Free-form fallback | #45, #48 |
| `session-paste-confirmed.html` | Form after confirming, missing result flagged | #45, #47 |

No mockup: epic #5 and its stories (#7 to #15, #49), #44 (closed), and the platform tasks without a screen. There is no "signed out" page: after sign-out the browser is on the Keycloak login. A generic "not found" page (404) is not drawn.

## Design spec

### Flows

- **Log a session.** Séances, "Nouvelle séance", fill the date and the first part, optionally add parts by tapping a type, "Enregistrer la séance", land on the detail.
- **Record a max.** PRs (or a lift page), "Enregistrer un max", lift, 1RM / 3RM / 5RM, load, date, "Enregistrer le max", land on the lift page with the feedback message and the matching tab open.
- **Mark a skill.** Skills (list or tree), open the skill, "Marquer comme acquis" on the skill page itself. A locked skill adds one confirmation page.

### Sample data

One sample athlete, Enzo MUZART, on Friday 4 December 2026. 47 sessions, 9 lifts with records, 13 of 27 skills achieved. The same session (Thursday 3 December, five parts) is used by the list, the detail, the edit form, the error state and the delete confirmation.

### Vocabulary chosen (French)

| Meaning in the stories | Displayed |
| --- | --- |
| Sessions, New session, Untitled session | Séances, Nouvelle séance, Séance sans titre |
| Part, Add part | Partie, Ajouter une partie |
| Free-form, Strength | Libre, Force |
| Finished, Capped | Terminé, Cap atteint |
| Completed all intervals, Failed, Completed (score) | Tous tenus, Échec, Tenu |
| intervals (score) | "6/10 intervalles @ 60 kg" |
| Add set, set | Ajouter une série, série |
| Level, scaling note | Niveau, Note de scaling |
| Record a rep-max | Enregistrer un max |
| Lifts | Lifts |
| Achieved, Available, Locked | Acquis, Disponible, Verrouillé |
| Mark as achieved | Marquer comme acquis |
| Families | Tirage, Poussée et anneaux, Handstand, Gainage, Jambes, Corde |
| Sign out, Profile | Se déconnecter, Profil |

The athlete is addressed as "tu". Sentences avoid gendered agreement where possible.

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

Loading states are not drawn: every interaction is a page load or a form post, and the browser's own progress indication applies. If htmx swaps are added, the button that was pressed should show a busy state; that is left to the implementation.

### Accessibility

- Target: WCAG 2.2 AA. Contrast is computed from the tokens (see above).
- One `h1` per page; sections have headings; lists are lists; the PR cells are definition lists; the sets are a table with headers.
- Every input has a `<label>`, or an `aria-label` where a visible label would repeat (the minutes and seconds of a duration, the reps and load of set N). Groups are `<fieldset>` with `<legend>`.
- Hints and error messages are tied to their field with `aria-describedby`; invalid fields carry `aria-invalid`. The error summary has `role="alert"`, links to each field, and should receive focus when the page loads.
- Focus is always visible: 3 px ring, 2 px offset. A skip link leads to the content. Focus order follows the document: navigation, content, action bar.
- Icon-only buttons (move up, move down, remove, remove a set, filter) have an accessible name and a `title`.
- Current page in the navigation and the current tab use `aria-current`.
- Tree nodes are links named "skill: state". The scrolling container is focusable and labelled so that it can be panned from the keyboard. The links between skills are decorative for assistive technology; the same information is on each skill page ("Prérequis", "Mène à").
- Feedback messages after a save use `role="status"`.

## Interpretations and points beyond the acceptance criteria

Each is a choice made while drawing, for the product owner or the developer to confirm.

Shell

1. **Home page content.** No story defines it beyond showing the display name. The mockup adds "Nouvelle séance", the two last sessions and two shortcuts (PR count, skill progress). Dropping them leaves the name and the primary action.
2. **Navigation.** Four destinations; "Lifts" is reached from the PR board, not from the tab bar. The home page is reached by the wordmark.
3. **403 page** does not show the account name, to stay clear of "no application data is returned".
4. **Sign-in unavailable** is also proposed for a rejected callback (wrong or missing state, #17).

Sessions

5. **Summary format.** "AMRAP 12:00, 5+12, Rx" is drawn as a type tag carrying the duration or cap, the score, then the level tag, not as a comma-separated sentence. An EMOM shows its total duration in the tag.
6. **Adding a part** is one tap on a type button ("AMRAP", "For Time", "EMOM", "Force", "Libre"), which adds the part with that type. #38 says "a new part is added and I can choose its type": the type can still be changed in the part ("Type" select and "Changer").
7. **"Changer" button.** The type select needs a submit button to work without script. With htmx the change can be sent on selection and the button hidden.
8. **Changing type** should keep the workout text. Not stated in the stories.
9. **Removing a set** is offered (cross button per set, unavailable when there is one set). #43 only mentions adding.
10. **"Cap atteint" without a cap** is drawn as a disabled radio with a hint, which is what the server renders when the cap is empty. See "Awkward on a phone" below.
11. **Conditional fields** (scaling note, time or reps, intervals completed) are hidden by CSS while their option is not selected. The server must ignore or clear a hidden field's value (a scaling note typed, then Rx chosen).
12. **Error summary** at the top of a refused form, in addition to the message next to each field that the criteria ask for.
13. **Notes, scaling note and part note** are shown on the detail page; Strength sets are shown grouped as in the summary.
14. **Pagination** is a link to the next 20 with "Séances 1 à 20 sur 47". The total count is an addition.
15. **Bounds used**: For Time cap 0:01 to 120:00, finishing time up to 599:59, EMOM load up to 500 kg (confirmed by the owner during this pass).

PRs

16. **Board layout.** One card per lift with the name above three cells (1RM, 3RM, 5RM), not a four-column table, so that all three "columns" fit at 360 px with a readable load and a full date (`14/11/2026`).
17. **Lift selection** when recording is a native select of the catalogue, pre-selected when coming from a lift page. The catalogue page ("Lifts") is for browsing, filtering and adding.
18. **No author on lifts**, by the owner's decision during this pass; this differs from the third criterion of #27 as it was written.
19. **Filter without match** pre-fills the "add a lift" form with the typed text.
20. **Lift history order.** Heaviest first, then by date, oldest first among equal loads, so that the top row is always the current PR (the earliest of the heaviest, as on the board). This follows the owner's decision and replaces "newest first" in #36 as it was written.
21. **Current PR and past PRs.** Top row: "PR actuel" with a star, yellow tag, larger load and a tape edge. Records that were a PR on their day: outlined "Ancien PR" tag. Both show the gain over the previous PR, or "premier record".
22. **Where the feedback appears.** After saving, the athlete lands on the lift page, on the tab of the rep count just recorded, with the message on top.
23. **Editing a record** does not allow changing the lift (not in the list of #40).
24. **A lift page for a lift without records** exists (reached from the catalogue).

Skills

25. **State words**: Acquis, Disponible, Verrouillé. **Family names**: Tirage, Poussée et anneaux, Handstand, Gainage, Jambes, Corde.
26. **Marking happens on the skill page**: the date and note form is on the page, no intermediate screen. A locked skill shows a warning and leads to the confirmation page, which repeats the date and note.
27. **After marking**, the message names the skills that became available.
28. **Tree layout.** Ten columns in six family groups, five ranks, 1720 by 568 px, nodes 144 by 66 px with 13 px labels wrapped at 12 characters per line. Columns within "Tirage" are ordered so that Chest-to-bar pull-up is next to the "Poussée et anneaux" column, which keeps the cross-family link short. This needs the `place` hint foreseen in the data model.
29. **Link style in the tree**: solid from an achieved skill, dashed from a skill not yet achieved. Not asked by #41.
30. **"Jump to a family" links** above the tree scroll its container to that family. Not asked by #41; they are plain fragment links.
31. **Legend** of the three states on both the list and the tree.

## Awkward on a phone, or with server-rendered forms

- **"Capped is not selectable without a cap" (#32).** The cap and the result are in the same form. Without a round trip the server cannot know a cap has just been typed, so a radio rendered as disabled stays disabled. Proposed: the first-party script enables it as soon as a cap is typed; without script the radio is rendered enabled and the save is refused with a message on the cap. The literal criterion holds only with the script.
- **EMOM total (#33)** is exact only after a round trip; the script refreshes it while typing, as the architecture foresees.
- **A lift missing while filling a Strength part (#43, #27).** Adding it means leaving the session form, which loses what was typed, since the server keeps no draft. Options: an "add a lift" field inside the Strength part as one more round trip of the same form, or accept the loss.
- **The tree at 360 px (#41)** is 1720 px wide: almost five screens of sideways scrolling. It meets the criterion (reachable by scrolling, legible without zoom), but the list is the practical view on a phone. A narrower drawing would need families stacked in bands, which departs from one global rank grid.
- **Ten parts with Strength sets (#38, #43)** make a very long form on a phone. Collapsing parts would need script or more round trips; not proposed.
- **PR board with long custom lift names (#27, up to 60 characters)**: the name wraps above its cells; fine in the card layout, it would not fit in a table.

## Open questions

- Home page: keep the shortcuts, or reduce to name and primary action? (product owner)
- "Cap atteint" without script, and adding a lift from inside the session form: which option above? (product owner, architect)
- Tree: is the wide single grid acceptable on phones, or should families stack? (product owner; the architect for the layout rule of ADR 0007)

## What was checked

By script, on every HTML file: tags balanced and attributes quoted (XML-style well-formedness); no `style` attribute, `<style>` block, inline handler, script body or external URL; every `href`, `src`, `action` and `formaction` resolves to an existing file and every fragment to an existing id; no duplicate id; every `for`, `aria-labelledby` and `aria-describedby` points to an existing id; every input, select, textarea, button and link has an accessible name; one `h1` per page; every page is linked from the gallery; no page outside the deferred group links to a deferred page; every class used exists in the stylesheet; the only `url()` in the stylesheet is the local font file, which exists, with its licence text beside it; contrast ratios of the token pairs in both themes.

Not checked: rendering. No browser was available, so layout at 360 px, the dark theme, the `:has()` rules, the sticky bars, the theme-preview script, the SVG tree and the display font (its loading from the stylesheet, its metrics in the tight layouts, and whether the subset kept tabular figures) have been reasoned about and sized by calculation but not seen. A visual pass in a browser at 360 px, in both themes, is the first thing to do before these mockups are accepted.
