# Equipment tiles

Specimen: [`../specimens/domain.html#s-gear`](../specimens/domain.html#s-gear). Reference drawing: [`../assets/equipment-pictograms.svg`](../assets/equipment-pictograms.svg). Styles: "Equipment tiles" in [`../css/chalker.css`](../css/chalker.css).

## What it is

What a planned Renfo needs, before its run (#340): each thing a small tile of the shape of a [pick](figure-pictogram.md), with nothing to select. `ul.gears` holds three `li.gear` per row: pictogram, `.gear-name` ("2 × 20 kg", or the name of what has no weight), `.gear-note` (what the weight is of, or "1 par côté" for a plate).

## The bar

The bar is not a plate: it has a wide tile of its own above them, `div.gear.gear-bar`, with its pictogram, its name ("1 × Barre 20 kg"), never cut, and the button "Changer de barre", which goes under the name when the tile is too narrow for both. The button opens, inside the tile, a `fieldset` with the [segments](forms.md) 10, 15 and 20 kg; choosing one closes it. The plates under it are headed by an `.eyebrow` that names the bar they are for, and the rest of the equipment by "Autre".

The page writes the name and the plates once per bar (`data-bar`), and the script shows those of the bar chosen: it holds no rule and no text of its own. Without the script there is no button, and the tiles are those of the profile's bar.

## Pictograms

One drawing per implement of the movement catalogue (symbol id: the implement's name), on the 48 by 48 grid and with the marks of the [lift pictogram](lift-pictogram.md). A plate is a ring drawn by the page, wider as the plate is heavier. Decorative: the name carries the meaning. An implement added to the catalogue needs its symbol; a test fails until it has one.
