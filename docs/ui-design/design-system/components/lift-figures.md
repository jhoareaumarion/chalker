# Lift figures

Specimen: [`../specimens/domain.html#s-liftfig`](../specimens/domain.html#s-liftfig). Styles: "Lift figure" in section 5 of [`../css/chalker.css`](../css/chalker.css). Files: [`../assets/lifts/`](../assets/lifts/). Generator: [`../tools/lift_figures.py`](../tools/lift_figures.py).

Status: proposal, 2026-12-05, at the owner's request ("a wireframe man posing for the movement, the active muscle groups in a gradient"; then "3D wireframe men"). Not yet a story: see [Open points](#open-points).

## What it is

One drawing per catalogue lift: a 3D wireframe mannequin, seen at three-quarters from slightly above, in the characteristic position of the lift (bottom of the squat, bar off the floor, lockout, catch), with the barbell and its plates. The muscles the lift works are coloured on the mesh on three levels, from pale yellow to red-orange.

They are the only illustrations in the product. They name nothing and carry no information the text does not: the lift name is the title next to them, and the muscles are written out.

## Where it appears

| Place | Size | Content |
| --- | --- | --- |
| PR board card ([`prs.html`](../../mockups/prs.html)) | 56 px, in the title row, before the name | The figure, read as a pose: at this size the muscle shading is only a hint. A lift without a figure shows the barbell icon (`i-prs`) in the same box, so the names stay aligned. |
| Lift page ([`lift.html`](../../mockups/lift.html)) | 104 px (128 px from 360 px wide), in a card under the title, before the rep tabs | The figure, and the muscles worked as a definition list: "Principaux", "Secondaires", "En soutien", each with a swatch of its colour. A level with no muscle is left out. A lift without a figure has no card at all. |

Nowhere else: not in the record form, not in a session.

## Markup

```html
<!-- board card -->
<h2 class="item-title item-title-split item-title-thumb">
  <picture class="lift-thumb">
    <source srcset="/assets/lifts/back-squat-dark.svg" media="(prefers-color-scheme: dark)">
    <img src="/assets/lifts/back-squat.svg" alt="" width="56" height="56">
  </picture>
  <a class="stretched" href="…">Back squat</a>
  <svg class="icon" aria-hidden="true" focusable="false"><use href="…#i-chevron"/></svg>
</h2>

<!-- lift page -->
<section class="card lift-anatomy" aria-labelledby="muscles-h">
  <picture class="lift-anatomy-fig">…same, width and height 136…</picture>
  <div class="stack-sm">
    <h2 id="muscles-h">Muscles sollicités</h2>
    <dl class="muscle-levels">
      <div><dt><span class="heat heat-3" aria-hidden="true"></span>Principaux</dt><dd>Quadriceps, fessiers</dd></div>
      <div><dt><span class="heat heat-2" aria-hidden="true"></span>Secondaires</dt><dd>Ischio-jambiers, lombaires</dd></div>
      <div><dt><span class="heat heat-1" aria-hidden="true"></span>En soutien</dt><dd>Mollets, abdominaux</dd></div>
    </dl>
  </div>
  <p class="lift-anatomy-note muted small">Indicatif, d'après des études d'électromyographie.</p>
</section>
```

- `alt=""` always: the figure is decorative next to the name and the list. Do not describe the pose in an alt text.
- The figures are pictures, not inline SVG: two files per lift, `<slug>.svg` for the light theme and `<slug>-dark.svg` for the dark one, chosen by `<picture>`. Colours are written in the files as presentation attributes; there is no `<style>`, no class and no script in them, so no stylesheet and no Content-Security-Policy rule is involved. Serve them from `assets/lifts/` like the icon sprite.
- Muscle names are joined with ", ", the first capitalised, the others in lower case.

## Colour

Three figure-only tokens, the same in both themes, documented in [colour](../foundations/colour.md): `--heat-1` `#ffe98a` (en soutien), `--heat-2` `#ffb000` (secondaires), `--heat-3` `#e2470f` (principaux). The figures carry these values baked in; the legend swatches read the tokens. On the mesh each face is shaded by the light and outlined by the wire, so a pale zone still reads as a shape on the body.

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
- One camera for every lift: three-quarters from the front (38°), 16° from above, orthographic, on a floor grid. A face turned away from the viewer is dropped; the others are painted far to near, filled with a shade of their colour (one light, from the upper left) and outlined. The outlines are the wireframe.
- Colours per theme: the body is near white in light and slate grey in dark, the wire is `--ink-2` in light and near white in dark, the floor grid `--line-soft`, the plates a light grey that does not compete with the athlete. The heat colours are the same in both themes, shaded.
- Each file has a square viewBox fitted to its drawing. The athlete is therefore not at the same scale from one lift to the next: a standing press is smaller than a deep squat in the same box. This keeps the 56 px thumbnails readable.
- Weight: about 60 KB per file, 14 KB compressed; serve `assets/lifts/` compressed (gzip or Brotli) and cached. The ten thumbnails of a full board are about 140 KB over the wire.

## Adding or changing a figure

1. Add a pose function (side-plane joints, as in a side view), its stance and grip in `WIDTHS`, and a line to `LIFTS` in [`../tools/lift_figures.py`](../tools/lift_figures.py); or reuse a pose.
2. Run `uv run --python 3.12 docs/ui-design/design-system/tools/lift_figures.py` from the repository root (standard library only). It rewrites every file in `assets/lifts/` and `lifts.json`.
3. Look at the result in the [specimen](../specimens/domain.html#s-liftfig), in both themes, and add the line to the table above with its source.

## Open points

- **Which lift has which figure.** The figure depends on the lift, but lifts are rows in a shared table and athletes can add their own (#27). Something must map a seeded lift to its file and its muscles: `lifts.json` written here is one way (keyed by the exact catalogue name), a column on `lifts` another. That is for the architect and the developer to decide; the design only needs "a lift has a figure or not".
- **Story.** No issue covers this yet; #35 (board) and #36 (lift page) would each gain one criterion. For the product owner to write up.
- **Seen in a browser.** The figures were rendered and looked at as images; the two pages using them have not been seen in a browser (see the design system [status](../README.md)).
