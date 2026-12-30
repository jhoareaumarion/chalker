# Domain blocks

Specimen: [`../specimens/domain.html`](../specimens/domain.html). Styles: sections 4 and 5 of [`../css/chalker.css`](../css/chalker.css).

These blocks exist for sessions, PRs and skills only. They are compositions of the generic components; a new screen should try those first and add a domain block only when a layout is specific to its data.

## Session card

Specimen: [`../specimens/app-components.html`](../specimens/app-components.html#s-session-link).

**Session card that leads to its page (#557).** `li.card.card-link.session-fold` holding `div.session-head`: the title in `h2.item-title` with a stretched link (date visually hidden), an optional `.tag` ("Planifiée", "À noter") and a chevron pointing to the side (`.session-head-chev`). Under it the score band and the `part-tiles`. No menu, no button: the actions live on the session page.

**Parts on the page of a session.** Specimen: [`../specimens/app-components.html`](../specimens/app-components.html#s-parts). One `section.card` per part: its title, then the lift and its sets, or `ul.movement-lines`.

**Foldable card, replaced by the one above.** No page uses it any more, but the parts below that both cards share (the tiles, the figures) still hold. A `li.card.session-fold` in the list of sessions, holding a `details`. Its `summary` is the only one that opens the card: the types and durations of its parts in `h2.item-title` (the date follows, visually hidden) and a chevron (`.session-fold-chev`).

- **Closed** (#402): `div.session-fold-lines` under the card head, one `section.part-tiles` per part. Its `p.part-label` holds the title of the part (`.part-kind`) and its score on the right (`.parts-summary-score`); the lines of its workout text come next (`ul.part-written`); then `ul.tiles`, one `li.tile` per movement, scrolling sideways when they do not fit. A tile is 5.75 rem wide: the [figure](figure-pictogram.md) at 52 px, the name (`.tile-name`, one line), the sets or reps (`.tile-scheme`: "5 × 5", "12", "400 m"; in a Renfo, a movement done one side after the other has « par bras » or « par jambe » under them, then its load where the tile shows one, one line each, #995) and, for a lift with a 1RM, the [effort pill](#effort-against-the-1rm-142-adr-0021) of its heaviest set. A `li.day-sep.eyebrow` heads the cards of a day, `.is-today` on today's.
  On a row that does not fit, the script adds the arrows of the [skillset tiles](#skillset-tiles) (`.picker-arrow` in `div.tiles-nav` with `data-tile-nav="fit"`, #450), each in a 2 rem column beside the row and as high as it, at any width: one tile per press, dimmed (`aria-disabled`) when there is no tile that way. A row that fits, or a page without script, has none.
  **The recap of a run** (#717; mockup [run-recap-tuiles](../../mockups/run-recap-tuiles.html)) uses the same row: each `li.card.stack-sm` of `#run-summary` holds the part's button (`.run-part-row`), a WOD's score, then `div.tiles-nav[data-tile-nav="fit"]` with its `ul.tiles`, built by the script after the screen is shown. A tile adds, after the scheme, `.small.muted` (« au lieu de X ») and `.tag`s: « Éch. », `.tag-modified` « Ajusté », `.tag-error` « Échec », « 1 passée », « 2 non faites », « 3 en réserve ». No effort pill.
- **Menu**: the `details.line-menu` of a movement line, at the top right of the card, in its own `div` so that the card's `details` stays the first; "Modifier" (not on a plan whose day has come), "Refaire un autre jour", "Supprimer" last, each with the session in a visually hidden suffix. The title leaves room for it.
- **Open** (`.session-fold-body`): one section per part, titled (`.session-fold-part`, visually hidden when there is one part), with its movements and its score centred (`.session-fold-score`). A movement line of `ul.movement-lines` is a `li.has-figure`: the figure at 40 px, then `.line-body`; the lift of a Strength part has its figure first in its `.lift-head`. The figures are references to symbols written once for the page.
- **Actions** (`.part-fold-actions`), under the card, only the one of the moment: "Faire la séance" and "Valider" for a plan whose day has come, "Noter l'effort" for a session just done, side by side at equal width.

### Effort against the 1RM (#142, ADR 0021)

Specimen: [`../specimens/domain.html`](../specimens/domain.html#s-effort).

On a Strength part, each lift with a 1RM on the session's date gets:

- **`.lift-head`**: the [figure](figure-pictogram.md) of the lift, its name as an `h3`, and on its right `p.lift-max` in secondary text: "1RM 140 kg", or "1RM ≈ 121 kg (3RM)" for an estimate. "≈" is `aria-hidden` and a visually hidden "estimé à" stands in for it. The brackets name the source. The value is rounded to 0.5 kg. When the line is too narrow, the 1RM wraps to the right on its own line.
- **`li.set-row`** in `ol.sets-view`: the set text, then the pill on the right. The pills line up in one column, so a ramp reads down the list.
- **`.effort`**, the pill: 5 rem wide, rounded, `--line` outline. It holds a `.effort-label` (icon + "71 %", ink on surface) and an `.effort-label.effort-over` copy, `aria-hidden`, filled with the zone colour and clipped to `data-fill` (0 to 100, steps of 5; there is no style attribute). The zone class picks the colours: `.effort-reserve` (green, check), `.effort-near` (yellow, warning), `.effort-beyond` (red, arrow up). The pill is `role="img"` and its `aria-label` reads "71 % du 1RM, de la marge".

On the other parts, a movement line of a lift with reps and a load (not a pair) gets the same pill at the end of the line, with `p.lift-max` under it. A line whose sets differ keeps its text and 1RM on top, then one `li.set-row` per group of identical sets.

Rules: the number is exact and whole, and only the fill is stepped. The fill stops at 100 %. Colour is never alone: the icon and the accessible name carry the zone. No 1RM means no `.lift-max` and no pill, with nothing else in their place.

## Session-form part

In the session form, one `section.part` per part.

- `.part-bar`: an `h2` with "Partie n", the type and, when a field of the part was refused, an "À corriger" `.tag-error`; then `.part-tools`: move up, move down, remove, as 48 px icon buttons 8 px apart. A tool that does not apply (up on the first part, remove on the only part) stays in place, unavailable.
- `.type-row`: the "Type" select and its "Changer" button. With htmx the change may be sent on selection and the button hidden; without it the button is what submits.
- Then the fields of the type, in a `.stack`.
- `.part.is-invalid`: a 2 px danger outline around the whole part, so a refused part is found while scrolling a long form.

**Sets table** (`table.sets`, Strength): columns "Série", "Reps", "Charge (kg)" and a hidden-header column for the remove button; the set number is a row header in the display face. Inputs are named by `aria-label` ("Série 2 : charge en kg"). The inputs and the remove button of a row are 8 px apart: at 320 px, 28 + 72 + 96 + 48 + 3 × 8 = 268 px, inside the 278 px of a part. Under the table, a full-width "Ajouter une série" and a hint with the count ("2 sur 20").

**Add a part** (`section.add-part`): a dashed block with an `h2` "Ajouter une partie" and the count ("5 sur 10"), then `.add-grid`: one button per type, three per row. Each button is named in full ("Ajouter une partie AMRAP"). At ten parts the buttons are unavailable.

Every tool and every add button is a submit button of the one session form: it makes a round trip that returns the form (architecture rule 10).

## Benchmark attempt (#616, #9)

A session part marked with a benchmark version is titled « Fran · Rx » (the benchmark's name and the version, from the catalogue), in the card heading, the score band and the part label.

- `.tag.tag-modified`: « modifié », with the pencil icon, in the warning colours: the attempt's prescription differs from its version. Beside the heading of its card, of its page, and of its line in a comparison. Told apart by the icon and the word, not by colour alone.
- `.changed`: a value done that differs from the version, filled and underlined in the warning colours; `.was` after it: the prescribed value, struck through in secondary ink ("43 kg prescrits"). On the part's page and on its tiles.
- The comparison card (`section.card` with a `.dl`): one sentence in bold first, then the result, the previous and the best, each with its date and its difference. `.delta-up` (the gain chip) when this result is better, `.delta-down` (neutral, a downward triangle, never the danger colour) when it is worse: the triangle says better or worse, not the sign of the figure. A plain `.tag` « Variation normale » under 6 %; `.tag.tag-pr` « Nouveau meilleur ».

## PR board: family card

One `section.card.lift-group` per family of lifts that has a record (Squat, Deadlift, Press, Clean, Snatch, then "Autres lifts"): the family name in `h2.lift-group-title`, then one `li.card-link.lift-row` per lift: an `h3.item-title.item-title-split.item-title-picto` with the [lift pictogram](lift-pictogram.md) (none for a lift the athletes added), the lift name as stretched link and a chevron, then `dl.pr-grid` with three `.pr-cell` (1RM, 3RM, 5RM).

- A cell: the rep-max as `dt`, the load as `dd.pr-cell-load` with "kg" in `small`, the date as `dd.pr-cell-date` in the numeric format.
- `.pr-cell.is-empty`: a dash in secondary ink, with a hidden "aucun record"; no date.
- A PR to attempt (#874, ADR 0060): under the date, `dd.pr-cell-try` holds the outlined `.tag` of the estimates, "≈" and the load without "kg" (a hidden "estimé" before and "kg" after, for screen readers). The set it comes from is one `p.muted.small.pr-try-source` under the cells. On the lift page, `section.card.pr-try` under the current PR: the tag, the set linked to its session, and `.pr-try-actions` with « Prévoir une séance PR » and « Ignorer » (a form post) side by side.
- The block « PR à tenter » (#875, ADR 0060): `li.card.pr-try-line` per lift, with the lift picture and name, `dl.pr-try-counts` (rep count, PR, arrow, estimate in the outlined tag), the set it comes from in `p.muted.small`, and `.pr-try-actions` with « Prévoir » (a link) and « Ignorer » (a form post), side by side, neither primary. With `.pr-try-gains` on the `dl`, each row ends with `dd.prog-gain.num` (« +5 % »), in a third column at the right: the page « PR à tenter » (#1013, `/prs/attempts`) lists every PR to attempt this way, a card per lift, then « À retester » with the same card and « Retester ». After a save, `a.card.card-link.row.pr-try-saved` has the same counts and opens the home page.
- Before a session (#909, #961, #986, ADR 0061 section 5): the card « Avant ta séance » on « Ta séance », whatever the nights say once the bands are active. Always `details.card.prep-fold` (a fold, without script): open when something is suggested, folded otherwise (a normal session, an adjustment already applied). Summary: an arrow down (`.prep-sum-down`) when something is suggested or a green check, `span.prep-sum` with `.part-kind`, `.prep-title` (what to do), `.prep-reason` (the main reason in a few words) and the watch's name in `.data-source`, then a chevron. Open: `h3.prep-section` « Pourquoi » and `ul.prep-findings`, one `li.prep-finding` per measure, `.prep-c-hrv` (plum, `--hrv`) or `.prep-c-sleep` (violet, `--sleep`), the one that decides first: `p.prep-finding-head` (an arrow down `.prep-mark-down` in the measure's colour, with `.prep-drives` on the finding, when it weighs in the conclusion, a green check `.prep-mark-ok` when the measure is as usual; in the app, the neutral « i » of « À savoir », a plain `.prep-mark`, when it is out of the usual values without weighing, better ones included (#1322), then the sentence in `strong`), `p.prep-facts` (its figures, `.prep-facts-line`) and its chart, `svg.prep-mini` drawn by the server (`role="img"` with its `aria-label`). The HRV gauge fills the card's width: `.prep-track`, the usual values as `.prep-band`, one `.lc-pt`. The nights are `svg.prep-bars`: the last 7 nights as bars from bedtime to wake-up on a clock scale (22h to 10h, every 4h, `.prep-grid`, `.prep-axis`, the wake day's letter `.prep-day`), last night `.prep-bar-last` (`--sleep`) with its times written above and below (`.prep-bar-time`), the 6 before `.prep-bar` (`--sleep-soft`), the usual window `.prep-usual-band` (neutral, dashed edge), then `.prep-legend` with its `.prep-swatch`; centred as a whole. Then `h3.prep-section` « Ce que ça change » (or « Ce qui a changé » with a `.btn.btn-sm` « Annuler l'ajustement ») and the method in `p.prep-few`. Hours are written without spaces (« 7h30 », « 23h10 », « 22h »). Before the bands are active: `p.card.prep-few`. Never an alarm colour: the arrow, the position, the figure and the words carry it. An adjustment shows `.adj` (`del` the old value, `strong` the new one, « devient » for screen readers) and `.prep-off` strikes a replaced part.
- « À savoir » (#1257, ADR 0070, the app only): after « Pourquoi », `h3.prep-section` « À savoir » and `ul.prep-findings`, two `li.prep-finding` at most, without the colour of a measure: `svg.icon.prep-mark` « i » before the sentence in `strong`, then `p.prep-facts`. Never a suggestion, an arrow or a check. The card opens when it has a finding, and `.prep-reason` adds « · 1 point à savoir » when nothing is suggested. Without a watch, or before the bands are active, the card shows only with a finding: title « À savoir », « i » in the summary (`.prep-sum-down`), « 2 points sortent de l’ordinaire », no heading over the list, and under it the method, or the nights still to come.
- A row has three cells and is not a table with four columns, so that three loads with their full dates fit a narrow phone and a long lift name wraps above them.

## Ratios on « Progrès »

One `section.card` per lift with at least two records that have a ratio ([ADR 0059](../../../explanation/adr/0059-weight-beside-the-prs.md)): the lift picture and name in `h2.item-title.item-title-split.item-title-picto`, then per rep count an `h3.eyebrow` and a `ul.ratio-series`, oldest first. A line has the date and load, then the ratio and the weight used; the second part wraps under the first on a narrow screen. Under the cards, one weight curve (`svg.load-chart`) with a dot per record day.

## Record history

On a lift page, under the 1RM / 3RM / 5RM tabs: `ul.list` of `li.record`, heaviest first.

- A row: `.record-load` (the load, then a PR tag if any, then the `.gain`), the date, an optional `.record-note`, and a "Modifier" text link named with the date and the load.
- `.record.is-current`: the current PR. A 4 px yellow left edge, 30 px load, "PR actuel" tag with the star. There is at most one.
- A record that was the PR on its day carries the outlined "Ancien PR" tag. Other records carry no tag.

## Skill rows, states, progress

Skills in a list are `.row` items with a leading `.state-badge`; the state word is there for screen readers only (`.visually-hidden`): see [containers](containers.md#list-and-rows) and [status](status.md#skill-state).

## Skillset tiles

The former Skills section of the home page (#176), replaced there by the tile Skills of [Progression](#progression) (#1006); its markup stays for the mockups that show it: `ul.family-tiles`, one line swiped sideways on a phone (a tile of 20rem, wide enough for the longest skill name on one line, and part of the next) and three columns from 50rem, one `li.family-<key>` per skillset holding an `a.family-tile` to the skillset's tree.

- The athlete chooses their order: the `.btn-icon` with `i-sort` beside the section title (on `/skills` since #1006) opens `/skills/order`, a `.list` with up and down buttons per skillset.
- A 4 px top edge in the skillset colour; the head (`.family-tile-head`) holds the skillset name and its [ring](navigation.md), smaller than in the picker.
- Two `.tile-block`s, split by a hairline: "Ton niveau", marked by a filled disc with `i-check` (`.tile-mark.is-achieved`), then "À travailler", marked by an outlined disc with `i-target` (`.tile-mark.is-available`): the same looks as the skill states.
- Each skill on its own line (`ul.tile-names`) behind a bullet in the skillset colour, filled for the level, hollow for what to work on, with a hanging indent so a name on two lines still starts at its bullet. No "+n": every skill is listed.
- A started skill comes first in "À travailler", with a half-filled bullet (`li.is-started`) and its best set under its name (`.lv-frac`). The ring shows the started share as a paler arc (`.ring-started`) behind the achieved one.
- An empty block says so in secondary italic (`.tile-none`): "Pas encore", "Skillset complet".
- On a phone, the script adds the arrows of the [skillset picker](navigation.md#skillset-picker) (`.picker-arrow`, in `div.tile-nav` with `data-tile-nav`, #335), each in its own column beside the tiles, never over them and centred on their height; one tile then fills the row. One tile per press, no loop, dimmed (`aria-disabled`) when there is no tile that way, instant with reduced motion. From 50rem, or without script, there are none.

## À faire

Specimen: [`../specimens/app-components.html`](../specimens/app-components.html#s-todo). Mockups: [accueil-trois-parties](../../mockups/accueil-trois-parties.html) and its [states](../../mockups/accueil-trois-parties-etats.html).

The first section of the home page (#1004, [ADR 0064](../../../explanation/adr/0064-home-page-in-three-sections.md) section 2): what is left to do, in one row of cards, `section[data-todo]`.

- **The row** is the row of the [skillset tiles](#skillset-tiles), `ul.family-tiles.todo-row`, with narrower cards (17rem at most, so that the next one peeks in at the right edge) and a grid of three columns from 50rem. Without script (`@media (scripting: none)`) it is a list that wraps.
- **A card** is `li > article.card.card-link.todo-card`, of one size for every kind and as high as the highest of its row: an `h3.item-title.item-title-split` holding the title, a stretched link to its page, and the chevron (`.session-head-chev`: a phone has no hover); a line of context in `p.muted.small`; for a plan, its movements in `p.small.todo-moves`, cut by CSS at two lines, « +N » in `.muted`; then `p.todo-action` at the bottom with one action, a target of its own above the card's link: the `run-chip` « Lancer », the `rpe-ask-chip` « RPE », the `rpe-chip` of a rating given (not a button), a `btn btn-sm` « Valider ». A card with no page of its own (« 3 PR trouvés ») makes its action the stretched link.
- **A session is summed up, never detailed**: the title of the sessions list, parts joined with « + »; the context says when (« Prévue aujourd'hui », « Hier · 9t + 12 », « Faite aujourd'hui · 18:05 », « Prévue dim. 20 déc., à valider »); no sets, reps, loads or pictograms.
- **The count and the arrows** (`.title-actions.todo-nav`, two `btn btn-icon btn-ghost` around the count « 1 / 4 ») sit in the title row with two cards or more, hidden until the script shows them while the row does not fit; one card per press, dimmed (`aria-disabled`) at the ends. From 50rem they go.
- **Unsent sessions are a banner above the section**, not a card: an `.alert` with `i-offline`, « 2 saisies à envoyer » (« 1 saisie à corriger » when the server refused one), « Sur ton téléphone. Elles partiront avec du réseau. » and « Voir » (`.alert > .btn`, at the end) to `/outbox`; drawn by the script from the phone's outbox, none without it.
- **« Nouvelle séance »** stays under the row in every case, primary when no session of today is shown; with no card, « Rien de prévu aujourd'hui. » above it.

## Forme

Specimen: [`../specimens/app-components.html`](../specimens/app-components.html#s-forme). Mockups: [accueil-trois-parties](../../mockups/accueil-trois-parties.html) and its [states](../../mockups/accueil-trois-parties-etats.html).

The second section of the home page (#1005, [ADR 0064](../../../explanation/adr/0064-home-page-in-three-sections.md) section 3): four figures that say whether the athlete is in a state to train now, `ul.kpi-grid` under a title row with the watch's name and « Voir le détail ».

- **The grid** is two columns on a phone and four from 50rem.
- **A tile** is `li.card.card-link.kpi`, the whole card one link (a phone has no hover): an `h3.kpi-label` holding the stretched link (a dot `.kpi-dot` in the colour of the measure, the name) and the chevron `.kpi-chev`; the figure `p.kpi-value.num` (a unit in `small`, a state in `.tag.kpi-tag`); what it is compared with, `p.kpi-sub.small.muted`; a chart at the bottom. The link has an `aria-label` that says the figure in words; the chart is `aria-hidden`.
- **Colours**: `.kpi-c-load` (`--load`), `.prep-c-hrv` (`--hrv`), `.prep-c-sleep` (`--sleep`) set `--c`; the sessions stay in neutral ink (a habit, not a measure). The last 7 days or nights in the full hue, the blocks and nights before in the soft one, the mean or the usual value dashed in ink (`.kpi-mean`). No colour for a rise or a fall, no score, no threshold (ADR 0061).
- **Charts** are SVG drawn by the server, `svg.kpi-spark`, `viewBox="0 0 100 24"` stretched to the tile: 8 bars of 7 days (`.kpi-bar`, `.kpi-bar-last`); the RMSSD line (`.kpi-line`) over the usual zone (`.kpi-band`); 7 nights from zero (`.kpi-sbar`, `.kpi-sbar-last`); for the sessions, `span.gauge.kpi-weeks` with one cell per complete week, `.is-done` when it held.
- **A tile without a value keeps its place**: « — » as the figure and the reason as the line under it (« Zone dans 6 nuits », « Repère après 4 sem. » keeps the figure), no chart.

## Progression

Specimen: [`../specimens/app-components.html`](../specimens/app-components.html#s-progression). Mockups: [accueil-trois-parties](../../mockups/accueil-trois-parties.html) and its [states](../../mockups/accueil-trois-parties-etats.html).

The third section of the home page (#1006, [ADR 0064](../../../explanation/adr/0064-home-page-in-three-sections.md) section 4): for the lifts, the skills and the muscles, where the athlete stands and the next step, in the tiles of [Forme](#forme) (`ul.kpi-grid`, `li.card.card-link.kpi`, a label with its chevron, the whole tile one link). Always shown: each tile has its empty state.

- **Force** (`.prog-force`) spans the grid, two of four columns from 50rem, since it holds an action. `.prog-force-body` holds the lift's pictogram (`svg.lift-picto`, 2.5rem; none for a lift the seed does not hold, nor for the latest PR) and `.prog-force-main`: the lift and the rep count as `p.kpi-sub`, the figure « 105 → ≈ 110 kg » as `p.kpi-value` that may wrap, the gain « +5 % » beside it in `.prog-gain`, smaller and secondary. `.prog-foot` puts « + 2 autres PR à tenter » (`a.text-link`, or « + 1 à retester ») at the left and the action at the right, `a.btn.btn-sm.prog-action`: « Prévoir » (`i-trophy`), « Prévu mer. 23 » (`i-check`), « Retester », « Enregistrer un max »; both are targets above the tile's stretched link. An empty `span` keeps the action at the right when there is no link.
- **Skills** takes the colour of the next skill's skillset (`li.family-<key>`): the count as the figure, « → Strict pull-up » (`p.prog-next-skill`), its levels as a `span.gauge.prog-gauge` when started (one cell per level, `.is-done` up to the best set), the skillset and the best set, or « pour commencer », as `p.kpi-sub`. The count alone once every skill is achieved.
- **Muscles**: the small priority map (`svg.bodymap.map-priority.prog-map`, 6.5rem wide, front and back, in the blues of the muscle review), « À renforcer » and the muscles of the highest level that has some, two named and « +N » (`p.prog-names`), then the note « Une suggestion, pas une mesure. » at the bottom (`p.prog-note`), with the days of history when provisional, and the tag « Provisoire » beside the label. Without a muscle to strengthen, « Rien à signaler. » and no map; without a done session, the sentence that says to record one.

### Muscle review tile

The former "Bilan musculaire" section of the home page, replaced there by the tile Muscles of [Progression](#progression) (#1006); its markup stays for the mockups that show it (#386, #388, [ADR 0039](../../../explanation/adr/0039-muscle-review.md)): a title row with the button "Voir le détail" and, when the volume is provisional, the word "Provisoire" beside the title, then one `a.family-tile.muscle-tile` to `/muscles`, with a blue top edge.

- The priority map (`svg.bodymap.map-priority`, blue), then one `.tile-block.muscle-level-1` to `3` for each level that has a muscle, in the order "Priorité haute", "Priorité moyenne", "Priorité faible": a disc and a bullet in the colour of the step (`--priority-N-core`), the muscles in two columns. The darkest step ("Priorité haute") is close to the dark card, so its disc and bullets have an edge mixed with the ink, pale in the dark theme. The level is written, never told by colour alone.
- Under the tile, in small secondary text, that it is a suggestion and not a measure, and, when provisional, over how many days.
- With no muscle to strengthen, the tile holds "Rien à signaler." in secondary italic and no map; without a done session, a sentence that says to record one.

## Level tiles

The first arrival (#446-#448; mockups [`depart-2-maxes.html`](../../mockups/depart-2-maxes.html), [`depart-3-recap.html`](../../mockups/depart-3-recap.html)): small `.card.level-tile`s, with the 12 px padding of a [pick](figure-pictogram.md) rather than a card's 16 px so that three fit at 320 px, in a [`.picks`](../specimens/domain.html#s-level) grid, two columns (`.picks-3`: three), that wraps and never scrolls sideways. Each holds the [lift pictogram](lift-pictogram.md) or the skillset's [figure](figure-pictogram.md) in its colour, the name (`.level-tile-name`), then one of:

- a load field (`.with-unit`), its `label` being the name; `.is-invalid` on the tile when its field has an error, the message under the field;
- a [`progress.progress-bar`](status.md#progress-bar) with its `aria-label` in words ("Tirage : 10 skills acquis sur 13"), then `.level-tile-count` "10 sur 13", hidden from screen readers as the bar says it;
- a `dl` with the 1RM `.pr-cell` of the [PR board](#pr-board-family-card), the load only.

## Skill mini-tree

The skill page shows where the skill sits: `section.mini-tree`, three grid columns, the prerequisites (`ul.mt-col.pre`), the skill itself (`.mt-self`) and what it leads to (`ul.mt-col.next`), each column under a small `h2.mt-head`. A column without skills holds a `p.mt-empty` instead. HTML, not SVG: names wrap, and the three columns fit 360 px.

- Each node is an `a.mt-node` to its skill page, with its state class and badge, and its state word for screen readers. Its `li` carries the class of the node's **own** skillset, never the page's: a prerequisite of another skillset keeps its colour and also writes its skillset name (`.mt-fam`).
- Achieved: filled with the skillset colour. Available: thick border in the skillset colour. Locked: dashed border and lock in the skillset colour, on the page background, secondary ink. Unlike the big tree, a locked node keeps its skillset colour, so that the neighbourhood reads by skillset.
- Connectors follow the tree: solid from an achieved skill, dashed (`.is-pending`, `.pre-pending`, `.next-pending`) from one not yet achieved.
- Above the mini-tree, the [level slider](forms.md#level-slider), "Enregistrer", and a `details.mark-more` holding the date and note.

## Skill tree

A server-rendered SVG (`svg.tree`), drawn in one of two ways. The drawing has a fixed size on a grid and is legible without zoom.

- **One skillset** (`div.tree-fit`), the view the "Skills" destination opens on: 320 units wide, at most three columns, scrolled vertically only. A [skillset picker](navigation.md#skillset-picker) above it switches skillset, one progress ring per skillset, each on its own URL. A link from or to another skillset is drawn as a reference node (`.node.is-ref`): the state look of the skill, the skillset name under it, and a link to that skillset's tree.
- **The whole tree** (`div.tree-scroll`, a focusable region with `role="region"`, `aria-label`, `tabindex="0"`): every skillset side by side, scrolled in both directions, with jump links to each skillset. It is offered from 50rem (`.wide-only`).

| Element | Class | Look |
| --- | --- | --- |
| Skillset header | `text.fam-label`, `text.fam-count`, `line.fam-rule` | Name in the condensed face, sentence case, "3/6 acquis", a hairline as wide as the skillset's columns |
| Node | `a.node` with `.is-achieved`, `.is-progress`, `.is-first`, `.is-available` or `.is-locked` | A rounded rectangle with a glyph and the name. 98 by 108, the glyph on top and up to four lines, in the whole tree as in one skillset |
| Achieved | `.is-achieved` | Filled in the skillset colour; a tick on a light disc (dark in the dark theme) |
| First rep, in progress | `.is-first`, `.is-progress` | Surface fill (tinted when in progress), outline in the skillset colour; the best set (`text.lv-glyph`) in a ring (`circle.glyph-arc`) filled by the rank of the level |
| Available | `.is-available` | Surface fill, outline in the skillset colour; a target |
| Locked | `.is-locked` | Page fill, dashed outline in secondary ink; a padlock |
| Link | `path.edge`, `polygon.arrow` | Solid ink from an achieved skill; `.is-pending`, dashed in secondary ink, from a skill not yet achieved |

- Each node is a link to its skill page, named "skill : state" with `aria-label`. Focus thickens the rectangle's outline in the focus colour; hover and press thicken it in its own colour.
- Links between nodes are in a group hidden from assistive technology.
- Sizes inside the drawing are SVG user units (13 px names, 16 px skillset labels), not `rem`: the drawing is a fixed picture.
- The tree keeps its own colours in forced-colours mode.
- With every tree: the legend of the five states. In one skillset the legend is under the drawing, so that the first skills show without scrolling.
- A `.family-<key>` class sets the skillset colour ([colour](../foundations/colour.md)) on a node, a list row, a chip or a skillset group; a reference node takes the colour of its own skillset. Locked skills stay neutral. Outside a skillset, as in the legend, the badges are neutral. A new skillset in the seed needs its token and its class. The classes, the tokens (`--family-*`), `data-family-picker` and the symbols of the pictograms keep the word "family", the name of a skillset before #350.

## Deferred, not specified

The "paste a workout as text and review it" step (stories #45 to #47) is deferred by the owner. Its mockups remain in the mockups folder with their own styles (`mockups/assets/mockup.css`, section 3) and their own icon. Nothing about it is part of this design system; it will be designed when the stories are taken up.

## A session being corrected (#767)

- **Band** (`.editing-band`): « Modification en cours » and « Annuler », at the top of every page of the correction while it scrolls, over an open menu. The page under it is tinted (`--info-bg`). The words say it, not the colour alone. Hidden without script.
- **Card of a part**: the pencil opens the part; it stands left of the menu (`.beside-menu`), which is in the corner of the card head.
- **Movement row** (`.mv-row`): the name opens its page; « Monter », « Descendre » and « Retirer » are on the row (`.mv-acts`), not in a menu, each naming its movement. The line just added or corrected has `data-new`.
- **Set row** (`.set-edit`, #769): the number of the set, its reps or time and its load (`.set-edit-n`, a field, or a list for a dumbbell, a kettlebell or a box), and the button that removes it, disabled when there is one set. The warm-up mark is under them (`.set-edit-warm`, #770), in a movement that had one.
- **Loads of a lift** (#1387, ADR 0078): the max and the set that has it (`.max-place`), then a `.set-edit` per set with its load, blank when it is not noted, and three buttons for the next load on the bar (`.load-steps`: +2,5, +5, +10). The set of the max has the tag « Max » in place of the buttons. On the page of a session, the loads of a group are under its line (`.set-loads`), the max in bold; a dash is read « non notée ».

Specimen: [`../specimens/editing.html`](../specimens/editing.html).

## Movement line of the session form (#173)

- **Folded line**: `details.mv-fold` with the name and a summary of the sets (`4 × 12 · 25 kg`, or `10-8-6 · 40 à 60 kg` when they differ). A new line and a line with an error are unfolded.
- **Loaded hold of a plan** (Front rack hold, Overhead hold, Farmer carry; #714): the summary gives the load, then the time, `50 kg · 30 à 45 s`; « ≈ » before a load estimated from another lift; **Charge à choisir** in bold without a load. Unfolded, the load is its only field, with no unit to choose; a `.hint` says where it comes from, until it is changed, and a `.computed` row tells the time to hold.
- **Folded head** (`.mv-head`): chevron (`.mv-chev`), then the name over its summary (`.mv-title`, `.mv-sum`). The unfolded content is `.mv-body`.
- **Menu**: `details.line-menu` at the top right of the line, with "Monter", "Descendre" and "Retirer".
- **Unit**: a barbell, dumbbell or kettlebell load is in kg, with no selector (the column reads "Charge (kg)"). Other movements choose it once above the sets; each set has its own only when the saved sets differ.
- **Sets** (`.set-grid`): number, reps, value and remove on one row. Standard values and the warm-up box go on rows below.
- **Rows**: the sets are `ol.line-sets`. The head row is `.set-head` (`.set-no-head`, `.line-reps`, `.set-value`); a movement without reps takes `.no-reps` and its value spans both columns. The number is `.set-no`, the remove button `.set-remove`.
- **Standard values** (`fieldset.set-values` > `.seg-values`): box heights and bell weights as one-tap segments.
- **Extra row** (`.set-extra`): the warm-up box, or a unit (`.select-sm`) and the pair switch.
- **Unit row** (`.mv-unit`): the unit of the whole movement, under its name "Unité".
- **Menu content**: `.line-menu-pop`, a column of ghost buttons over the page.

Specimen: [`../specimens/app-components.html`](../specimens/app-components.html#s-mv).

### Pair switch

`label.switch`: a checkbox with `role="switch"`, a track (`.switch-track`) and "×2" (`.switch-text`). Off, the word is struck through; on, it is bold and the track takes the accent. The state never rests on colour alone. The target is 48 px tall.

### Stepper

`.stepper`: a count between a minus and a plus icon button, with a field that can still be typed in. A button never leaves the allowed range. The field has its label above, and its unit and a hint when it needs them.
