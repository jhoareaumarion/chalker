# Lift figures

Specimen: [`../specimens/domain.html#s-liftfig`](../specimens/domain.html#s-liftfig). Styles: "Lift figures and families" in section 5 of [`../css/chalker.css`](../css/chalker.css). Files: [`../assets/lifts/`](../assets/lifts/). Generator: [`../tools/lift_figures.py`](../tools/lift_figures.py).

Status: proposal, 2026-12-05, at the owner's request ("a wireframe man posing for the movement, the active muscle groups in a gradient"; then "3D wireframe men", bigger, in the colours of the design system, lifts grouped by family). Not yet a story: see [Open points](#open-points).

## What it is

A 3D wireframe mannequin drawn as see-through glass and wire: the far side of the mesh shows faintly through the body, the near side is tinted glass with its wire, and the outline is drawn bold (with a soft glow in the dark theme). It is seen at three-quarters from slightly above, on a floor grid, in the characteristic position of a lift (bottom of the squat, bar off the floor, lockout, catch), with the barbell and its plates in wire only.

Two sets of drawings:

- **One per family**, for the PR board: Squat, Deadlift, Press, Clean, Snatch. Pose only, no muscles (the muscles differ from lift to lift within a family).
- **One per catalogue lift**, for the lift page, with the muscles the lift works coloured on the mesh on three levels, from pale yellow to red-orange.

They are the only illustrations in the product. They name nothing and carry no information the text does not: the family or lift name is next to them, and the muscles are written out.

## Where it appears

| Place | Size | Content |
| --- | --- | --- |
| PR board ([`prs.html`](../../mockups/prs.html)) | The full width of the family card, 16:10 | One card per family that has at least one record: the family figure, the family name (`h2`), then one row per lift (`h3` name as stretched link, chevron, the three PR cells), in alphabetical order. Families in a fixed order: Squat, Deadlift, Press, Clean, Snatch, then "Autres lifts" for the lifts the athletes added, which has no figure. |
| Lift page ([`lift.html`](../../mockups/lift.html)) | The full width of a card under the title, 4:3 | The lift figure, then "Muscles sollicités" as a definition list: "Principaux", "Secondaires", "En soutien", each with a swatch of its colour; stacked on a phone, three columns from 800 px. A level with no muscle is left out. A lift without a figure has no card at all. |

Nowhere else: not in the record form, not in a session.

The families of the catalogue:

| Family | Lifts | Board figure |
| --- | --- | --- |
| Squat | Back squat, Front squat, Overhead squat, Thruster | back squat, bottom |
| Deadlift | Deadlift, Sumo deadlift, Romanian deadlift, Hip thrust | deadlift, bar off the floor |
| Press | Bench press, Strict press, Push press, Push jerk, Split jerk | split jerk, the receive |
| Clean | Clean, Squat clean, Power clean, Hang power clean, Clean and jerk | front-rack squat, the catch |
| Snatch | Snatch, Power snatch, Hang power snatch, Sots press | overhead squat, the catch |

## Markup

```html
<!-- PR board: one family -->
<section class="card lift-group" aria-labelledby="g-squat">
  <picture class="lift-group-fig">
    <source srcset="/assets/lifts/group-squat-dark.svg" media="(prefers-color-scheme: dark)">
    <img src="/assets/lifts/group-squat.svg" alt="" width="480" height="300">
  </picture>
  <h2 class="lift-group-title" id="g-squat">Squat</h2>
  <ul>
    <li class="card-link lift-row">
      <h3 class="item-title item-title-split"><a class="stretched" href="…">Back squat</a><svg class="icon" …><use href="…#i-chevron"/></svg></h3>
      <dl class="pr-grid">…three .pr-cell…</dl>
    </li>
  </ul>
</section>

<!-- lift page -->
<section class="card lift-anatomy" aria-labelledby="muscles-h">
  <picture class="lift-anatomy-fig">…back-squat.svg and back-squat-dark.svg, width 480, height 360…</picture>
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

- `alt=""` always: the figure is decorative next to the names and the list. Do not describe the pose in an alt text.
- The figures are pictures, not inline SVG: two files per drawing, `<slug>.svg` for the light theme and `<slug>-dark.svg` for the dark one, chosen by `<picture>`. Colours are written in the files as attributes; the only element beyond paths is a blur filter for the glow of the dark theme. No `<style>`, no class, no script, so no stylesheet and no Content-Security-Policy rule is involved. Serve them from `assets/lifts/` like the icon sprite.
- Each row of a family card is a link to the lift page, like the cards it replaces; the family card itself is not a link.
- Muscle names are joined with ", ", the first capitalised, the others in lower case.

## Colour

Every colour of the figures is a design token. The wire, the outline and the glass are the neutrals of each theme: `--ink` and `--ink-2` for the lines, `--surface`, `--line-soft` and `--bg` for the glass, `--line-soft` for the floor grid. The muscles use three figure-only tokens, the same in both themes, documented in [colour](../foundations/colour.md): `--heat-1` `#ffe98a` (en soutien), `--heat-2` `#ffb000` (secondaires), `--heat-3` `#e2470f` (principaux). The figures carry these values baked in; the legend swatches read the tokens. On the mesh each muscle face is shaded by the light and outlined in a darker tone of its own colour, so a pale zone still reads as a shape on the glass.

The level is never told by colour alone: it is written in the list. In forced-colours mode the swatches keep their colours and take a system-coloured border.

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

The source of truth for these levels is the `LIFTS` table of the generator; it also writes them to [`../assets/lifts/lifts.json`](../assets/lifts/lifts.json). Change them there, regenerate, and update this table.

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

- A 3D mesh: each body segment is an elliptical tube (12 to 16 sectors) with rounded ends, the head and hands are spheres, the bar a thin cylinder with two 45 cm plates. Both legs and both arms, with the stance and grip width of the lift (wide for the sumo deadlift and the snatch grip, split for the jerk). No face, no hair, no gender.
- One camera for every drawing: three-quarters from the front (38°), 14° from above, orthographic, on a floor grid.
- Drawn far to near: the far side of the body as faint wire (seen through), the bar and plates as wire, the near side as tinted glass shaded by one light from the upper left, each face outlined; then the outline, made of the faces seen edge-on, in `--ink` (with a blurred halo in the dark theme).
- Family figures are 16:10, lift figures 4:3, each viewBox fitted to its drawing. The athlete is therefore not at the same scale from one drawing to the next.
- Weight: about 80 to 100 KB per file, 20 to 26 KB compressed, coordinates written as relative integers. Serve `assets/lifts/` compressed (gzip or Brotli) and cached. A board with five families loads about 120 KB of figures over the wire.

## Adding or changing a figure

1. Add a pose function (side-plane joints, as in a side view), its stance and grip in `WIDTHS`, and a line to `LIFTS` in [`../tools/lift_figures.py`](../tools/lift_figures.py); or reuse a pose.
2. Run `uv run --python 3.12 docs/ui-design/design-system/tools/lift_figures.py` from the repository root (standard library only). It rewrites every file in `assets/lifts/` and `lifts.json`.
3. Look at the result in the [specimen](../specimens/domain.html#s-liftfig), in both themes, and add the line to the table above with its source.

## Open points

- **Families and figures in the data.** The board needs each lift's family, and the lift page its figure and muscles. Lifts are rows in a shared table and athletes can add their own (#27), which go to "Autres lifts". `lifts.json` written here holds the families and, keyed by the exact catalogue name, each lift's family, figure and muscles; a `family` column on `lifts` filled from the seed is another way. That is for the architect and the developer to decide. Whether an athlete may pick a family when adding a lift is for the product owner; the design assumes not.
- **A family with a single lift on the board** shows the same name twice ("Deadlift", then the "Deadlift" row). Accepted: the row is the link and carries the PRs.
- **Story.** No issue covers this yet; #35 (board, now grouped by family) and #36 (lift page) would each gain criteria. For the product owner to write up.
- **Seen in a browser.** The figures were rendered and looked at as images; the two pages using them have not been seen in a browser (see the design system [status](../README.md)).
