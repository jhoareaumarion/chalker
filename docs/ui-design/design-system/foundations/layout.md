# Spacing, shape and layout

Source of truth: [`../css/tokens.css`](../css/tokens.css) and sections 2 and 6 of [`../css/chalker.css`](../css/chalker.css). Specimens: [`foundations.html`](../specimens/foundations.html), [`navigation.html`](../specimens/navigation.html), [`actions.html`](../specimens/actions.html).

## Touch and mobile

Chalker is used on a phone, held in one hand, between two sets, with chalk or sweat on the fingers. Every layout decision starts from that, at 320 px wide; wider screens are an enhancement.

### The thumb zone

Holding a phone in one hand, the thumb reaches the bottom third of the screen easily, the middle with a stretch, and the top corners not at all.

| Zone | What goes there |
| --- | --- |
| **Bottom** (easy) | The tab bar; the action bar with the primary action; the confirm of a confirmation, lowest of all |
| **Middle** (reach) | The content: rows, cards, fields; the button of a first-use empty state |
| **Top** (stretch, or the other hand) | What is rarely needed or safe to miss: the back link or button, the wordmark, the page title |

Consequences:

- **The primary action of every page is at the bottom**, in an action bar: see [actions](../components/actions.md#placement-on-a-phone). No page puts its main action at the top.
- The way out of a task exists twice on a confirmation: the back button beside the title and, quieter, "Annuler" just above the confirm button at the bottom, so it can be reached with the same thumb.
- Nothing important is drawn behind or under a bar: the page reserves the height of the tab bar and of the safe area at its bottom.

### Target sizes

| Target | Size | Token |
| --- | --- | --- |
| Primary button, list row | 56 px tall, full width | `--tap-lg` |
| Every other control: button, icon button, input, select, segment, link tab, text link, jump link, checkbox row, wordmark | 48 by 48 px at least | `--tap` |
| Tab-bar item | 64 px tall, a fifth of the width | `--tabbar-h` |
| Space between two adjacent targets | 8 px at least, in every direction | `--tap-gap` |

- 48 px is a binding house rule, stricter than the 24 px of WCAG 2.2 AA. **There is no exception**, and no "small" variant goes below it: `.btn-sm` reduces the text, not the target.
- The target is the whole visible thing, never the word alone: a whole row, a whole card (`.card-link`), a whole segment (the radio covers it), a whole checkbox row, a text link with 4 px of reach on each side.
- Touching targets are allowed only where each is a full-width or full-height band separated by a hairline: the rows of a list, the items of the tab bar.

### Pressed state

Every tappable thing shows that it is pressed, for as long as the finger is down. The browser's own grey tap flash is turned off, so this is the only feedback a tap gets before the next page arrives.

| Component | Pressed |
| --- | --- |
| Secondary and ghost button, link tab, segment, text link, jump link, checkbox row, tab-bar item, list row, card link | `--pressed` fill |
| Primary button | `--accent-pressed` fill |
| Danger outline button | `--danger-bg` fill |
| Solid danger button | A darker red (`brightness(0.85)`) |
| Tree node | Thicker outline |

Nothing moves or scales when pressed. Pressed is not hover: hover exists only where a pointer can hover (`@media (hover: hover)`), so a phone never keeps a stuck hover after a tap. Focus is not pressed either: the focus ring is drawn for the keyboard and switch access (`:focus-visible`), not after a tap on a button or a link.

### Touch behaviour

- `touch-action: manipulation` on links, buttons, fields and labels: no delay waiting for a double-tap zoom. Pinch zoom is never disabled, and the layout never sets `user-scalable=no` or `maximum-scale`.
- Button, segment, tab and tab-bar labels cannot be selected by a long press (`user-select: none`), so a slow tap does not start a text selection.
- Text in every field is 18 px: under 16 px, iOS zooms the page when a field gets focus.
- The layout's viewport is `width=device-width, initial-scale=1, viewport-fit=cover`. The bars add the safe-area insets of the phone: the top bar at the top, the tab bar and the action bar at the bottom, the bars and the page gutters at the sides (landscape with a notch).
- Fields ask for the right keyboard: see [forms](../components/forms.md#keyboards-on-a-phone).

### Stacking at the bottom of a phone

From the bottom edge up, on a browse page with a primary action:

1. the safe area (home indicator), inside the tab bar;
2. the tab bar, 64 px;
3. the action bar, 12 + 56 + 12 = 80 px with one button, in the flow of the page and stuck just above the tab bar: at the end of the page it rests against the tab bar, with no gap, and the page keeps room for its real height whatever the number of buttons;
4. the content, which scrolls under both.

On a focused task there is no tab bar: the action bar sits at the bottom edge and adds the safe area itself. On a confirmation it holds two stacked buttons: 12 + 48 + 8 + 48 + 12 = 128 px, on a page that is short by nature.

## Spacing

A 4 px base, seven steps. No other spacing value is used between or inside blocks.

| Token | Size | Typical use |
| --- | --- | --- |
| `--s1` | 4 px | Between an icon and its word in a tag; between a label and its field |
| `--s2` | 8 px | Between related items; `.stack-sm`; `--tap-gap`, the least space between two targets |
| `--s3` | 12 px | Padding of rows and inputs; page gutter at 320 px; between stacked buttons in content |
| `--s4` | 16 px | Padding of cards; page gutter from 360 px; `.stack` |
| `--s5` | 24 px | Between sections of a form; `.stack-lg`; page gutter on wide screens |
| `--s6` | 32 px | Padding of an empty state; room under the content |
| `--s7` | 48 px | Bottom of a wide page |

**Vertical rhythm is set by the parent, not the child.** A block has no outer margin of its own. Its container takes `.stack-sm` (8 px), `.stack` (16 px) or `.stack-lg` (24 px), which put space between siblings and none before the first or after the last.

**Space before lines.** Blocks are told apart by space and by surface first; a hairline is added only where space alone would be ambiguous (between the rows of a list, at the edge of a bar or a card).

### Optical adjustments

The scale applies to the space between and inside blocks. Inside a small drawn element, a 1, 2 or 6 px nudge is allowed to centre an icon or a word: tags, the effort pill, the tab bar, the picker and the mini-tree node. No other block uses them.

### Full-width blocks

A block that runs to the edges of the screen (chip row, skillset picker, trees, mini-tree) cancels the page gutter with `margin-inline` only. A `margin` shorthand would also erase the space its parent puts above it.

## Shape

| Token | Value | Use |
| --- | --- | --- |
| `--radius` | 10 px | Cards, lists, buttons, inputs, alerts |
| `--radius-sm` | 6 px | Tags, inset blocks, the focus ring, text links |
| `--border` | 1 px | Every line: hairlines (`--line-soft`) and control outlines (`--line`) |
| `--border-strong` | 2 px | An invalid field, a form part with a refused field, the busy ring |
| `--edge` | 4 px | The bar of the current tab-bar item, the yellow edge of the current PR, the left edge of a part on the session detail |

Three shapes are not corners of a block and keep their own radius: the pill (999 px: chip, effort, switch track), the circle (50 %: dot, ring, badge) and the small swatches of the muscle map and progress bar.

Lines carry meaning:

| Line | Means |
| --- | --- |
| Hairline, `--line-soft` | The edge of a surface: a card, a list, a bar. Decorative; never the only boundary of a control |
| Solid, 1 px, `--line` | A control: something to type into or press |
| Dashed | Not there, not yet, or unavailable: an unavailable button or field, a locked skill, the "add a part" block, a computed value that cannot be edited, an intentional absence (`.card-flat`) |
| Solid, 2 px, danger colour | Refused by the server |

Drawings are not controls, and draw their own widths: 1.5 px for the links and marks of the trees, 2.5 px for an available node, 3 px for the skill of a mini-tree.

## Elevation

None. There are no shadows. The one exception is the 4 px halo that marks the skill of the page in its mini-tree. Layers are told apart by their surface (`--surface` on `--bg`) and a hairline; a sticky bar has a hairline on the side that meets the content.

Stacking order, lowest first: `--z-actionbar` (10), `--z-nav` (20), `--z-skip` (30). A confirmation dialog is in the browser's top layer and needs no z-index.

## Sizes

| Token | Value | Use |
| --- | --- | --- |
| `--tap` | 48 px | Minimum height and width of every target |
| `--tap-lg` | 56 px | The primary button; a list row |
| `--tap-gap` | 8 px | Minimum space between two adjacent targets |
| `--icon` / `--icon-sm` | 24 px / 18 px | Icons |
| `--tabbar-h` | 64 px | The bottom tab bar |
| `--page-max` | 704 px | The content column |

## Screen widths

**Mobile first.** The rules outside any media query are the phone at 320 px. Media queries only add, never take away.

| Width | What happens |
| --- | --- |
| 320 to 359 px | The base. Page gutter 12 px, form-part padding 8 px, load field 96 px, PR-cell padding 8 by 4 px, definition-list labels 7 rem. One column, bottom tab bar, action bar against the tab bar. |
| From 360 px | A little more room: gutter 16 px, form-part padding 12 px, load field 104 px, PR-cell padding 8 px, labels 9 rem. Nothing else changes. |
| From 560 px | The part types of the session form line up on one row. |
| From 800 px | The tab bar moves into the top bar as a row of links; the athlete's name and the sign-out button appear in the top bar; the page gutter grows to 24 px; the action bar becomes a bordered bar, 24 px below the content, with its buttons on one line at the end; button rows lay their buttons side by side. The content stays one column, 704 px at most, centred. |

- **No horizontal scrolling from 320 px**, the chip row and the scrolling container of the whole skill tree excepted (the one-family tree does not scroll sideways). This is the width at which WCAG 2.2 AA measures reflow (1.4.10), and it is binding. The architecture document currently says 360 px: see the README, open items for the architect.
- The breakpoints are written as literals in the stylesheet (`22.5rem`, `35rem`, `50rem`): a custom property cannot be used in a media query.
- There is no layout for landscape phones or tablets beyond these rules; the single column works on both, and the side safe areas are respected.

## Page structure

Every page is, in this order:

1. The skip link (`.skip-link`), first in the focus order.
2. A bar: the top bar (`.topbar`; on a phone, a browse page shows only its tab bar) on every page but a run.
3. `main`, with `.page`. Pages without the bottom tab bar add `.page-plain`.
4. Inside `main`, one `.stack` or `.stack-lg` that holds the `h1` and the content.
5. Where the page has a primary action, the action bar (`.actionbar`) as the last child of the content.

The two page types, and when to use each, are in [page types](../patterns/page-types.md).

## Print

Printing a page gives its content without the navigation and the sticky bars. Nothing is designed for print beyond that.
