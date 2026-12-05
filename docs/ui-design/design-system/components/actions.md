# Actions

Specimen: [`../specimens/actions.html`](../specimens/actions.html). Styles: section 3 of [`../css/chalker.css`](../css/chalker.css).

## Button

`.btn`, on a `<button>` or on an `<a>` that leads to another page. Display face, capitals, 18 px, 2 px outline, at least 48 by 48 px. A long label wraps inside the button; it is never cut.

| Class | Look | Use | How many |
| --- | --- | --- | --- |
| `.btn` | Surface fill, ink outline | Any secondary action: "Modifier", "Changer", "Annuler", "Ajouter une série" | As needed |
| `.btn .btn-primary` | Accent fill, key shadow, 56 px | The one action the page exists for: "Nouvelle séance", "Enregistrer la séance", "Marquer comme acquis" | **One per page**, at most |
| `.btn .btn-danger` | Danger text and outline | The entry to a destructive action: "Supprimer", remove a part | As needed |
| `.btn .btn-danger-solid` | Danger fill | The final "yes" of a destructive confirmation, and only there | One, on a confirmation |

Modifiers: `.btn-block` (full width), `.btn-sm` (16 px text, tighter padding, still 48 px tall: "Se déconnecter" in the top bar), `.btn-icon` (48 px square, icon only; see [iconography](../foundations/iconography.md) for when that is allowed).

An icon may precede the label. The same action always has the same icon (plus for create, tick for save, bin for delete).

### States

| State | Look | How it is set |
| --- | --- | --- |
| Default | As above | |
| Hover (mouse only) | The outline thickens by 1 px, inwards | `@media (hover: hover)` so a touch screen never keeps a stuck hover |
| Focus | 3 px focus ring, 2 px away | `:focus-visible` |
| Pressed | Moves down 2 px; the primary loses its shadow and moves 3 px | `:active` |
| Unavailable | Dashed outline in secondary ink, no fill, no shadow | `disabled` on a button; `aria-disabled="true"` on a link rendered without `href` |
| Busy | Label kept, a half ring turns after it, progress cursor | `.htmx-request` (set by htmx) or `.is-busy` |

**Unavailable is not hidden.** A control that cannot be used now but could in another state stays in place, dashed: move up on the first part, remove on the only part, "add a part" at ten parts. That keeps the layout still and shows that the action exists. An unavailable control must have its reason nearby when the reason is not obvious (a hint under the group).

**Busy** exists only where htmx sends a request without a page load. The button that was pressed shows it, and is disabled until the response replaces the region (`hx-disabled-elt="this"`), so a second tap cannot send the form twice. With a plain form post there is no busy state: the browser's own loading indication applies. Under reduced motion the ring is still.

### Wording

A verb in the infinitive, saying what will happen to what: "Enregistrer la séance", not "OK" or "Valider". The confirm button of a destructive action repeats the verb ("Supprimer"), never "Oui". See [voice and copy](../content/voice-and-copy.md).

## Button row

`.btn-row`: two or three equal buttons side by side that wrap when they would be under 8 rem each. For actions of equal weight at the end of a detail page ("Modifier", "Supprimer"), and inside the dialog.

## Text link

`.text-link`: a link with an 18 px icon, weight 600, 48 px tall. Three uses:

- **Back to the parent list**, first element of a detail page: chevron-left icon, then the name of the list ("Séances", "PRs", "Skills"), not the word "Retour".
- **Forward to a related page**, in the page head: the label, then a chevron-right icon ("Tous les lifts").
- **A quiet action on a row**: "Modifier" on each record. Its accessible name says which row ("Modifier le record du 14 nov. 2026, 105 kg").

In the focus bar the same component is the way out of a task: chevron-left and "Annuler".

A link inside a sentence needs no class: it is underlined, in the colour of the text, and the underline thickens on hover.

## Link tabs

`ul.tabs` inside a labelled `nav`: two or three views of the same thing, each with its own URL (1RM / 3RM / 5RM; list / tree). They are links, not ARIA tabs: choosing one loads a page.

- Current: inverted, underlined, `aria-current="page"`.
- Equal widths; an icon may precede the label.
- Not for more than three items and not for navigation between different things: that is the main navigation.

## Action bar

`.actionbar`: a bar stuck to the bottom of the screen, last child of the page content.

- On a **focused task** it holds the primary button alone, or "Annuler" and the confirm button on a confirmation (cancel first, confirm last).
- On a **browse page** that has a primary action it takes `.actionbar-above-tabs` and sits just above the tab bar.
- Buttons share the width equally on a phone. From 800 px the bar is bordered, and its buttons sit at the end, 18 rem wide at most.
- At most two buttons. A third action belongs in the content.

## Confirmation dialog

`dialog.dialog`. **An enhancement, never the only way**: every confirmation exists as a page (architecture rule 9). The first-party script may show the same question in a native modal dialog instead of navigating.

- Content, in order: an `h2` with the question, one paragraph with the consequence, a `.btn-row` with "Annuler" then the confirm button. The same words as the confirmation page.
- The dialog names itself with `aria-labelledby` on its `h2`. "Annuler" is first in the focus order. Escape closes it.
- At most 28 rem wide, 16 px from the screen edges on a phone, over a darkened backdrop.
- No other use: a dialog is never used for a form, a message or a choice of options.
