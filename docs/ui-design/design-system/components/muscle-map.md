# Muscle map

Specimen: [`../specimens/domain.html#s-liftfig`](../specimens/domain.html#s-liftfig). Styles: "Lift families and the muscle map" in section 5 of [`../css/chalker.css`](../css/chalker.css). Reference drawing: [`../assets/body-map.svg`](../assets/body-map.svg). Data: [`../assets/lifts.json`](../assets/lifts.json). Generator: [`../tools/body_map.py`](../tools/body_map.py).

Status: proposal, 2026-12-05, at the owner's request: first a posed wireframe figure per lift, then "something close to the Strava muscle map". Covered by stories #35 (PR board, grouped by family) and #36 (lift page).

## What it is

A flat body chart, front and back side by side, cut into muscle groups with a small gap between parts. Every part is neutral; the muscles a lift works are coloured on three levels, from pale yellow to red-orange. The same drawing serves every lift: only the colouring changes. Its own drawing, in the manner of the muscle maps of training apps; not a copy of any of them.

It is a diagram drawn by the server, like the skill tree: inline SVG, coloured by `chalker.css` from the tokens, so it follows the theme with nothing else to do. It carries nothing the text does not: the lift page writes the muscles out, and on the board it is a glance, not the information.

## Where it appears

| Place | Size | Content |
| --- | --- | --- |
| PR board ([`prs.html`](../../mockups/prs.html)) | 48 px wide (60 px tall), first in each lift row | One card per family that has at least one record: the family name (`h2`), then one row per lift: the small map, the lift name (`h3`, stretched link), a chevron, the three PR cells. Families in a fixed order: Squat, Deadlift, Press, Clean, Snatch, then "Autres lifts" for the lifts the athletes added, which have no map. |
| Lift page ([`lift.html`](../../mockups/lift.html)) | Across a card under the title, at most 208 px wide (260 px tall) | The map, then "Muscles sollicités" as a definition list: "Principaux", "Secondaires", "En soutien", each with a swatch of its colour; stacked on a phone, three columns from 800 px. A level with no muscle is left out. A lift without a map has no card at all. |

Nowhere else: not in the record form, not in a session.

The families of the catalogue:

| Family | Lifts |
| --- | --- |
| Squat | Back squat, Front squat, Overhead squat, Thruster |
| Deadlift | Deadlift, Sumo deadlift, Romanian deadlift, Hip thrust |
| Press | Bench press, Strict press, Push press, Push jerk, Split jerk |
| Clean | Clean, Squat clean, Power clean, Hang power clean, Clean and jerk |
| Snatch | Snatch, Power snatch, Hang power snatch, Sots press |

## Markup

The parts of the map, with their order and their `data-muscle`, are in [`../assets/body-map.svg`](../assets/body-map.svg). The server writes that markup inline, without `xmlns` and `data-muscle`, and adds `bm-1`, `bm-2` or `bm-3` to each part of a muscle the lift works. Muscle ids: `quads`, `glutes`, `hamstrings`, `calves`, `erectors`, `abs`, `lats`, `traps`, `pecs`, `delts`, `triceps`, `forearms`. Parts without an id (head, neck, biceps, hands, knees, shins, feet, adductors) are never coloured.

```html
<!-- PR board: one family -->
<section class="card lift-group" aria-labelledby="g-squat">
  <h2 class="lift-group-title" id="g-squat">Squat</h2>
  <ul>
    <li class="card-link lift-row">
      <h3 class="item-title item-title-split item-title-map">
        <svg class="bodymap bodymap-sm" viewBox="0 0 168 210" aria-hidden="true" focusable="false">…as below, ids prefixed "front-squat-"…</svg>
        <a class="stretched" href="…">Back squat</a>
        <svg class="icon" aria-hidden="true" focusable="false"><use href="…#i-chevron"/></svg>
      </h3>
      <dl class="pr-grid">…three .pr-cell…</dl>
    </li>
  </ul>
</section>

<!-- lift page -->
<section class="card lift-anatomy" aria-labelledby="muscles-h">
  <div class="lift-anatomy-map">
    <svg class="bodymap" viewBox="0 0 168 210" aria-hidden="true" focusable="false">
      <g id="back-squat-front">
        <path class="bm-body" d="…"/>                <!-- silhouette -->
        <path class="bm-neck" d="…"/>                <!-- neck fade -->
        <g id="back-squat-rectus-femoris-right" data-muscle="quads" data-intensity="3"><path d="…"/></g>
        <g id="back-squat-biceps-right" data-intensity="0"><path d="…"/></g>
        …
      </g>
      <g id="back-squat-back">…</g>
    </svg>
  </div>
  <div class="lift-anatomy-body stack-sm">
    <h2 id="muscles-h">Muscles sollicités</h2>
    <dl class="muscle-levels">
      <div><dt><span class="heat heat-3" aria-hidden="true"></span>Principaux</dt><dd>Quadriceps, fessiers</dd></div>
      <div><dt><span class="heat heat-2" aria-hidden="true"></span>Secondaires</dt><dd>Ischio-jambiers, lombaires</dd></div>
      <div><dt><span class="heat heat-1" aria-hidden="true"></span>En soutien</dt><dd>Mollets, abdominaux</dd></div>
    </dl>
    <p class="muted small">Indicatif, d'après des études d'électromyographie.</p>
  </div>
</section>
```

- `aria-hidden="true"` on the map, always: the names and the written list carry the meaning.
- No `style` attribute and no colour in the markup: only classes, so the Content-Security-Policy needs nothing and both themes come from the tokens.
- Each row of a family card is a link to the lift page; the family card itself is not a link.
- Muscle names are joined with ", ", the first capitalised, the others in lower case.
- Once per page, before the first map, the gradients (from `assets/body-map.svg`):

  ```html
  <svg class="bm-defs" aria-hidden="true" focusable="false"><defs>
    <radialGradient id="bm-grad-1" cx="50%" cy="45%" r="62%"><stop offset="0" class="bm-stop-1-core"/><stop offset="1" class="bm-stop-1-edge"/></radialGradient>
    …bm-grad-2, bm-grad-3, bm-neck-fade…
  </defs></svg>
  ```

  The stops take their `stop-color` from classes, never from a `style` attribute: `.bm-stop-1-core { stop-color: var(--muscle-1-core); }`. A theme switch changes the variables, so the gradients follow with nothing re-rendered.
- Every muscle is a `<g>` with a semantic id (`quads` is `rectus-femoris`, `vastus-lateralis` and `vastus-medialis`, each `-left` and `-right`), its group in `data-muscle`, and `data-intensity` 0 to 3. CSS colours by `data-intensity` alone: change the attribute and the muscle changes.
- Ids must be unique in a page, so each map's ids take a prefix (the lift's slug, then a number if the lift appears twice). The gradient ids are not prefixed: there is one set per page.
- A map is about 28 KB of markup, about 10 KB compressed; the maps of a board repeat each other, so ten of them still compress to about 12 KB. Worth a partial view in the application.

## Colour

Nine tokens, each with a light and a dark value, documented in [colour](../foundations/colour.md):

| State | Light | Dark |
| --- | --- | --- |
| Silhouette fill `--body-fill` | `#f1f5f9` | `#2b2b2b` |
| Silhouette outline `--body-stroke` (1.25 px, at any size; 0.75 px on the board) | `#94a3b8` | `#7a7a7a` |
| Not worked, intensity 0 `--muscle-off` | `#e2e8f0` | `#3f3f46` |
| En soutien, 1: radial `--muscle-1-core` → `-edge` | `#fdba74` → `#ea8c3a` | `#854d27` → `#54331d` |
| Secondaires, 2 | `#fb923c` → `#ea580c` | `#ff7a00` → `#c2410c` |
| Principaux, 3 | `#ff8a00` → `#dc2626` | `#ffb74d` → `#ff5500` |

Each gradient is centred a little above the middle of the muscle (45 %), so a belly reads lit from above. The legend swatches use the same gradients. The map sits on the card colour of the app (`--bg` band in the lift card, `--surface` on the board), not on a background of its own.

In the dark theme intensity 1 is a deep brown: on the board it reads as "worked a little" next to the bright principals, which is the intent, but it is close to `--muscle-off` at 48 px. Kept as specified; worth a look on a real phone.

The level is never told by colour alone: it is written in the list. In forced-colours mode the map and the swatches keep their colours (`forced-color-adjust: none`), and the swatches take a system-coloured border.

## Levels and sources

Why three levels and not a continuous gradient: published EMG values are normalised to each muscle's own maximal contraction (%MVIC), measured with different protocols, loads and phases, so 60 % on the quadriceps in one study and 60 % on the trapezius in another are not comparable. What the studies agree on is the ranking within a lift: which muscles lead, which help, which hold. The three levels say exactly that much.

- **Principaux**: the muscles that move the load, highest activity in the studies.
- **Secondaires**: clearly active, helping the movement.
- **En soutien**: stabilising or holding a position (trunk, grip, calves).

| Lift | Principaux | Secondaires | En soutien | Basis |
| --- | --- | --- | --- | --- |
| Back squat | Quadriceps, fessiers | Ischio-jambiers, lombaires | Mollets, abdominaux | [1] [2] [3] |
| Front squat | Quadriceps, fessiers | Lombaires, abdominaux | Ischio-jambiers, mollets, trapèzes | [1] [2]: front and back squat activate the legs alike, front squat a little more vastus medialis and less hamstring |
| Overhead squat | Quadriceps, fessiers | Lombaires, abdominaux, trapèzes, épaules | Ischio-jambiers, triceps | [3]: more anterior trunk, less erector spinae than the back squat |
| Thruster | Quadriceps, fessiers, épaules | Lombaires, abdominaux, triceps | Trapèzes | front squat [1] plus press [8]; no direct study |
| Deadlift | Fessiers, ischio-jambiers, lombaires | Quadriceps, grand dorsal, trapèzes, avant-bras | Mollets, abdominaux | [4] [5] |
| Sumo deadlift | Quadriceps, fessiers, lombaires | Ischio-jambiers, grand dorsal, trapèzes, avant-bras | Abdominaux | [4]: more vasti, same erector spinae, less gastrocnemius than conventional |
| Romanian deadlift | Fessiers, ischio-jambiers, lombaires | Grand dorsal, avant-bras | Abdominaux, trapèzes | [5] [6] [7] |
| Hip thrust | Fessiers | Quadriceps, ischio-jambiers | Lombaires, abdominaux | [9]: more gluteus maximus and biceps femoris than the back squat, same vastus lateralis |
| Bench press | Pectoraux, triceps | Épaules | Grand dorsal, avant-bras | [10] |
| Strict press | Épaules, triceps | Abdominaux, trapèzes | Fessiers, lombaires, pectoraux | [8] |
| Push press, push jerk, split jerk | Épaules, triceps | Quadriceps, fessiers, abdominaux, trapèzes | Mollets, lombaires | press [8] plus the leg drive; no direct EMG comparison found |
| Clean, squat clean | Quadriceps, fessiers, lombaires, trapèzes | Ischio-jambiers, mollets | Abdominaux, avant-bras | [11]: high vastus lateralis, gluteus maximus, erector spinae and trapezius; full lifts load the vasti more than power variants |
| Power clean, hang power clean | Fessiers, lombaires, trapèzes | Quadriceps, ischio-jambiers, mollets | Abdominaux, avant-bras | [11] |
| Clean and jerk | Quadriceps, fessiers, lombaires, trapèzes | Ischio-jambiers, mollets, abdominaux, épaules, triceps | | clean [11] plus jerk |
| Snatch | Quadriceps, fessiers, lombaires, trapèzes | Ischio-jambiers, mollets, abdominaux, épaules, triceps | | [11] [3] |
| Power snatch | Fessiers, lombaires, trapèzes | Quadriceps, ischio-jambiers, mollets, abdominaux, épaules, triceps | | [11] |
| Hang power snatch | Fessiers, lombaires, trapèzes | Quadriceps, ischio-jambiers, abdominaux, épaules, triceps | Mollets | [11] |
| Sots press | Épaules, triceps | Quadriceps, fessiers, lombaires, abdominaux, trapèzes | | press [8] in the overhead squat position [3]; no direct study |

The source of truth for these levels is the `LIFTS` table of the generator; it also writes them to [`../assets/lifts.json`](../assets/lifts.json). Change them there, regenerate, and update this table.

Sources (abstracts or full text read on 2026-12-05):

1. Yavuz H. U. et al. (2015), *Kinematic and EMG activities during front and back squat variations in maximum loads*, J Sports Sci. https://pubmed.ncbi.nlm.nih.gov/25630691/
2. Meta-analysis of sEMG across squat types (2025), *Cultura, Ciencia y Deporte* 20(66): no overall difference between front and back squat. https://ccd.ucam.edu/index.php/revista/article/download/2261/1508/14015
3. Aspe R. R., Swinton P. A. (2014), *Electromyographic and kinetic comparison of the back squat and overhead squat*, J Strength Cond Res. https://pubmed.ncbi.nlm.nih.gov/24662228/
4. Escamilla R. F. et al. (2002), *An electromyographic analysis of sumo and conventional style deadlifts*, Med Sci Sports Exerc. https://pubmed.ncbi.nlm.nih.gov/11932579/
5. Martín-Fuentes I. et al. (2020), *Electromyographic activity in deadlift exercise and its variants. A systematic review*, PLoS One. https://pubmed.ncbi.nlm.nih.gov/32107499/
6. McAllister M. J. et al. (2014), *Muscle activation during various hamstring exercises*, J Strength Cond Res. https://digitalcommons.memphis.edu/facpubs/9934
7. Lee S. et al. (2018), *An electromyographic and kinetic comparison of conventional and Romanian deadlifts*, J Exerc Sci Fit. https://pubmed.ncbi.nlm.nih.gov/30662500/
8. Coratella G. et al. (2022), *Front vs back and barbell vs machine overhead press: an electromyographic analysis*, Front Physiol. https://www.ncbi.nlm.nih.gov/pmc/articles/PMC9354811/
9. Contreras B. et al. (2015), *A comparison of gluteus maximus, biceps femoris, and vastus lateralis electromyographic activity in the back squat and barbell hip thrust exercises*, J Appl Biomech. https://pubmed.ncbi.nlm.nih.gov/26214739/ ; also Neto W. K. et al. (2020), *Gluteus maximus activation during common strength and hypertrophy exercises: a systematic review*, J Sports Sci Med. https://pubmed.ncbi.nlm.nih.gov/32132843/
10. Rodríguez-Ridao D. et al. (2020), *Effect of five bench inclinations on the electromyographic activity of the pectoralis major, anterior deltoid, and triceps brachii during the bench press exercise*, Int J Environ Res Public Health. https://www.ncbi.nlm.nih.gov/pmc/articles/PMC7579505/
11. Geisler S. et al. (2023), EMG of the hang power clean and hang power snatch against their pulls at 50 to 90 % 1RM (vastus lateralis, gluteus maximus, erector spinae, rectus abdominis, trapezius), J Sports Sci Med. https://www.jssm.org/jssm-22-778.xml-Fulltext

Where no study compares the lift directly (thruster, push press, jerks, Sots press), the levels combine the studies of the movements it is made of, and the table says so.

## Drawing

- Front view on the left, back view on the right, in one 168 by 210 viewBox. No labels: front and back read from the body (pectorals and abdominals, or trapezius and glutes).
- Each figure is one continuous silhouette, mirrored from one contour: head, a neck that fades into the shoulders, hands hanging relaxed (fingers together, the thumb apart, the fingers parted by fine lines in `.bm-detail`), feet facing the viewer in the front view (toes parted by the same lines) and heels in the back view. The fine lines are hidden on the board's small maps. Inside it, the muscle bellies: tapered closed curves, mirrored left and right, separated by gaps where the silhouette fill shows.
- Front: upper trapezius, anterior deltoids, pectorals, biceps, forearms (two bellies), rectus abdominis in six, external obliques, rectus femoris, vastus lateralis, vastus medialis, adductors, tibialis anterior, the inner and outer calf.
- Back: trapezius, posterior deltoids, triceps, forearms, latissimus dorsi, erector spinae, gluteus medius and maximus, biceps femoris, semitendinosus, gastrocnemius (two heads).
- The levels are given per group (twelve: quadriceps, glutes, hamstrings, calves, lower back, abdominals with the obliques, latissimus, trapezius, pectorals, shoulders, triceps, forearms); a group colours all its parts. Biceps, adductors and tibialis are drawn but no catalogue lift lists them, so they stay at 0.

## Adding a lift or changing a level

1. Change `LIFTS` in [`../tools/body_map.py`](../tools/body_map.py) (lift, family, muscles by level).
2. Run `uv run --python 3.12 docs/ui-design/design-system/tools/body_map.py` from the repository root (standard library only). It rewrites `assets/body-map.svg` and `assets/lifts.json`.
3. Add the line to the table above with its source, and look at the [specimen](../specimens/domain.html#s-liftfig) in both themes.

## Open points

- **Families and muscles in the data.** The board needs each lift's family, and the map each lift's muscles by level. Lifts are rows in a shared table and athletes can add their own (#27), which go to "Autres lifts" without a map. `lifts.json` written here holds them, keyed by the exact catalogue name; a `family` column and a muscle table filled from the seed is another way. That is for the architect and the developer to decide. An athlete does not pick a family or muscles when adding a lift: out of scope (owner, 2026-12-05).
- **A family with a single lift on the board** shows the same name twice ("Deadlift", then the "Deadlift" row). Accepted: the row is the link and carries the PRs.
- **Story.** Covered by #35 (board, grouped by family, with a small map per row) and #36 (the "Muscles sollicités" card on the lift page, above the PR history).
- **Seen in a browser.** The two pages were screenshotted in headless Chromium at 320 and 360 px in both themes; the specimen page was not.
