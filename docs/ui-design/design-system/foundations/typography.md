# Typography

Source of truth: [`../css/tokens.css`](../css/tokens.css) and section 1 of [`../css/chalker.css`](../css/chalker.css). Specimens: [`foundations.html`](../specimens/foundations.html), [`text-and-numbers.html`](../specimens/text-and-numbers.html).

## Families

| Token | Face | Used for |
| --- | --- | --- |
| `--font-display` | Barlow Condensed Bold, self-hosted, then condensed system faces | Headings, buttons, tags, tab labels, eyebrows, scores, loads, counts, the wordmark |
| `--font-body` | The system font (`system-ui` stack) | Paragraphs, hints, field labels, item titles, everything typed into a field |
| `--font-mono` | The system monospace | Not used by any product component. Reserved for text shown exactly as typed if a later story needs it. |

**Display: one file, one weight.** Barlow Condensed Bold, Latin subset, 22 KB, SIL Open Font License 1.1. The file, its licence, its source and its checksum are in [`../assets/fonts/`](../assets/fonts/README.md). Every display use is weight 700; the stylesheet never asks this family for another weight, so the browser never fakes one.

**Why ship a display font.** The identity rests on condensed capitals and large condensed numbers, and no condensed face exists on both iOS and Android. Width matters for layout too: three loads such as "102,5 kg" fit across a narrow phone screen because the digits are narrow. Barlow Condensed is drawn from road signs and number plates, lettering made to be read at a glance, which is the situation of a phone held at arm's length between two sets.

**Body text is never a web font**, so reading and typing never wait for a download.

**Loading.** `font-display: swap`: text is never invisible; the condensed system fallback shows until the file arrives. The application preloads the file (see the README, "Copying into the application").

## Sizes

Two scales. Text sizes are for reading; display sizes are for condensed numbers and the wordmark. Nothing in the stylesheet uses a size outside these tokens, except two ratios (`0.55em`, `0.6em`) that shrink a unit next to its number and the SVG user units inside the skill tree.

| Token | Size | Use |
| --- | --- | --- |
| `--text-xs` | 13 px | Tags, captions, tab-bar labels, dates in PR cells |
| `--text-sm` | 15 px | Hints, error messages, secondary lines, eyebrows |
| `--text-md` | 16 px | Body |
| `--text-lg` | 18 px | Inputs, buttons, item titles, h3 |
| `--text-xl` | 22 px | Section headings (h2), counts |
| `--text-2xl` | 28 px | Page title (h1) on a phone |
| `--display-sm` | 20 px | Loads on the PR board |
| `--display-md` | 24 px | Loads in a history, computed values, the wordmark |
| `--display-lg` | 30 px | The current PR in a history |
| `--display-xl` | 36 px | Scores; the page title from 800 px wide |
| `--display-2xl` | 72 px | The status code of an error page |

Sizes are in `rem`, so the athlete's text-size setting applies. Inputs are 18 px, above the 16 px under which iOS zooms on focus.

## Weight, line height, tracking

- **Weights.** Body face: 400 (text), 600 (row titles, links that act, definition values), 700 (labels, item titles, alert titles, error messages). Display face: 700 only.
- **Line height.** `--lh-num` 1 for big numbers on one line; `--lh-tight` 1.15 for headings, buttons and display text; `--lh-snug` 1.25 for item titles; `--lh-body` 1.45 for running text.
- **Tracking**, display face only: `--track-sm` 0.02em (headings, scores), `--track-md` 0.04em (buttons, segments, tabs), `--track-lg` 0.06em (tags, eyebrows, tab-bar labels), `--track-xl` 0.08em (wordmark, family labels). The smaller the capitals, the wider the tracking.

## Headings

The element is chosen for the document outline, the class for the look.

| What it is | Element | Look |
| --- | --- | --- |
| The page | one `h1` | Stencil: display face, capitals, 28 px (36 px from 800 px wide) |
| A section of the page | `h2` | Stencil, 22 px |
| A sub-section | `h3` | Stencil, 18 px |
| The name of one item in a list (a session, a lift) | `h2` or `h3` by depth, with `.item-title` | Body face, 18 px bold, no capitals: names are content and may be long |
| The label of a block ("Notes", "Progression", "Partie 2") | `h2` or `p` with `.eyebrow` | Small stencil, 15 px, secondary ink |

Rules:

- One `h1` per page. Do not skip a level.
- Capitals are applied by CSS (`text-transform`), never typed. The text in the resource file is in sentence case.
- Names typed by an athlete or taken from a catalogue (session titles, lift and skill names) are never forced to capitals, except as a page `h1`.
- `.eyebrow` goes above a title (the date of a session, the family of a skill) or stands as the label of a small card.
- A heading that only assistive technology needs takes `.visually-hidden`.

## Numbers

- Numbers that are compared or stacked use tabular figures: `.num`, and every number component sets it. The display font's default digits are proportional.
- A unit is written smaller than its number (`.score-unit`, `small` in a PR cell) and is never left alone on the next line.
- Number formats are in [voice and copy](../content/voice-and-copy.md#numbers-and-units).

## Long text

`overflow-wrap: anywhere` is set on the body: a long lift name or a pasted word without spaces wraps and never widens the page. Text typed with line breaks (notes, workout text) is shown with them (`.prewrap`, `.wod-text`).
