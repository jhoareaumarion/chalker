# Typography

Source of truth: [`../css/tokens.css`](../css/tokens.css) and section 1 of [`../css/chalker.css`](../css/chalker.css). Specimens: [`foundations.html`](../specimens/foundations.html), [`text-and-numbers.html`](../specimens/text-and-numbers.html).

## Families

| Token | Face | Used for |
| --- | --- | --- |
| `--font-display` | Barlow Condensed Bold, self-hosted, then condensed system faces | Numbers only (scores, loads, counts, the set number, the error code, the family labels of the tree), and the wordmark |
| `--font-body` | The system font (`system-ui` stack) | Every word: headings, buttons, tabs, segments, tags, eyebrows, the tab bar, labels, paragraphs, everything typed into a field |
| `--font-mono` | The system monospace | Not used by any product component. Reserved for text shown exactly as typed if a later story needs it. |

**Display: one file, one weight.** Barlow Condensed Bold, Latin subset, 22 KB, SIL Open Font License 1.1. The file, its licence, its source and its checksum are in [`../assets/fonts/`](../assets/fonts/README.md). Every display use is weight 700; the stylesheet never asks this family for another weight, so the browser never fakes one.

**Why ship a display font.** Numbers are the content, and large condensed numbers are what the athlete reads at arm's length; no condensed face exists on both iOS and Android. Width matters for layout too: three loads such as "102,5 kg" fit across a narrow phone screen because the digits are narrow. Barlow Condensed is drawn from road signs and number plates, lettering made to be read at a glance, which is the situation of a phone held at arm's length between two sets.

**Words are never in the display face** (draft 0.2). Condensed capitals on every button and heading were the loudest part of the first look; words now read as plain sentence-case text in the system font, and the condensed face is kept for what it does best, numbers.

**Body text is never a web font**, so reading and typing never wait for a download.

**Loading.** `font-display: swap`: text is never invisible; the condensed system fallback shows until the file arrives. The application preloads the file (see the README, "Copying into the application").

## Sizes

Two scales. Text sizes are for reading; display sizes are for condensed numbers and the wordmark. Nothing in the stylesheet uses a size outside these tokens, except two ratios (`0.55em`, `0.6em`) that shrink a unit next to its number and the SVG user units inside the skill tree.

| Token | Size | Use |
| --- | --- | --- |
| `--text-xs` | 13 px | Tags, tab-bar labels, rep-max labels and dates in PR cells |
| `--text-sm` | 15 px | Hints, error messages, secondary lines, eyebrows, `.btn-sm` |
| `--text-md` | 16 px | Body, buttons, segments, link tabs |
| `--text-lg` | 18 px | Inputs, the primary button, item titles, h3 |
| `--text-xl` | 22 px | Section headings (h2), counts |
| `--text-2xl` | 28 px | Page title (h1) on a phone |
| `--display-sm` | 20 px | Loads on the PR board |
| `--display-md` | 24 px | Loads in a history, computed values, the wordmark |
| `--display-lg` | 30 px | The current PR in a history |
| `--display-xl` | 36 px | Scores, the total progress of skills |
| `--display-2xl` | 72 px | The status code of an error page |

Sizes are in `rem`, so the athlete's text-size setting applies. Inputs are 18 px, above the 16 px under which iOS zooms the page on focus; no field may be smaller.

## Weight, line height, tracking

- **Weights.** Body face: 400 (text), 600 (buttons, segments, tabs, tags, eyebrows, row titles, links that act, definition values), 700 (headings, labels, item titles, the primary button, the selected segment or tab, the current tab-bar item, alert titles, error messages). Display face: 700 only.
- **Line height.** `--lh-num` 1 for big numbers on one line; `--lh-tight` 1.15 for headings, controls and display text; `--lh-snug` 1.25 for item titles; `--lh-body` 1.45 for running text.
- **Tracking**, display face only: `--track-sm` 0.02em (scores, family labels of the tree), `--track-md` 0.04em (units after a score, the error code), `--track-xl` 0.08em (the wordmark). The body face is never tracked.

## Headings

The element is chosen for the document outline, the class for the look.

| What it is | Element | Look |
| --- | --- | --- |
| The page | one `h1` | Bold, 28 px, at every width |
| A section of the page | `h2` | Bold, 22 px |
| A sub-section | `h3` | Bold, 18 px |
| The name of one item in a list (a session, a lift) | `h2` or `h3` by depth, with `.item-title` | Bold, 18 px, a little more line height: names are content and may be long |
| The label of a block ("Notes", "Progression", "Partie 2") | `h2` or `p` with `.eyebrow` | Semibold, 15 px, secondary ink |

Rules:

- One `h1` per page. Do not skip a level.
- **Sentence case everywhere, as written.** The stylesheet changes no letter, with one exception: the wordmark "Chalker" in the top bar and the focus bar. Text in the resource file is in sentence case and is shown as it is.
- Names typed by an athlete or taken from a catalogue (session titles, lift and skill names) are shown exactly as stored, in the `h1` too.
- `.eyebrow` goes above a title (the date of a session, the family of a skill) or stands as the label of a small card.
- A heading that only assistive technology needs takes `.visually-hidden`.

## Numbers

- Numbers that are compared or stacked use tabular figures: `.num`, and every number component sets it. The display font's default digits are proportional.
- A unit is written smaller than its number (`.score-unit`, `small` in a PR cell) and is never left alone on the next line.
- Number formats are in [voice and copy](../content/voice-and-copy.md#numbers-and-units).

## Long text

`overflow-wrap: anywhere` is set on the body: a long lift name or a pasted word without spaces wraps and never widens the page. Text typed with line breaks (notes, workout text) is shown with them (`.prewrap`, `.wod-text`).

## Sizes outside the scale

Three sizes are set in relation to their neighbour or their drawing rather than by a token: the unit after a score (`0.55em`) and after a PR load (`0.6em`), the family name in a mini-tree node (`0.75rem`), and the text of the tree drawings, in SVG units (16 family, 14 count, 13 name, 12 goal).
