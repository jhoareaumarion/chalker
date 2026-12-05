# Accessibility

The bar is **WCAG 2.2 level AA, plus four house rules that are binding** (owner's decision, 2026-12-04). A component or a screen that misses one of them is not done.

## The house rules

| Rule | WCAG 2.2 AA asks | Chalker asks | Why |
| --- | --- | --- | --- |
| Target size | 24 by 24 px (2.5.8) | **48 by 48 px for every target**, 56 px for the primary button and list rows, **8 px between adjacent targets** | Used with chalked or sweaty hands, between two sets, one thumb |
| Secondary text | 4.5:1 (1.4.3) | **7:1 for all body and secondary text** | Read at arm's length, in a bright gym or outdoors |
| Forced colours | Not required | **Every state stays distinguishable in a forced-colours mode** | States lean on fills, which that mode removes |
| Reflow | No horizontal scroll at 320 px (1.4.10) | **The same, stated outright: 320 px**, the skill tree's own scrolling container excepted | The architecture document says 360 px today; 320 is what AA measures |

The rules for placing targets on a phone (thumb zone, spacing, pressed state) are in [layout, touch and mobile](layout.md#touch-and-mobile).

Error text and the solid danger button keep the AA minimum of 4.5:1 (they reach 5.4:1 or more). Borders, icons and the focus ring keep 3:1 (1.4.11). All ratios are in [colour](colour.md#pairings-and-contrast) and are recomputed by [`../review/check.pl`](../review/check.pl).

## Never colour alone

Every state has a word and an icon or a shape as well as a colour.

| State | Colour | And also |
| --- | --- | --- |
| Skill achieved / available / locked | Filled / outlined / dimmed | Tick in a filled disc / target in an outlined disc / padlock in a dashed disc; the words "Acquis", "Disponible", "Verrouillé" |
| Rx / Scaled | Same | Solid outline / dashed outline; the words |
| Current PR / past PR | Yellow / plain | Star, "PR actuel", larger load, a 4 px edge / outlined tag "Ancien PR" |
| Selected segment or tab | Inverted | A tick (segment) or an underline (tab), bold; `:checked` or `aria-current` |
| Current destination in the navigation | Full ink instead of secondary | A 4 px bar above the item, bold label, `aria-current="page"` |
| Primary / secondary / ghost button | Yellow / surface / none | Size (56 / 48 px), weight, an outline or an underline, position (the primary is at the bottom) |
| Invalid field | Danger border and tint | Thicker border, icon, message tied to the field |
| Unavailable control | Dimmed | Dashed outline; a struck-through label on a segment; `disabled` |
| Alert kind | Tint and border colour | A different icon and a title that says what happened |
| Link from an achieved skill / not yet | Ink / dimmed | Solid line / dashed line |

## Keyboard and focus

- Everything works with a keyboard alone, because everything is a link, a button or a native form control. No component captures the keyboard.
- **Focus order is the document order**: skip link, bar, content, action bar; the bottom tab bar comes with the top bar in the markup, so it is reached before the content even though it is drawn at the bottom.
- **Focus is always visible**: a 3 px ring in `--focus`, 2 px away from the element (`:focus-visible`). Browsers draw it for the keyboard and switch access, and after a tap into a field, but not after a tap on a button or a link: touch gets the pressed state instead. Components that hide the native control move the ring to what is drawn: the label of a segment, the whole card of a `.card-link`, the rectangle of a tree node. Rings on rows and tab-bar items are drawn inside the element so that they are not clipped.
- **The skip link** "Aller au contenu" is the first focusable element of every page and targets `main`.
- A refused form comes back with focus on its error summary (`tabindex="-1"`, focused by the first-party script; without script the summary is still first in the content and has `role="alert"`).
- A confirmation dialog, where the script uses one, is a native modal `<dialog>`: the browser traps focus, closes on Escape and returns focus to the button that opened it. Its first focusable element is "Annuler".
- The skill tree's scrolling container is focusable and labelled so that it can be panned with the arrow keys.

## Names, roles and structure

- `lang="fr"` on every page. The English terms inside French text are not marked up individually.
- One `h1` per page; headings in order; lists are lists; the PR cells and part details are definition lists; the sets are a table with column and row headers and a hidden caption.
- Every input has a visible `<label>`. An `aria-label` replaces it only where a visible label would repeat its neighbours: the minutes and seconds of a duration, the reps and load of set n. Groups are a `<fieldset>` with a `<legend class="label">`.
- Hints and error messages are tied to their field with `aria-describedby`; an invalid field carries `aria-invalid="true"`.
- Icons next to text are `aria-hidden`. Icon-only buttons have a name that includes what they act on.
- When a control's visible text is shortened, its accessible name contains the visible text (2.5.3): the button "AMRAP" is named "Ajouter une partie AMRAP".
- `aria-current="page"` marks the current destination and the current tab.
- Messages: `role="status"` for feedback after a save and for result counts; `role="alert"` for the error summary of a refused form. Nothing else is a live region.
- Tree nodes are links named "skill : state". The lines between nodes are hidden from assistive technology; the same information is on each skill page ("Prérequis", "Mène à").
- A decorative number (the status code of an error page) is `aria-hidden`; a dash that stands for "no record" is doubled by a hidden "aucun record".

## Motion

The only movement in the system is the ring of a busy button. It stops under `prefers-reduced-motion: reduce` (the ring stays, still). There are no transitions, no animated page changes and no parallax. A pressed control changes fill while it is held; nothing moves.

## Forced colours

Under `forced-colors: active` the stylesheet:

- shows the current tab-bar item with a system-highlight bar and hides the reserved bar of the others;
- thickens the border of the selected segment, the current tab, the type and PR tags, the achieved badge, and the primary and solid danger buttons, since their fill is gone;
- keeps the ghost button without an outline: its underline carries it;
- outlines the progress track and paints its value with the system highlight;
- keeps the dashed outlines (unavailable, locked, Scaled), which survive as they are;
- leaves the skill tree in its own colours (`forced-color-adjust: none`), because its three states are fills inside one drawing and both themes already meet the contrast rules.

The tick of a selected segment and the busy ring are drawn with borders, so they remain visible.

## Text size and zoom

Sizes are in `rem`. The layout must hold with the browser's text size at 200 % (1.4.4) and with text spacing overridden (1.4.12): nothing has a fixed height except icons, badges and the progress bar; buttons and tags grow with their label; long labels wrap inside buttons rather than being cut.

## Timing and sessions

Nothing in the interface is timed. A sign-in session that expires while a form is open loses what was typed (accepted in ADR 0002); the design does not try to hide it.

## What each change must check

1. Contrast of any new pairing, in both themes, added to the check script.
2. 48 px targets, 8 px apart; a pressed state on everything tappable; the primary action in the thumb zone.
3. The state is clear without colour, and in forced colours.
4. Keyboard: reachable, visible focus, sensible order.
5. Name, role and value of every control; error and hint tied to their field.
6. 320 px wide without horizontal scrolling; 200 % text.
7. Reduced motion, if anything moves.

Items 1 and part of 5 are covered by the check script. The others need a browser and, for 5, a screen reader; none of that has been done yet for this draft (see the README).
