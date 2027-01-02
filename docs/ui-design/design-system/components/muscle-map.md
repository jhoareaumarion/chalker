# Muscle map

Specimen: [`../specimens/domain.html#s-liftfig`](../specimens/domain.html#s-liftfig). Styles: "Lift families and the muscle map" in section 5 of [`../css/chalker.css`](../css/chalker.css). Reference drawing: [`../assets/body-map.svg`](../assets/body-map.svg). Data: [`../assets/lifts.json`](../assets/lifts.json). Generator: [`../tools/body_map.py`](../tools/body_map.py).

Status: proposal, 2026-12-05, at the owner's request: first a posed wireframe figure per lift, then "something close to the Strava muscle map". Covered by stories #35 (PR board, grouped by family) and #36 (lift page).

## What it is

A flat body chart, front and back side by side, cut into muscle groups with a small gap between parts. Every part is neutral; the muscles a lift works are coloured on three levels, from orange to a deep red-brown in the light theme and from a burnt orange to a pale one in the dark theme. The same drawing serves every lift: only the colouring changes. Its own drawing, in the manner of the muscle maps of training apps; not a copy of any of them.

It is a diagram drawn by the server, like the skill tree: inline SVG, coloured by `chalker.css` from the tokens, so it follows the theme with nothing else to do. It carries nothing the text does not: the lift page writes the muscles out.

## Where it appears

| Place | Size | Content |
| --- | --- | --- |
| Lift page ([`lift.html`](../../mockups/lift.html)) | Across a card under the title, at most 208 px wide (260 px tall) | The map, then "Muscles sollicités" as a definition list: "Principaux", "Secondaires", "En soutien", each with a swatch of its colour; stacked on a phone, three columns from 800 px. A level with no muscle is left out. A lift without a map has no card at all. |
| Session detail (#61) | As on the lift page | One map for the whole session (lifts of Strength parts and movements listed on parts, #60): hard sets count against fixed thresholds, and warm-up work does not (ADR 0020). Same card as the lift page; left out when no muscle reaches a level. |
| Muscle review (#374, #386) | As on the lift page | "Fatigue estimée" on the detail view opened by the home tile, with the levels "Élevée", "Modérée" and "Légère" (ADR 0036; the levels start at 10, 5 and 2). Without a level, the card keeps its title and one sentence, and no map. |
| Muscle review, volume (#387) | As on the lift page | "Volume d'entraînement" above the fatigue, in blue-green (`map-volume` on the `svg.bodymap`, `heat-volume-1` to `3`), with the levels "Élevé", "Moyen" and "Faible" and a fourth row, "Aucun", marked by `heat-off`, for the muscles not worked. Its gradients are in the shared defs (`bm-volume-1` to `3`). A card of the page that follows another one leaves the defs out. |
| Home tile, priority (#388) | Within a skillset-sized tile, at most 13 rem wide | The map in blue (`map-priority`), then the levels as tile blocks: see [domain](domain.md#muscle-review-tile). The map is the same drawing, with its own gradients (`bm-priority-1` to `3`) in the shared defs. |

Nowhere else: not in the record form, not in the session list, and not on the PR board, whose rows show the [lift pictogram](lift-pictogram.md).

The families of the catalogue:

| Family | Lifts |
| --- | --- |
| Squat | Back squat, Front squat, Overhead squat, Thruster |
| Deadlift | Deadlift, Sumo deadlift, Romanian deadlift, Hip thrust |
| Press | Bench press, Strict press, Push press, Push jerk, Split jerk |
| Clean | Clean, Squat clean, Power clean, Hang power clean, Hang clean, Muscle clean, Clean and jerk |
| Snatch | Snatch, Power snatch, Hang power snatch, Sots press |

## Markup

The parts of the map, with their order and their `data-muscle`, are in [`../assets/body-map.svg`](../assets/body-map.svg). The server writes that markup inline, without `xmlns` and `data-muscle`, and adds `bm-1`, `bm-2` or `bm-3` to each part of a muscle the lift works. Muscle ids: `quads`, `glutes`, `hamstrings`, `calves`, `erectors`, `abs`, `lats`, `traps`, `pecs`, `delts`, `biceps`, `triceps`, `forearms`. Parts without an id (head, neck, hands, knees, shins, feet, adductors) are never coloured.

```html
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
- A map is about 28 KB of markup, about 10 KB compressed. Worth a partial view in the application.

## Colour

Nine tokens, each with a light and a dark value, documented in [colour](../foundations/colour.md):

| State | Light | Dark |
| --- | --- | --- |
| Silhouette fill `--body-fill` | `#f1f5f9` | `#cbd2da` |
| Silhouette outline `--body-stroke` (1.25 px, at any size; 0.75 px on the board) | `#94a3b8` | `#7d8a9b` |
| Not worked, intensity 0 `--muscle-off` | `#e2e8f0` | `#bac3ce` |
| En soutien, 1: radial `--muscle-1-core` → `-edge` | `#f0872b` → `#d87a27` | `#f0872b` → `#d87a27` |
| Secondaires, 2 | `#cf4f0a` → `#ba4709` | `#cf4f0a` → `#ba4709` |
| Principaux, 3 | `#8a2108` → `#7c1e07` | `#8a2108` → `#7c1e07` |

Each gradient is centred a little above the middle of the muscle (45 %), so a belly reads lit from above. The legend swatches use the same gradients. The map sits on the card colour of the app (`--bg` band in the lift card, `--surface` on the board), not on a background of its own.

The levels are steps of lightness, darker for more in both themes (owner, 2026-12-20), so that they stay apart with a colour-vision deficiency. Measured on the core colours, simulating protanopia, deuteranopia and tritanopia (OKLab ΔE×100): adjacent levels differ by 12 or more, and the lowest level from an unworked muscle by 24 or more in the light theme, 13 or more in the dark one. In the dark theme the silhouette is a light grey, so as not to glare: any darker, the levels would come too close to the unworked muscles. The highest level is dark on the dark card (1.4:1 to 1.7:1), so outside the silhouette it always has an edge: the border of the swatch, and on the home tile a ring around the disc and the bullets.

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
| Strict press | Épaules | Triceps, abdominaux | Fessiers, lombaires, trapèzes, pectoraux | [8], ADR 0020 |
| Push press, push jerk, split jerk | Épaules, triceps | Quadriceps, fessiers, abdominaux, trapèzes | Mollets, lombaires | press [8] plus the leg drive; no direct EMG comparison found |
| Clean, squat clean, hang clean | Fessiers | Quadriceps, ischio-jambiers, lombaires, trapèzes, épaules | Mollets, abdominaux, avant-bras | [11], ADR 0020 |
| Power clean, hang power clean | Fessiers | Quadriceps, ischio-jambiers, lombaires, trapèzes, épaules | Mollets, abdominaux, avant-bras | [11], ADR 0020 |
| Muscle clean | Trapèzes, épaules | Fessiers, ischio-jambiers, lombaires | Abdominaux, avant-bras | ADR 0020; no study of its own |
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

### Movements (#60)

Not lifts: listed on AMRAP, For Time and EMOM parts. Same three levels, same method. Where no study measures the movement itself, the levels combine the studies of the movements it is made of, and the basis says so. Researched on 2026-12-06.

| Movement | Principaux | Secondaires | En soutien | Basis |
| --- | --- | --- | --- | --- |
| Run | Quadriceps, fessiers, mollets | Ischio-jambiers | Lombaires, abdominaux | [12] [13] |
| Ski erg | Abdominaux, grand dorsal, triceps | Fessiers, pectoraux, épaules | Quadriceps, lombaires, avant-bras | [14] [15] [16]: double poling; no SkiErg study read |
| Bike erg | Quadriceps, fessiers | Ischio-jambiers, mollets | Lombaires, abdominaux | [17] [18]: cycling; no study of the erg itself |
| Row erg | Quadriceps, fessiers, grand dorsal | Ischio-jambiers, lombaires, trapèzes, biceps | Mollets, abdominaux, épaules, avant-bras | [19] [20] [21] |
| Echo bike | Quadriceps, fessiers | Ischio-jambiers, grand dorsal, épaules, biceps, triceps | Mollets, abdominaux, pectoraux, avant-bras | [17] [18] [22]: cycling plus arm cranking; no direct study |
| Pull-up | Grand dorsal, biceps | Trapèzes, pectoraux, avant-bras | Lombaires, abdominaux, épaules | [23] [24] [25]: kipping: less lats and biceps, more abs |
| Chest-to-bar pull-up | Grand dorsal, biceps | Abdominaux, trapèzes, pectoraux, épaules, avant-bras |  | [23] [24] [25]: pull-up plus the extra range; no direct study |
| Muscle-up | Grand dorsal, triceps | Trapèzes, pectoraux, épaules, biceps, avant-bras | Abdominaux | [23] [26] [27]: pull-up plus bar dip |
| Box muscle-up | Grand dorsal, triceps | Trapèzes, pectoraux, épaules, biceps, avant-bras | Quadriceps, abdominaux | [23] [24] [27]: muscle-up with leg help; no direct study |
| Kipping muscle-up | Grand dorsal, triceps | Abdominaux, trapèzes, pectoraux, épaules, biceps, avant-bras | Fessiers | [25] [26] [27]: kip by analogy with the kipping pull-up; no direct study |
| Ring muscle-up | Grand dorsal, biceps, triceps | Trapèzes, pectoraux, épaules, avant-bras | Abdominaux | [26] [27]: more biceps and forearms than on the bar |
| Ring row | Grand dorsal, trapèzes, biceps | Épaules | Fessiers, lombaires, abdominaux, avant-bras | [28]: inverted row, by analogy |
| Burpee | Quadriceps, fessiers | Mollets, abdominaux, pectoraux, épaules, triceps | Ischio-jambiers, lombaires | [29] [30] [31] [32] [33]: squat, jump and push-up; no direct study |
| Burpee broad jump | Quadriceps, fessiers, mollets | Ischio-jambiers, abdominaux, pectoraux, épaules, triceps | Lombaires | [30] [31] [32]: burpee plus broad jump; no direct study |
| Burpee over the bar | Quadriceps, fessiers | Mollets, abdominaux, pectoraux, épaules, triceps | Ischio-jambiers, lombaires | [30] [31] [32]: burpee plus a two-foot jump; no direct study |
| Handstand push-up | Épaules, triceps | Trapèzes | Lombaires, abdominaux, pectoraux, avant-bras | [8] [34] [35]: press plus handstand; no direct study |
| Wall walk | Épaules | Abdominaux, trapèzes, triceps | Fessiers, lombaires, pectoraux, avant-bras | [36] [32] [34] [35]: plank plus handstand; no direct study |
| Air squat | Quadriceps | Fessiers | Ischio-jambiers, mollets, lombaires, abdominaux | [1] [29]: back squat without load |
| Push-up | Pectoraux, triceps | Abdominaux, épaules | Quadriceps, fessiers, lombaires | [36] [32] |
| Knee push-up | Pectoraux, triceps | Épaules | Abdominaux | [37] [36]: push-up at about 49 % of body mass; no direct EMG |
| Wall ball | Quadriceps, fessiers, épaules | Lombaires, abdominaux, triceps | Mollets, trapèzes | [1] [8]: as the thruster; no direct study |
| Single under | Mollets | Quadriceps | Fessiers, ischio-jambiers, abdominaux, épaules, avant-bras | [38] [39] |
| Double under | Mollets | Quadriceps, fessiers, avant-bras | Ischio-jambiers, abdominaux, épaules | [38] [39] [40]: single under plus double-under kinematics; no direct EMG |
| Bicep curl | Biceps | Avant-bras | Épaules | [41] [42] |
| Russian twist | Abdominaux |  |  | [43] [44]: twisting sit-up and rotational throw; no direct study |
| American kettlebell swing | Fessiers, ischio-jambiers | Lombaires, abdominaux, épaules, avant-bras | Quadriceps, grand dorsal, trapèzes | [45] [46] [47] [48]: shoulders from the overhead finish, no shoulder EMG |
| Russian kettlebell swing | Fessiers, ischio-jambiers | Lombaires, avant-bras | Quadriceps, abdominaux, épaules | [45] [46] [49] [47] |
| Farmer carry | Trapèzes, avant-bras | Fessiers, lombaires, abdominaux | Quadriceps, mollets | [50] [51] [52]: trapezius inferred, no EMG |
| Handstand walk | Trapèzes, épaules, avant-bras | Abdominaux, triceps | Lombaires, pectoraux | [34] [35] [53]: handstand EMG; no study of the walk |
| Walking lunge | Quadriceps, fessiers | Ischio-jambiers | Mollets, lombaires, abdominaux | [54] [55] |
| Front lunge | Quadriceps, fessiers | Ischio-jambiers | Mollets, lombaires, abdominaux | [56] [55] [54] |
| Back lunge | Quadriceps, fessiers | Ischio-jambiers | Mollets, lombaires, abdominaux | [57] [56] |
| Front rack lunge | Quadriceps, fessiers | Ischio-jambiers, lombaires, abdominaux | Mollets, trapèzes, épaules | [56] [55] [1]: lunge plus front-rack load; no direct study |
| Overhead lunge | Quadriceps, fessiers | Ischio-jambiers, lombaires, abdominaux, trapèzes, épaules | Mollets, triceps | [56] [55] [3] [8]: lunge plus overhead hold; no direct study |
| Devil press | Fessiers, lombaires | Quadriceps, ischio-jambiers, abdominaux, trapèzes, pectoraux, épaules, triceps | Mollets, avant-bras | [36] [33] [11] [45] [46]: burpee plus dumbbell snatch; no direct study |
| Box step-up | Quadriceps, fessiers | Ischio-jambiers | Mollets, lombaires, abdominaux | [58] [29] |
| Box jump over | Quadriceps, fessiers, mollets | Ischio-jambiers | Lombaires, abdominaux, épaules | [30] [58]: jump plus step-up; no direct study |
| Toes-to-bar | Abdominaux | Grand dorsal, avant-bras | Quadriceps, épaules | [44]: hanging leg raise by analogy; no direct study |
| Box jump | Quadriceps, fessiers, mollets | Ischio-jambiers | Lombaires, abdominaux | [30]: two-foot jump; no direct study |
| Box chest-to-bar pull-up | Grand dorsal, biceps | Abdominaux, trapèzes, pectoraux, épaules, avant-bras |  | as the chest-to-bar pull-up, with leg help; no direct study |
| Single-leg box pull-up | Grand dorsal, biceps | Trapèzes, pectoraux, avant-bras | Lombaires, abdominaux, épaules | as the pull-up, with one leg helping; no direct study |
| Single-leg box chest-to-bar pull-up | Grand dorsal, biceps | Abdominaux, trapèzes, pectoraux, épaules, avant-bras |  | as the chest-to-bar pull-up, with one leg helping; no direct study |
| Single-leg box muscle-up | Grand dorsal, triceps | Trapèzes, pectoraux, épaules, biceps, avant-bras | Quadriceps, abdominaux | as the box muscle-up; no direct study |
| Box knee raise | Abdominaux | Avant-bras | Quadriceps, grand dorsal | [44]: hanging knee raise by analogy, feet helped by the box; no direct study |
| Plank | Abdominaux |  | Épaules, quadriceps | [59] [60]: abdominals and obliques lead, lower back barely active |
| Side plank | Abdominaux | Lombaires | Fessiers, épaules | [59]: side bridge: external oblique first, then lumbar paraspinals; glutes and shoulders not measured |
| Hollow hold | Abdominaux |  | Quadriceps | level set by ADR 0020; no direct study |
| Arch hold | Lombaires | Fessiers | Ischio-jambiers, épaules, trapèzes | [61]: dynamic back and hip extensions, by analogy; no study of the hold |
| L-sit | Abdominaux, quadriceps | Triceps | Épaules, grand dorsal, avant-bras | convention; no study read |
| Handstand hold | Épaules, trapèzes | Triceps, avant-bras | Lombaires, abdominaux | [34] [35] |
| Wall sit | Quadriceps | Fessiers | Ischio-jambiers, mollets | [1] [29]: the bottom of a squat, held, by analogy; no study read |
| Dead hang | Avant-bras |  | Grand dorsal, trapèzes, épaules | convention; no study read |
| Chin-over-bar hold | Grand dorsal, biceps | Trapèzes, avant-bras | Abdominaux, pectoraux | [23] [24]: the top of a pull-up, held, by analogy |
| Ring support hold | Triceps | Pectoraux, épaules | Abdominaux, trapèzes, avant-bras | [27]: the top of a ring dip, held, by analogy |
| Front rack hold | Abdominaux, lombaires | Trapèzes, épaules | Quadriceps, fessiers | [1]: front squat without the squat, by analogy; no study read |
| Overhead hold | Épaules, trapèzes | Triceps, abdominaux, lombaires | Fessiers, avant-bras | [3] [8]: overhead squat and press, by analogy; no study read |

Sources for the movements, continuing the list above (abstracts or full text read on 2026-12-06; "abstract" marks those read as an abstract only):

12. Kyröläinen H. et al. (2005), *Changes in muscle activity with increasing running speed*, J Sports Sci (abstract). https://europepmc.org/abstract/MED/16194986
13. Hamner S. R., Seth A., Delp S. L. (2010), *Muscle contributions to propulsion and support during running*, J Biomech. https://pmc.ncbi.nlm.nih.gov/articles/PMC2973845
14. Holmberg H.-C. et al. (2005), *Biomechanical analysis of double poling in elite cross-country skiers*, Med Sci Sports Exerc (abstract). https://europepmc.org/abstract/MED/15870635
15. Torvik P. Ø. et al. (2022), *A comparison of double poling physiology and kinematics between long-distance and all-round cross-country skiers*, Front Sports Act Living. https://www.frontiersin.org/journals/sports-and-active-living/articles/10.3389/fspor.2022.849731/full
16. Rosso V. et al. (2017), *Biomechanics of simulated versus natural cross-country sit skiing*, J Electromyogr Kinesiol (abstract). https://europepmc.org/abstract/MED/27889683
17. Hug F., Dorel S. (2009), *Electromyographic analysis of pedaling: a review*, J Electromyogr Kinesiol (abstract). https://europepmc.org/abstract/MED/18093842
18. Pouliquen C. et al. (2021), *Impact of power output on muscle activation and 3D kinematics during an incremental test to exhaustion in professional cyclists*, Front Sports Act Living. https://pmc.ncbi.nlm.nih.gov/articles/PMC7988189/
19. Turpin N. A. et al. (2011), *Effect of power output on muscle coordination during rowing*, Eur J Appl Physiol (abstract). https://europepmc.org/abstract/MED/21451939
20. Gee T. I. et al. (2022), *Reliability of electromyography during 2000 m rowing ergometry*, Sport Sci Health. https://www.springermedizin.de/reliability-of-electromyography-during-2000-m-rowing-ergometry/23458710
21. Nowicky A. V. et al. (2005), *The impact of ergometer design on hip and trunk muscle activity patterns in elite rowers*, J Sports Sci Med. https://www.jssm.org/jssm-04-18.xml-Fulltext
22. Alizadeh S. et al. (2024), *Neuromechanical differences between pronated and supinated forearm positions during upper-body Wingate tests*, J Sports Sci Med. https://pmc.ncbi.nlm.nih.gov/articles/PMC11149067
23. Youdas J. W. et al. (2010), *Surface electromyographic activation patterns and elbow joint motion during a pull-up, chin-up, or perfect-pullup rotational exercise*, J Strength Cond Res (abstract). https://europepmc.org/abstract/MED/21068680
24. Dickie J. A. et al. (2017), *Electromyographic analysis of muscle activation during pull-up variations*, J Electromyogr Kinesiol (abstract). https://europepmc.org/abstract/MED/28011412
25. Dinunzio C. et al. (2017), *Kinematic and muscle activation differences between a standard pull-up and a dynamic CrossFit "kipping" pull-up*, Int J Exerc Sci Conf Proc. https://digitalcommons.wku.edu/ijesab/vol8/iss5/61
26. Walker C. W. et al. (2017), *Comparison of muscle activity during a ring muscle up and bar muscle up*, Int J Exerc Sci Conf Proc. https://digitalcommons.wku.edu/ijesab/vol11/iss5/28/
27. McKenzie A. et al. (2022), *Bench, bar, and ring dips: do kinematics and muscle activity differ?*, Int J Environ Res Public Health. https://pmc.ncbi.nlm.nih.gov/articles/PMC9603242/
28. Youdas J. W. et al. (2016), *Activation of spinal stabilizers and shoulder complex muscles during an inverted row using a portable pull-up device and body weight resistance*, J Strength Cond Res (abstract). https://europepmc.org/abstract/MED/26422610 ; and Fenwick C. M. et al. (2009), *Comparison of different rowing exercises*, J Strength Cond Res (abstract). https://europepmc.org/abstract/MED/19197209
29. Lubahn A. J. et al. (2011), *Hip muscle activation and knee frontal plane motion during weight bearing therapeutic exercises*, Int J Sports Phys Ther. https://pmc.ncbi.nlm.nih.gov/articles/PMC3109897
30. Robertson D. G., Fleming D. (1987), *Kinetics of standing broad and vertical jumping*, Can J Sport Sci (abstract). https://europepmc.org/abstract/MED/3594313
31. Snarr R. L., Esco M. R. (2013), *Electromyographic comparison of traditional and suspension push-ups*, J Hum Kinet. https://pmc.ncbi.nlm.nih.gov/articles/PMC3916913
32. Calatayud J. et al. (2014), *Muscle activity levels in upper-body push exercises with different loads and stability conditions*, Phys Sportsmed (abstract). https://europepmc.org/abstract/MED/25419894
33. Di Pietro A., Di Puccio F. (2024), *Biomechanical analysis of the burpee push-up using predicted ground reaction forces*, ISBS Proceedings. https://commons.nmu.edu/isbs/vol42/iss1/261
34. Kochanowicz A. et al. (2018, 2019), handstand EMG in gymnasts: *Relationship between postural control and muscle activity during a handstand*, Hum Mov Sci, and *Changes in the muscle activity of gymnasts during a handstand on various apparatus*, J Strength Cond Res (abstracts). https://europepmc.org/abstract/MED/29471194
35. McDonald M. et al. (2025), *Biomechanical analyses of the handstand: a systematic review*, Front Sports Act Living. https://pmc.ncbi.nlm.nih.gov/articles/PMC12745452/
36. Marcolin G. et al. (2015), *Selective activation of shoulder, trunk, and arm muscles: a comparative analysis of different push-up variants*, J Athl Train. https://pmc.ncbi.nlm.nih.gov/articles/PMC4732391
37. Wurm B. et al. (2010), *Kinetic analysis of several variations of push-ups*, ISBS Proceedings. https://ojs.ub.uni-konstanz.de/cpa/article/view/4457
38. Lin Y. et al. (2022), *The influence of different rope jumping methods on adolescents' lower limb biomechanics during the ground-contact phase*, Children. https://pmc.ncbi.nlm.nih.gov/articles/PMC9139829
39. Kaewjaratwilai T. et al. (2025), *Are there sex differences in lower-limb biomechanics and muscle activation during rope jumping in Muay Thai athletes?*, Sports. https://pmc.ncbi.nlm.nih.gov/articles/PMC12656257
40. Zhang K. et al. (2026), *Biomechanical determinants of ceiling-tempo double-under performance in world and junior national champions*, Life. https://pmc.ncbi.nlm.nih.gov/articles/PMC13412236
41. Marcolin G. et al. (2018), *Differences in electromyographic activity of biceps brachii and brachioradialis while performing three variants of curl*, PeerJ. https://pmc.ncbi.nlm.nih.gov/articles/PMC6047503
42. Coratella G. et al. (2023), *Biceps brachii and brachioradialis excitation in biceps curl exercise: different handgrips, different synergy*, Sports (abstract). https://europepmc.org/abstract/MED/36976950
43. Kawama R. et al. (2022), *Side-to-side difference in electromyographic activity of abdominal muscles during asymmetric exercises*, J Sports Sci Med. https://pmc.ncbi.nlm.nih.gov/articles/PMC9741726
44. Oliva-Lozano J. M., Muyor J. M. (2020), *Core muscle activity during physical fitness exercises: a systematic review*, Int J Environ Res Public Health. https://pmc.ncbi.nlm.nih.gov/articles/PMC7345922/
45. Van Gelder L. H. et al. (2015), *EMG analysis and sagittal plane kinematics of the two-handed and single-handed kettlebell swing*, Int J Sports Phys Ther. https://pmc.ncbi.nlm.nih.gov/articles/PMC4637916
46. McGill S. M., Marshall L. W. (2012), *Kettlebell swing, snatch, and bottoms-up carry: back and hip muscle activation, motion, and low back loads*, J Strength Cond Res (abstract). https://europepmc.org/abstract/MED/21997449
47. Andersen V. et al. (2019), *Trunk muscle activity in one- and two-armed American kettlebell swing in resistance-trained men*, Sports Med Int Open. https://pmc.ncbi.nlm.nih.gov/articles/PMC6428676
48. Bullock G. S. et al. (2017), *Kinematic and kinetic variables differ between kettlebell swing styles*, Int J Sports Phys Ther (abstract). https://europepmc.org/abstract/MED/28593086
49. Abuwarda K., Akl A.-R. (2024), *Assessment of trunk and shoulder muscle asymmetries during two-armed kettlebell swings*, Front Sports Act Living. https://www.frontiersin.org/journals/sports-and-active-living/articles/10.3389/fspor.2024.1497826/full
50. McGill S. M. et al. (2009), *Comparison of different strongman events: trunk muscle activation and lumbar spine motion, load, and stiffness*, J Strength Cond Res (abstract). https://europepmc.org/abstract/MED/19528856
51. Ellestad S. H. et al. (2024), *The quantification of muscle activation during the loaded carry movement pattern*, Int J Exerc Sci. https://pmc.ncbi.nlm.nih.gov/articles/PMC11042841
52. Hassan A. et al. (2025), *Effects of load, walking direction, and lifting straps on upper limb muscle activation during the farmer's walk*, Int J Exerc Sci Conf Proc (abstract). https://digitalcommons.wku.edu/ijesab/vol15/iss7/23
53. Angioi M. et al. (2026), *Exploring handstand walking biomechanics and shoulder pain*, Sci Rep. https://repository.essex.ac.uk/43334/
54. Bezerra E. S. et al. (2021), *Influence of trunk position during three lunge exercises on muscular activation in trained women*, Int J Exerc Sci. https://pmc.ncbi.nlm.nih.gov/articles/PMC8136561/
55. Riemann B. L. et al. (2012), *Biomechanical analysis of the anterior lunge during 4 external-load conditions*, J Athl Train. https://pmc.ncbi.nlm.nih.gov/articles/PMC3396296
56. Muyor J. M. et al. (2020), *Electromyographic activity in the gluteus medius, gluteus maximus, biceps femoris, vastus lateralis, vastus medialis and rectus femoris during the monopodal squat, forward lunge and lateral step-up*, PLoS One. https://pmc.ncbi.nlm.nih.gov/articles/PMC7112217
57. Park S. et al. (2016), *Comparative analysis of lunge techniques: forward, reverse, walking lunge*, ISBS Proceedings (n = 4). https://ojs.ub.uni-konstanz.de/cpa/article/view/6941
58. Simenz C. J. et al. (2012), *Electromyographical analysis of lower extremity muscle activation during variations of the loaded step-up exercise*, J Strength Cond Res (abstract). https://europepmc.org/abstract/MED/22237139
59. Escamilla R. F. et al. (2016), *Muscle activation among supine, prone, and side position exercises with and without a Swiss ball*, Sports Health. https://pmc.ncbi.nlm.nih.gov/articles/PMC4922527
60. García-Jaén M. et al. (2020), *Influence of abdominal hollowing maneuver on the core musculature activation during the prone plank exercise*, Int J Environ Res Public Health. https://pmc.ncbi.nlm.nih.gov/articles/PMC7600276
61. Konrad P. et al. (2001), *Neuromuscular evaluation of trunk-training exercises*, J Athl Train. https://pmc.ncbi.nlm.nih.gov/articles/PMC155519

Sources 59 to 61 were read on 2026-12-12, in part (abstract, methods and tables). For a static hold, "read" means what the muscles do to keep the position; most have no direct study, and their levels are conventions to correct on real use.

### Warm-up movements (#220)

Light work, never measured for itself: every level below is a convention, with no study read, to correct on real use.

| Movement | Principaux | Secondaires | En soutien |
| --- | --- | --- | --- |
| Inchworm | Abdominaux, épaules | Ischio-jambiers, triceps | Lombaires, pectoraux |
| Scap pull-up | Grand dorsal, trapèzes | Avant-bras | Épaules |
| Band pull-apart | Trapèzes, épaules |  | Avant-bras |
| Scap push-up | Pectoraux | Trapèzes | Abdominaux, épaules, triceps |
| PVC pass-through | Épaules | Trapèzes, pectoraux | Grand dorsal |
| Dead bug | Abdominaux |  | Quadriceps, lombaires |
| Glute bridge | Fessiers | Ischio-jambiers | Lombaires, abdominaux |
| Cossack squat | Quadriceps, fessiers | Ischio-jambiers | Mollets, lombaires, abdominaux |
| Wrist circles | Avant-bras |  |  |

### Movements from data requests (#418)

Movements athletes added, completed by the seed. No study read: each level is taken from the closest movement above, to correct on real use.

| Movement | Principaux | Secondaires | En soutien | Basis |
| --- | --- | --- | --- | --- |
| Plate row | Grand dorsal, trapèzes | Biceps, avant-bras, lombaires | Épaules, ischio-jambiers, abdominaux | the barbell row, by analogy; the grip on the rim of the plate raises the forearms |
| Offset push-up | Pectoraux, triceps | Abdominaux, épaules | Quadriceps, fessiers, lombaires | [36]: the push-up, one hand raised; no direct study |
| Snatch Grip Bent over Row | Grand dorsal, trapèzes | Biceps, lombaires, avant-bras, épaules | Ischio-jambiers, abdominaux | the barbell row, by analogy; the wide grip takes the elbows out to the sides, which raises the shoulders (rear deltoid) |
| Half wall walk | Épaules | Abdominaux, trapèzes, triceps | Fessiers, lombaires, pectoraux, avant-bras | the wall walk, by analogy: the same walk up, stopped halfway (chalker-feedbacks#20) |
| DB Snatch | Fessiers, lombaires, trapèzes | Quadriceps, ischio-jambiers, abdominaux, épaules, triceps | Mollets, avant-bras | the power snatch, by analogy; the lighter load asks less of the calves, and the one-hand grip works the forearms (chalker-feedbacks#25) |
| DB Front squat | Quadriceps, fessiers | Lombaires, abdominaux | Ischio-jambiers, mollets, trapèzes, épaules | the front squat, by analogy; the shoulders hold the dumbbells, as in the front rack lunge with dumbbells |
| DB Power clean | Fessiers | Quadriceps, ischio-jambiers, lombaires, trapèzes, épaules | Mollets, abdominaux, avant-bras | the power clean, by analogy: the same pull, with a dumbbell in each hand (#1413) |
| DB Hang power clean | Fessiers | Quadriceps, ischio-jambiers, lombaires, trapèzes, épaules | Mollets, abdominaux, avant-bras | the hang power clean, by analogy: the same pull, with a dumbbell in each hand (#1417) |

### Movements of the benchmarks (#615)

Movements a benchmark needs that the seed did not have (ADR 0047). No study read: each level is taken from the closest movement above, to correct on real use.

| Movement | Principaux | Secondaires | En soutien | Basis |
| --- | --- | --- | --- | --- |
| Sit-up | Abdominaux |  |  | the GHD sit-up, by analogy (Annie) |
| Jumping pull-up | Grand dorsal, biceps | Quadriceps, trapèzes, avant-bras | Fessiers, mollets, abdominaux | the pull-up, the jump of the legs doing part of the pull (Helen Scaled and Beginner) |

## Drawing

- Front view on the left, back view on the right, in one 168 by 210 viewBox. No labels: front and back read from the body (pectorals and abdominals, or trapezius and glutes).
- Each figure is one continuous silhouette, mirrored from one contour: head, a neck that fades into the shoulders, hands hanging relaxed (fingers together, the thumb apart, the fingers parted by fine lines in `.bm-detail`), feet facing the viewer in the front view (toes parted by the same lines) and heels in the back view. The fine lines are hidden on the board's small maps. Inside it, the muscle bellies: tapered closed curves, mirrored left and right, separated by gaps where the silhouette fill shows.
- Front: upper trapezius, anterior deltoids, pectorals, biceps, forearms (two bellies), rectus abdominis in six, external obliques, rectus femoris, vastus lateralis, vastus medialis, adductors, tibialis anterior, the inner and outer calf.
- Back: trapezius, posterior deltoids, triceps, forearms, latissimus dorsi, erector spinae, gluteus medius and maximus, biceps femoris, semitendinosus, gastrocnemius (two heads).
- The levels are given per group (thirteen: quadriceps, glutes, hamstrings, calves, lower back, abdominals with the obliques, latissimus, trapezius, pectorals, shoulders, biceps, triceps, forearms); a group colours all its parts. The biceps group was added on 2026-12-06 for the session movements (#60). Adductors and tibialis are drawn but no catalogue entry lists them, so they stay at 0.

## Adding a lift or changing a level

1. Change `LIFTS` (or `MOVEMENTS` for a movement that is not a lift) in [`../tools/body_map.py`](../tools/body_map.py) (lift, family, muscles by level).
2. Run `uv run --python 3.12 docs/ui-design/design-system/tools/body_map.py` from the repository root (standard library only). It rewrites `assets/body-map.svg` and `assets/lifts.json`.
3. Add the line to the table above with its source, and look at the [specimen](../specimens/domain.html#s-liftfig) in both themes.

## Open points

- **Families and muscles in the data.** The board needs each lift's family, and the map each lift's muscles by level. Lifts are rows in a shared table and athletes can add their own (#27), which go to "Autres lifts" without a map. `lifts.json` written here holds them, keyed by the exact catalogue name; a `family` column and a muscle table filled from the seed is another way. That is for the architect and the developer to decide. An athlete does not pick a family or muscles when adding a lift: out of scope (owner, 2026-12-05).
- **A family with a single lift on the board** shows the same name twice ("Deadlift", then the "Deadlift" row). Accepted: the row is the link and carries the PRs.
- **Story.** Covered by #35 (board, grouped by family, with a small map per row) and #36 (the "Muscles sollicités" card on the lift page, above the PR history).
- **Seen in a browser.** The two pages were screenshotted in headless Chromium at 320 and 360 px in both themes; the specimen page was not.
