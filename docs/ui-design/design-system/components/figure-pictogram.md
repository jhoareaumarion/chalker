# Figure pictogram and picks

Specimen: [`../specimens/domain.html#s-pick`](../specimens/domain.html#s-pick). Reference drawing: [`../assets/figure-pictograms.svg`](../assets/figure-pictograms.svg), written by [`../tools/stick_figures.py`](../tools/stick_figures.py). Styles: "Picks" in [`../css/chalker.css`](../css/chalker.css). Mockups: [`renfo-2-families.html`](../../mockups/renfo-2-families.html), [`renfo-3-choose.html`](../../mockups/renfo-3-choose.html).

## Figures

One stick figure per seeded movement and per skill (symbol id: the name as a slug, which is the skill's key), one per skillset (`family-<key>`) and one, `neutral`, for the movements athletes add. A movement and a skill of the same name are one symbol. Drawn on the 48 by 48 grid with the marks of the [lift pictogram](lift-pictogram.md), decorative: the name carries the meaning. A movement, skill or skillset added to the seed needs its figure; a test fails until it has one.

The drawings are not edited by hand: pose the figure in the generator, then run `python3 docs/ui-design/design-system/tools/stick_figures.py`. It writes this sprite and the copy the app serves.

### One skeleton

| Segment | Length on the grid |
| --- | --- |
| Head (radius) | 3.2 |
| Shoulder to the centre of the head | 4.8 |
| Torso | 10.5 |
| Upper arm | 6.5 |
| Forearm | 6.5 |
| Thigh | 8.8 |
| Shin | 8.8 |

- A limb seen at an angle may be drawn shorter, never longer.
- Joints bend the way human joints do, upside down too: elbows and knees are checked on the rendering. A neck stroke attaches the head.
- A side view faces right. A front view is used where the side hides the movement (sumo deadlift, Cossack squat, band pull-apart), and for the families pulling (chin over the bar), pushing (ring muscle-up) and inversion (handstand walk). Core is an L-sit, legs a pistol squat, rope a jump.

### Equipment and contacts

- One drawing of each thing: ground, wall, box, bar seen from its end, ring on its strap, rope, barbell (plate and hub), plate alone (with its hole), dumbbell, kettlebell, ball, ergs and bikes, band, PVC pipe.
- Contacts are real: hands on the bar, rings, rope or floor; feet on the box, wall or floor when they support the athlete. The generator stops when a limb cannot reach.
- A pull assisted by a box is drawn at the top: legs straight, feet clear of the box. Single leg: the other leg is held out.
- A jumping pull-up is drawn at the top of a low bar, knees bent and feet still on the floor, with an arrow up.
- The key position is recognisable: chin over the bar, chest to the bar, support above the bar, head to the floor.
- Variants differ only by what differs in the movement: single leg is the same figure with one leg extended, DB and KB the same figure with another load.

### Marks

| Mark | Meaning |
| --- | --- |
| Arrow | The way the athlete or the load goes |
| Curved arrow under, or around | Kipping, or butterfly |
| Dashed ring | Where the bar starts: on the floor, or at the hang |
| Dots | Turns of the rope |

### Colour

No colour is written in the sprite: the parts take the colour of the text (`currentColor`). On a skill or a skillset tile that is the skillset's colour. A movement with no skillset stays neutral. The classes (`lp-limb`, `lp-solid`, `lp-bar`, `lp-prop`…) and `data-part` let the stylesheet recolour the athlete or the equipment alone.

## On a session card

The closed card has a tile per movement and the open one a figure before each ([session card](domain.md#session-card)): the movement's own figure, or `neutral` for a movement athletes added. A page with many cards would repeat the drawings, so the server writes each figure once, as `<symbol id="fig-<slug>">` in an `svg.bm-defs` (`data-figure-defs`) before the first card, and each use is `<svg class="lift-picto" viewBox="0 0 48 48"><use href="#fig-<slug>"/></svg>`. The classes of the drawing still colour it: the rules match the symbol, and the colour comes from the text of the use. The script that adds older sessions adds the symbols they need to that `svg`.

## Picks

A checkbox drawn as a tile (`label.pick`): figure, name, note, and a mark in the corner. The native checkbox is kept, out of sight.

- Families: `ul.picks`, two per row, with `.gauge`, one segment per skill (achieved, started, not yet). Once two families are ticked, the script disables the others (`data-max-picks` on the list, #368): dashed, greyed, without a mark.
- Skills: `ul.pick-carousel`, one per chosen family, swiped natively, no script. The legend says how many skills are left to work on; started skills come first. Achieved skills (`li.is-achieved`) have their own carousel below, in `div.achieved-group`, under an `.eyebrow` heading that names the list; both stay hidden until the `achieved` box of `form.renfo-choice` is ticked, a picked skill excepted; `.if-achieved-hidden` is the line that shows only while they are hidden.
