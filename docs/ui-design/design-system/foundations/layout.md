# Spacing, shape and layout

Source of truth: [`../css/tokens.css`](../css/tokens.css) and sections 2 and 6 of [`../css/chalker.css`](../css/chalker.css). Specimens: [`foundations.html`](../specimens/foundations.html), [`navigation.html`](../specimens/navigation.html).

## Spacing

A 4 px base, seven steps. No other spacing value is used between or inside blocks.

| Token | Size | Typical use |
| --- | --- | --- |
| `--s1` | 4 px | Between an icon and its word in a tag; between a label and its field |
| `--s2` | 8 px | Between related items; `.stack-sm` |
| `--s3` | 12 px | Padding of rows and inputs; gap between buttons |
| `--s4` | 16 px | Padding of cards; page gutter on a phone; `.stack` |
| `--s5` | 24 px | Between sections of a form; `.stack-lg`; page gutter on wide screens |
| `--s6` | 32 px | Padding of an empty state; room under the content |
| `--s7` | 48 px | Bottom of a wide page |

**Vertical rhythm is set by the parent, not the child.** A block has no outer margin of its own. Its container takes `.stack-sm` (8 px), `.stack` (16 px) or `.stack-lg` (24 px), which put space between siblings and none before the first or after the last.

## Shape

| Token | Value | Use |
| --- | --- | --- |
| `--radius` | 10 px | Cards, lists, buttons, inputs, alerts |
| `--radius-sm` | 6 px | Tags, inset blocks, the focus ring |
| `--border` | 2 px | Every card and control |
| `--border-strong` | 3 px | An invalid field, a form part with a refused field |

Outlines carry meaning:

| Outline | Means |
| --- | --- |
| Solid, 2 px | Present and usable |
| Dashed | Not there, not yet, or unavailable: an unavailable button or field, a locked skill, the Scaled level, an empty state, a computed value that cannot be edited |
| Solid, 3 px, danger colour | Refused by the server |

## Elevation

There is one elevation, and it is not a blur: `--shadow-key`, a hard 3 px edge under the primary button and the "new PR" alert, like a key that can be pressed. Pressing the button removes it and moves the button down by 3 px. Nothing else has a shadow; layers are separated by borders.

Stacking order, lowest first: `--z-actionbar` (10), `--z-nav` (20), `--z-skip` (30). A confirmation dialog is in the browser's top layer and needs no z-index.

## Sizes

| Token | Value | Use |
| --- | --- | --- |
| `--tap` | 48 px | Minimum height and width of every control: buttons, inputs, segments, tabs, text links, the wordmark link, jump links, checkbox rows |
| `--tap-lg` | 56 px | The primary button; a list row |
| `--icon` / `--icon-sm` | 24 px / 18 px | Icons |
| `--tabbar-h` | 64 px | The bottom tab bar |
| `--page-max` | 704 px | The content column |

48 px is a binding house rule, stricter than the 24 px of WCAG 2.2 AA: the app is used with chalked hands between two sets. There is no exception.

## Screen widths

Designed for the smallest screen first.

| Width | What happens |
| --- | --- |
| 320 to 359 px | Narrow adjustments: the page gutter drops from 16 to 12 px, the padding of a form part from 12 to 8 px, the load field from 104 to 96 px, the padding of PR cells narrows, the label column of definition lists narrows. Nothing is hidden. |
| 360 to 799 px | The reference layout. One column, bottom tab bar, sticky action bar. |
| From 800 px | The tab bar moves into the top bar as a row of links; the athlete's name and the sign-out button appear in the top bar; the page gutter grows to 24 px; the action bar becomes a bordered bar with its buttons at the end; the page title grows to 36 px. The content stays one column, 704 px at most, centred. |

- **No horizontal scrolling from 320 px**, the skill tree's own scrolling container excepted. This is the width at which WCAG 2.2 AA measures reflow (1.4.10), and it is binding. The architecture document currently says 360 px: see the README, open items for the architect.
- The breakpoints are written as literals in the stylesheet (`22.4375rem`, `50rem`): a custom property cannot be used in a media query.
- There is no layout for landscape phones or tablets beyond these rules; the single column works on both.

## Page structure

Every page is, in this order:

1. The skip link (`.skip-link`), first in the focus order.
2. A bar: the top bar (`.topbar`) on browse and public pages, or the focus bar (`.focusbar`) on focused tasks.
3. The tape stripe (`.tape`).
4. `main`, with `.page`. Pages without the bottom tab bar add `.page-plain`.
5. Inside `main`, one `.stack` or `.stack-lg` that holds the `h1` and the content.
6. Where the page has a primary action, the action bar (`.actionbar`) as the last child of the content.

The two page types, and when to use each, are in [page types](../patterns/page-types.md).

## Safe areas and sticky bars

The tab bar and the action bar add `env(safe-area-inset-bottom)` to their padding so that they clear the home indicator of a phone. The page reserves room for the tab bar at its bottom, so the last content is never hidden behind it.

## Print

Printing a page gives its content without the navigation, the tape and the sticky bars. Nothing is designed for print beyond that.
