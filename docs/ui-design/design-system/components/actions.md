# Actions

Specimen: [`../specimens/actions.html`](../specimens/actions.html). Styles: section 3 of [`../css/chalker.css`](../css/chalker.css). Where actions go on a phone: [layout, touch and mobile](../foundations/layout.md#touch-and-mobile).

## Button

`.btn`, on a `<button>` or on an `<a>` that leads to another page. Body face, sentence case, 16 px semibold, 1 px outline, at least 48 by 48 px. A long label wraps inside the button; it is never cut.

### Four levels

From loudest to quietest. A screen uses as few levels as it needs.

| Class | Look | Height | Use | How many |
| --- | --- | --- | --- | --- |
| `.btn .btn-primary` | Accent fill, dark-gold 1 px edge, 18 px bold | 56 px | The one action the page exists for: "Nouvelle séance", "Enregistrer la séance", "Marquer comme acquis" | **One per page**, at most |
| `.btn` | Surface fill, 1 px grey outline | 48 px | Any secondary action: "Modifier", "Changer", "Ajouter une série", "Afficher les 20 suivantes" | As needed |
| `.btn .btn-ghost` | No fill, no outline, underlined label | 48 px | The way out of a task, next to its confirm button: "Annuler" | One, in an action bar or a dialog |
| `.btn .btn-danger` | Danger text and outline | 48 px | The entry to a destructive action: "Supprimer", remove a part | As needed |
| `.btn .btn-danger-solid` | Danger fill, bold | 48 px | The final "yes" of a destructive confirmation, and only there | One, on a confirmation |

Modifiers:

- `.btn-block`: full width. Every button that ends a block on a phone is full width: the submit of a small form in a card, pagination, the button of an empty state, sign-out on the profile.
- `.btn-sm`: 15 px text and tighter padding, for the sign-out button in the wide top bar. **Its target stays 48 px tall**: small changes the text, never the target.
- `.btn-icon`: 48 px square, icon only. Allowed for the tools listed in [iconography](../foundations/iconography.md); everywhere else a button has a visible word.

An icon may precede the label. The same action always has the same icon (plus for create, tick for save, bin for delete).

### Placement on a phone

The rules, in order of precedence:

1. **The primary action is at the bottom of the screen, full width, in an [action bar](#action-bar).** On a focused task it is the bar at the bottom of the screen; on a browse page it is the bar just above the tab bar. It is never at the top of a page, where one thumb does not reach. The one exception is the empty state on first use, whose button stands in the middle of the screen, still within reach, and replaces the action bar.
2. **The action the page exists for is the one nearest the thumb.** When two buttons are stacked, it is the lower one.
3. **The way out is quieter than the way forward.** "Annuler" is a ghost button, never a second outlined or filled button of the same weight as the confirm.
4. **A destructive entry is never next to the primary.** "Supprimer" lives in the content, at the end of the detail it deletes, after "Modifier", or last in the "⋯" menu of a card; it leads to a confirmation page. It is never in an action bar with a primary button.
5. **Buttons in content stack, they do not pair.** On a phone two buttons are never side by side at equal width (a wrong tap is too easy and neither stands out). They stack at full width, 12 px apart, in a [button row](#button-row). The exceptions are buttons attached to a field ("Changer" after the type select, "Filtrer" after the search field) and the grid of "add a part" buttons, which are choices of equal weight. In the run of a Renfo, « Plus facile » and « Plus dur » pair too (#305): like − and +, they go two opposite ways along one scale, each keeps its side when the other is absent, and an arrow and a word of their own tell them apart without colour.
6. **8 px at least between two targets** (`--tap-gap`), in every direction. Rows of a list and items of the tab bar touch, by design: each is a full-width or full-height target, separated by a hairline, and no two overlap.

### States

| State | Look | How it is set |
| --- | --- | --- |
| Default | As above | |
| Pressed | A darker fill while the finger or the mouse button is down: `--pressed` on neutral buttons, `--accent-pressed` on the primary, `--danger-bg` on the danger outline, a darker red on the solid danger | `:active` |
| Hover (mouse only) | The outline thickens by 1 px, inwards; on a ghost button the underline thickens | `@media (hover: hover)`, so a touch screen never keeps a stuck hover |
| Focus | 3 px focus ring, 2 px away | `:focus-visible`: keyboard and switch access; a tap on a button does not show it |
| Unavailable | Dashed outline in secondary ink, no fill, no underline | `disabled` on a button; `aria-disabled="true"` on a link rendered without `href` |
| Busy | Label kept, a half ring turns after it, progress cursor | `.htmx-request` (set by htmx) or `.is-busy` |

**Pressed is the touch feedback.** The browser's own tap flash is turned off (`-webkit-tap-highlight-color`) so that the feedback follows the shape and colours of what was tapped; every tappable component in the system has a pressed state. Nothing moves: a pressed button changes fill, it does not shift.

**Unavailable is not hidden.** A control that cannot be used now but could in another state stays in place, dashed: move up on the first part, remove on the only part, "add a part" at ten parts. That keeps the layout still and shows that the action exists. An unavailable control must have its reason nearby when the reason is not obvious (a hint under the group).

**Busy** exists only where htmx sends a request without a page load. The button that was pressed shows it, and is disabled until the response replaces the region (`hx-disabled-elt="this"`), so a second tap cannot send the form twice. With a plain form post there is no busy state: the browser's own loading indication applies, except for a photo read (#491), which takes seconds: the first-party script marks the row of the sheet that sent it `.row.is-busy` (the same ring after the row, its hint replaced by "Lecture du tableau…") and the other rows are disabled. Under reduced motion the ring is still.

### Wording

A verb in the infinitive, saying what will happen to what: "Enregistrer la séance", not "OK" or "Valider". The confirm button of a destructive action repeats the verb ("Supprimer"), never "Oui". Sentence case, as written in the resource file: the stylesheet changes no letter. See [voice and copy](../content/voice-and-copy.md).

## Buttons of a run

The run of a session (#298) colours its buttons by what they do, in addition to the four levels: yellow (`.btn-primary`) moves forward, blue acts on the timer (`.btn-timer`, and `.btn-timer-solid` when the main button starts one), orange skips a set (`.btn-skip`), neutral goes back. Its bar holds the main button and one row of four, which keep their places: a button that does not apply is unavailable, not hidden. On a phone the bar stays at the bottom edge (`.actionbar-run`), an exception to the two buttons at most.

## Button row

`.btn-row`: secondary actions at the end of a block ("Modifier", then "Supprimer" at the end of a detail page; "Annuler", then the confirm button in a dialog).

- On a phone the buttons are stacked at full width, 12 px apart, in markup order.
- From 800 px they sit side by side at their own width.
- Order: the safe action first, the destructive entry or the confirm last.

## Text link

`.text-link`: a link with an 18 px icon, weight 600, 48 px tall; its target reaches 4 px past the text on each side. Three uses:

- **Back to the parent list**, first element of a detail page: chevron-left icon, then the name of the list ("Séances", "PRs", "Skills"), not the word "Retour".
- **Forward to a related page**, in the page head: the label, then a chevron-right icon ("Tous les lifts").
- **A quiet action on a row**: "Modifier" on each record. Its accessible name says which row ("Modifier le record du 14 nov. 2026, 105 kg").


Pressed: the pressed fill behind the text. A link inside a sentence needs no class: it is underlined, in the colour of the text, and the underline thickens on hover.

## Link tabs

`ul.tabs` inside a labelled `nav`: two or three views of the same thing, each with its own URL (1RM / 3RM / 5RM). They are links, not ARIA tabs: choosing one loads a page.

- Current: inverted, bold, underlined, `aria-current="page"`.
- Equal widths, 8 px apart; an icon may precede the label.
- Not for more than three items and not for navigation between different things: that is the main navigation.

## Action bar

`.actionbar`: a bar stuck to the bottom of the screen, last child of the page content. It is the thumb zone of the page.

- On a **focused task** it holds the primary button alone. On a **confirmation** it holds "Annuler" (`.btn-ghost`) then the confirm button (`.btn-danger-solid`, or `.btn-primary` for a non-destructive confirmation), in that order in the markup.
- On a **browse page** that has a primary action the bar takes `.actionbar-above-tabs`, a name only: it is the same bar, above the tab bar like any other.
- **On a phone every bar is against the tab bar** (or the bottom edge, where there is none), at the top, in the middle and at the end of the page, on a short page as on a long one (#154, #678). The bar stays in the flow, so the page keeps room for its real height: one, two or three buttons, a button whose text takes two lines, an error message above it. It is stuck to the bottom of the screen while the page is longer than the screen, and a short page fills the screen, so that its bar is at the bottom and not right after the content. Nothing needs script. A bar is never `position: fixed`, which reserves no height of its own, except the bar of the run.
- From 800 px there is no tab bar to stop above: the bar is sticky at the bottom of the screen, as before.
- On a phone the buttons are **stacked, full width, 8 px apart**: the confirm is at the bottom, nearest the thumb; "Annuler" is above it, quieter. From 800 px the bar is bordered and its buttons sit on one line at the end, confirm last, 18 rem wide at most.
- At most two buttons. A third action belongs in the content.
- The bar clears the home indicator of the phone (`safe-area-inset-bottom`); above the tab bar it does not need to, since the tab bar does.

## Confirmation dialog

`dialog.dialog`. **An enhancement, never the only way**: every confirmation exists as a page (architecture rule 9). The first-party script may show the same question in a native modal dialog instead of navigating.

- Content, in order: an `h2` with the question, one paragraph with the consequence, a `.btn-row` with "Annuler" (`.btn-ghost`) then the confirm button. The same words as the confirmation page.
- The dialog names itself with `aria-labelledby` on its `h2`. "Annuler" is first in the focus order. Escape closes it.
- At most 28 rem wide, 16 px from the screen edges on a phone, over a darkened backdrop.
- No other use: a dialog is never used for a form or a message. A choice of options has one home, the [action sheet](#action-sheet) below, and no other dialog offers one.

## Action sheet

**No longer used** (ADR 0052): « Nouvelle séance », its only use, now links to a page of choices. Kept here until #704 removes it from the product.

`dialog.dialog.dialog-sheet` (D53). **An enhancement of a link** (architecture rules 3 and 9): the primary action is a link to the page of the usual choice (for "Nouvelle séance", the form to fill by hand), which is what a click does when the script has not run. The first-party script opens the sheet in a native modal dialog instead of following the link. A row that cannot work without script (a file chooser that sends on choice) exists only in the sheet, so the feature behind it must be one of the exceptions listed in architecture rule 3.

Use it when **one primary action leads to several ways of doing the same thing**: today, "Nouvelle séance" on the list of sessions (a photo of the whiteboard, a photo from the gallery, by hand). Not for a list of unrelated actions, not for a destructive choice (that is a confirmation) and not for a form.

- **Trigger**: the primary button of the action bar, unchanged: same label, same place. The sheet does not replace it with several buttons: the page keeps one primary action ([placement on a phone](#placement-on-a-phone)).
- **Content, in order**: an `h2` with the name of the task, a `ul.list` of two to four rows, then a `.btn-row` with "Annuler" (`.btn.btn-ghost`). The dialog names itself with `aria-labelledby` on the `h2`.
- **A row** is 56 px tall at least and takes the whole width: an icon, then a title and, under it, one line in secondary ink saying what happens. The icon (`.icon`, first child of the row) says the kind of choice at a glance: `i-camera`, `i-image`, `i-notepad`; it is decoration (`aria-hidden`), the title is the name. A row that goes to a page is an `a.row`. A row that opens a file chooser is a `label.row` around an `input type="file"` that is visually hidden but not removed, so it keeps its focus and its keyboard. Choosing a file sends its form.
- **Order**: the most likely choice lowest, nearest the thumb. For "Nouvelle séance": photo first, gallery second, "Saisir à la main" last.
- **Unavailable** rows (the network is needed and the phone is offline) stay in place with `aria-disabled="true"`, no target, and the reason as their second line: "Indisponible hors connexion". The sheet never opens with every row unavailable: the way that needs no network is always there.
- **Placement on a phone**: stuck to the bottom of the screen, full width, rounded at the top, over a darkened backdrop. It clears the home indicator (`safe-area-inset-bottom`).
- **From 800 px (tablet, computer)**: the same dialog becomes a window centred on the screen, 28 rem wide and rounded on all sides, over the same backdrop, like the confirmation dialog. The rows, their words and their order do not change. A sheet stuck to the bottom of a wide screen would be far from the button and from the pointer. It appears at once: no slide, so there is nothing to switch off for those who ask for less motion.
- **Closing**: "Annuler", a tap on the backdrop, or Escape; the focus goes back to the trigger. The first row has the focus when it opens.
