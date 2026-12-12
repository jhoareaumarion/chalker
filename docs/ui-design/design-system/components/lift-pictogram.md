# Lift pictogram

Specimen: [`../specimens/domain.html#s-picto`](../specimens/domain.html#s-picto). Reference drawing: [`../assets/lift-pictograms.svg`](../assets/lift-pictograms.svg). Styles: next to "Lift families and the muscle map" in section 5 of [`../css/chalker.css`](../css/chalker.css).

## What it is

A side view of an athlete facing right, in the position that tells a lift apart from the others (the sumo deadlift is seen from the front). Drawn on a 48 by 48 grid in the colour of the text.

| Mark | Meaning |
| --- | --- |
| Solid figure and ring | The key position, and the bar in it |
| Dashed ring | Where the bar starts: on the floor, or at the hang |
| Arrow | The bar goes up |

## Where it appears

First in each lift row of the PR board ([`prs.html`](../../mockups/prs.html)), 48 px square, before the lift's name. A lift the athletes added has none. The lift page keeps its [muscle map](muscle-map.md).

## Markup

The server writes the content of the lift's symbol inline, in `<svg class="lift-picto" viewBox="0 0 48 48" aria-hidden="true" focusable="false">`. The symbol's id is the lift's name as a slug (`back-squat`). The drawing is decorative: the name next to it carries the meaning. A lift added to the catalogue needs its symbol; a test fails until it has one.
