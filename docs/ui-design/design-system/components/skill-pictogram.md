# Skill pictogram and picks

Specimen: [`../specimens/domain.html#s-pick`](../specimens/domain.html#s-pick). Reference drawing: [`../assets/skill-pictograms.svg`](../assets/skill-pictograms.svg). Styles: "Picks" in [`../css/chalker.css`](../css/chalker.css). Mockups: [`renfo-2-families.html`](../../mockups/renfo-2-families.html), [`renfo-3-choose.html`](../../mockups/renfo-3-choose.html).

## Pictograms

One drawing per skill (symbol id: the skill's key) and one per skillset (`family-<key>`), on the 48 by 48 grid and with the marks of the [lift pictogram](lift-pictogram.md). On a skill, a ring is the bar or the gymnastics ring, dots count the turns of the rope. Drawn in the skillset's colour, decorative: the name carries the meaning. A skill or skillset added to the tree needs its symbol; a test fails until it has one.

## Picks

A checkbox drawn as a tile (`label.pick`): pictogram, name, note, and a mark in the corner. The native checkbox is kept, out of sight.

- Skillsets: `ul.picks`, two per row, with `.gauge`, one segment per skill (achieved, started, not yet). Once two skillsets are ticked, the script disables the others (`data-max-picks` on the list, #368): dashed, greyed, without a mark.
- Skills: `ul.pick-carousel`, one per chosen skillset, swiped natively, no script. The legend says how many skills are left to work on; started skills come first. Achieved skills (`li.is-achieved`) have their own carousel below, in `div.achieved-group`, under an `.eyebrow` heading that names the list; both stay hidden until the `achieved` box of `form.renfo-choice` is ticked, a picked skill excepted; `.if-achieved-hidden` is the line that shows only while they are hidden.
