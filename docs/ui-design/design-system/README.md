# Chalker design system

How Chalker looks, behaves and speaks: the tokens, the components, the patterns and the words, with a reference stylesheet and a specimen of every component.

**Status: draft 0.1, 2026-12-04. Provisional.** The visual direction is not final, and nothing here has been seen in a browser yet: no browser was available where it was written. Everything that could be checked by script was; the rest is listed under [To confirm in a browser](#to-confirm-in-a-browser). The version becomes 1.0 when that list has been gone through and the owner accepts the look.

Chalker is a French-only, phone-first, server-rendered training log for one athlete per account. The design system serves that and nothing more general.

## Who reads what

| You are | Start with |
| --- | --- |
| The owner or a reviewer | [`specimens/index.html`](specimens/index.html) in a browser, then [To confirm in a browser](#to-confirm-in-a-browser) and the [decision log](#decision-log) |
| A designer drawing a screen | [Page types](patterns/page-types.md), then the component pages; [voice and copy](content/voice-and-copy.md) for every word |
| The developer | [Copying into the application](#copying-into-the-application), then the component pages for markup and states |

## Principles

1. **Chalk and floor tape.** The look comes from the box, not from an admin template: a chalk-dusted page or a slate board, ink-thick outlines, stencilled condensed capitals, and one accent, floor-tape yellow, kept for the primary action and the current PR.
2. **Thumbs first.** Every control is at least 48 px. The primary action sits at the bottom of the screen, within reach of one thumb.
3. **Focused tasks.** A form or a confirmation shows one way forward and one way out, and nothing else.
4. **Numbers are the content.** Scores and loads are the largest text of their block, in tabular figures, readable at arm's length.
5. **Never colour alone.** Every state has a word and a shape as well as a colour, and survives a forced-colours mode.
6. **The server is the source.** Every screen is a page; every interaction is a link or a form; nothing in the design needs a script to work.
7. **Plain words.** "Tu", short sentences, the facts with their values, the gym's own English terms left alone.

## What is here

```
README.md                 this page: status, principles, how to use, decisions, migration, checks
foundations/
  colour.md               the 21 colour tokens in both themes, pairings, contrast, theming
  typography.md           families, sizes, weights, headings, numbers
  layout.md               spacing, shape, elevation, sizes, screen widths, page structure
  iconography.md          the 21 icons and how to use them
  accessibility.md        WCAG 2.2 AA plus the binding house rules
components/
  actions.md              button, button row, text link, link tabs, action bar, dialog
  forms.md                field, controls, units, duration, segments, conditional fields, checkbox, filter
  navigation.md           skip link, top bar, tape, main navigation, focus bar, heads, jump links
  containers.md           card, list and rows, definition list, tiles, empty state
  status.md               tags, alerts, error summary, skill states, progress
  numbers.md              scores, loads, counts
  domain.md               session card, part view, session-form part, PR board, records, skill tree
patterns/
  page-types.md           browse, focused task, public page
  forms-and-validation.md server validation, round trips, htmx
  confirmation-and-feedback.md  confirmations, feedback after a save, waiting, error pages
  lists-and-empty.md      lists, pagination, filtering, empty states, long content
content/
  voice-and-copy.md       voice, vocabulary, punctuation, dates, numbers, how to write each text
css/
  tokens.css              REFERENCE: the design tokens, light and dark
  chalker.css             REFERENCE: base, layout, components, skill tree
assets/
  fonts/                  Barlow Condensed Bold (WOFF2), its licence and provenance
  icons.svg               the canonical icon sprite
specimens/                every component in every state, as static HTML (open index.html);
                          frames/ holds the full pages shown inside inline frames
review/                   reviewing aids, never shipped: theme preview (CSS, JS) and check.pl
```

The mockups of the screens are next door, in [`../mockups/`](../mockups/README.md). They are built from this folder: they link `css/`, `review/` and, through the stylesheet, `assets/fonts/`. The two folders must stay side by side.

**Deferred, not specified:** the "paste a workout as text and review it" step (#45 to #48). Its mockups keep their own styles in `../mockups/assets/mockup.css`.

## Copying into the application

`css/` and `assets/` are the reference implementation (owner's decision): the application ships these files unchanged. They are written for production: plain CSS, no preprocessor, no `@import`, no external request, nothing that needs `unsafe-inline`.

1. Copy `css/tokens.css`, `css/chalker.css`, `assets/icons.svg` and `assets/fonts/` (the WOFF2 file and `OFL.txt`) into the static files of the web project, **keeping `css/` and `assets/` as sibling folders**: `chalker.css` loads the font from `../assets/fonts/`.
2. Do **not** copy `review/`, `specimens/` or anything from the mockups folder. `data-theme` must not appear in the application.
3. In the layout, link the two stylesheets in this order: `tokens.css`, then `chalker.css`.
4. Preload the font from the layout: `<link rel="preload" href="…/assets/fonts/barlow-condensed-700-latin.woff2" as="font" type="font/woff2" crossorigin>`.
5. Serve `assets/` with a long, immutable cache lifetime, and the stylesheets with whatever cache-busting the project uses for static files.
6. Reference icons from the one sprite file: `<svg class="icon" aria-hidden="true" focusable="false"><use href="…/assets/icons.svg#i-plus"/></svg>`.
7. The Content-Security-Policy of ADR 0002 needs no change: everything is same-origin, and no page needs a `style` attribute.

The copies in the application are never edited there. A change of look is made here first (stylesheet, documentation, specimen, check), reviewed, then copied again. If the application needs something the stylesheet cannot do, that is a gap to report to the designer, not a local override.

**Markup.** The component pages and the specimens show the markup each class expects. The mockups illustrate screens and are not templates to copy verbatim.

## Conventions

**Tokens** are CSS custom properties on `:root`, with short names: a role (`--bg`, `--ink`, `--accent`), or a scale and a step (`--s4`, `--text-lg`, `--display-xl`). A value that appears in more than one rule is a token. Components never use a raw colour.

**Classes** are flat, lower case, hyphenated:

| Form | Meaning | Examples |
| --- | --- | --- |
| `.component` | a block | `.btn`, `.card`, `.pr-cell` |
| `.component-part` | a piece of that block | `.row-title`, `.alert-body`, `.pr-cell-load` |
| `.component-variant` | a lasting look, added to the component | `.btn-primary`, `.tag-rx`, `.card-flat` |
| `.is-state` | a condition, always together with its component | `.state-badge.is-locked`, `.record.is-current`, `.part.is-invalid` |

States that HTML or ARIA already express are styled from the attribute, not from a class: `[aria-current]`, `[aria-invalid="true"]`, `[aria-disabled="true"]`, `:disabled`, `:checked`. A few utilities have one-word names (`.stack`, `.muted`, `.num`, `.eyebrow`). The classes inside the tree SVG (`.node`, `.edge`, `.glyph`) only exist under `.tree`.

## Changing the design system

1. Change the stylesheet, the documentation page and the specimen together.
2. Add any new colour pairing to `review/check.pl`.
3. Run `perl docs/ui-design/design-system/review/check.pl` (core Perl only). It must end with "all checks pass".
4. Look at the specimens and the affected mockups in a browser, at 320 px and 360 px, in both themes.
5. Record a decision in the log below when the change is a choice someone could contest.
6. Copy into the application again.

The specimen pages are plain files edited by hand; their shell (head, icon sprite, top strip) is repeated in each, as in the mockups.

## Decision log

### Decisions of the owner (2026-12-04)

| # | Decision |
| --- | --- |
| O1 | The design system is Markdown pages, the canonical CSS and static HTML specimens. |
| O2 | The CSS here is the reference implementation, copied unchanged into the application. |
| O3 | The mockups are refactored to use the design system's CSS, font and icons, and keep only their own chrome. |
| O4 | Light rationalisation: short token names kept, missing tokens added, one class convention, only the offenders renamed. |
| O5 | The visual direction is provisional: version 0.x, with a list of brand points to confirm in a browser. Known defects are fixed anyway. |
| O6 | The theme follows the device setting only. No theme choice in the product; theme forcing is reviewing chrome outside the product CSS. |
| O7 | WCAG 2.2 AA plus binding house rules: 48 px targets, 7:1 secondary text, forced-colours support, no horizontal scroll at 320 px. |
| O8 | Coverage: everything the non-deferred mockups draw, plus the htmx busy state, checkbox, native confirmation dialog, error and not-found pages, complete hover and unavailable states. Paste-and-review is listed as deferred. |

### Decisions of the designer

Taken while writing this draft. None was put to the owner; each can be contested.

| # | Decision | Why |
| --- | --- | --- |
| D1 | One `.text-link` replaces the two back-link implementations (`.focusbar .back`, `.back-link`). | They were the same control; the second name was also used for forward and edit links. |
| D2 | The stylesheet is reordered into sections; the "late additions" block is gone; the pressed look of the theme buttons moved to the reviewing aid. | It was mockup chrome living among product rules. |
| D3 | Dead rules removed: `.btn-quiet`, `.family-grid`, `.fam`, `.actionbar > .shrink`. | No page used them. |
| D4 | Headings: the element follows the outline, the look follows a class. `.eyebrow` and `.item-title` replace five one-off classes. | Five classes did two jobs. |
| D5 | Selected state has two languages on purpose: inverted fill with a mark for a choice among peers (segment, tab), the accent bar for the current destination in the navigation. | The accent stays rare; a choice and a location are different things. Documented, not changed. |
| D6 | Hover thickens the outline by 1 px, only where a pointer can hover. | Works on every background and in both themes without a new colour; no stuck hover on touch. |
| D7 | One look for "unavailable" on buttons, inputs, selects, textareas, segments and checkboxes: dashed, secondary ink, no fill. | Select and textarea had none. |
| D8 | Secondary grey is allowed on the page and card colours only; accent, inverse and alert surfaces remap it in CSS. | Grey on yellow would be 1.35:1 in dark; this makes the mistake impossible. |
| D9 | French spacing: narrow no-break space before `; ! ?`, no-break space before `:` and inside « ». Applied to the mockups (207 places). Text typed by the athlete is left as typed. | A mark could start a line. |
| D10 | Five date formats, chosen by context; the existing mockups already fit the rule, so none was changed. | Three formats were in use without a stated rule. |
| D11 | "×" replaces the letter x in set and interval notation (20 places in the mockups). | Typography; and "x" reads as a letter to a screen reader. |
| D12 | Counts: two texts per count, and 0 is singular in French. | The resource format has no plurals. |
| D13 | The tick of a selected segment is drawn as a CSS shape, not a "✓" character in `content`. | Architecture rule 14 keeps text out of CSS; the glyph was also outside the font subset. |
| D14 | `--accent-edge` (dark gold `#8f7600` in dark) is the border and key shadow of accent surfaces; the tape uses `--on-accent`. | The ink edge and shadow were invisible in dark (1.01:1). |
| D15 | The wordmark link, text links and jump links are 48 px tall (were 44 px). | House rule, no exception. |
| D16 | Warning and information alerts get a coloured border and icon (`--warn`, `--info`), like success and error. | The four kinds were asymmetric; two had only a tint. |
| D17 | Line height and tracking are snapped to four steps each; `--text-score` becomes `--display-xl` in a five-step display scale. | Seven line heights, six trackings and eight raw sizes were in use. |
| D18 | Narrow adjustments under 360 px (gutters, load field width) to hold at 320 px. | House rule O7. |
| D19 | Forced colours: borders and system colours stand in for fills; the tree keeps its own colours. | Its states are fills inside one drawing. |
| D20 | Busy state: the pressed button keeps its label and gets a turning half ring; it is also disabled. No page-level spinner. | The smallest signal that answers "did my tap register?". |
| D21 | Checkbox: the native control, enlarged, in a 48 px label row. | Native controls only (rule 7). |
| D22 | Confirmation dialog: the same title, text and buttons as the confirmation page. | It is an enhancement of that page. |
| D23 | Not-found and error pages follow the access-denied layout, with new copy. | They were not drawn. |
| D24 | A minimal print rule hides navigation and sticky bars. | Costs five lines; avoids a broken printout. |
| D25 | The styles and the icon of the deferred paste pages moved to the mockups' own stylesheet. | The product CSS must not carry an unspecified feature. |
| D26 | Icons stay inline in mockups and specimens, as exact copies of `assets/icons.svg`, checked by script. | An external `<use>` does not load from `file://` in Chromium. |
| D27 | `data-theme` may be put on any element, which lets the specimens show both themes side by side. | Reviewing aid only. |
| D28 | The top bar is 56 px tall (was 60 px), the same as the focus bar. | Both wrap a 48 px control with 4 px above and below. |
| D29 | Day numbers have no "er"; dates always show the year. | What the `fr-FR` formats produce; records span years. |
| D30 | `review/check.pl` is kept in the repository. | The first-pass check script was thrown away and could not be re-run. |

Fixed without being a choice: the 48 px icon rule of `.empty` no longer enlarges the icon inside the empty state's own button.

## Migration from the first pass

The first-pass stylesheet was `docs/mockups/assets/chalker.css`. All 46 mockup pages have been migrated; this table is for anyone holding older markup.

### Files

| Was | Is now |
| --- | --- |
| `mockups/assets/chalker.css` | `design-system/css/tokens.css` and `design-system/css/chalker.css`; mockup chrome in `mockups/assets/mockup.css` |
| `mockups/assets/fonts/` | `design-system/assets/fonts/` |
| `mockups/assets/mockup.js` | `design-system/review/theme-preview.js` |
| (inline sprite only) | `design-system/assets/icons.svg`, with inline copies |

### Tokens

| Was | Is now |
| --- | --- |
| `--text-score` | `--display-xl` |
| raw `1.25rem`, `1.5rem`, `1.875rem`, `4.5rem` | `--display-sm`, `--display-md`, `--display-lg`, `--display-2xl` |
| raw `2.25rem` for the wide `h1` | `--display-xl` |
| line heights 1, 1.1, 1.15, 1.25, 1.4, 1.45, 1.5 | `--lh-num` 1, `--lh-tight` 1.15, `--lh-snug` 1.25, `--lh-body` 1.45 |
| trackings 0.01, 0.02, 0.04, 0.06, 0.08em | `--track-sm` 0.02, `--track-md` 0.04, `--track-lg` 0.06, `--track-xl` 0.08em |
| `--on-accent` as border and shadow of accent surfaces | `--accent-edge`, `--shadow-key` |
| `--surface` as text on the solid danger button | `--on-danger` |
| raw `3px` invalid border; raw focus ring | `--border-strong`; `--focus-width`, `--focus-offset` |
| raw `3.5rem`; raw icon sizes | `--tap-lg`; `--icon`, `--icon-sm` |
| raw z-index 10, 20, 30 | `--z-actionbar`, `--z-nav`, `--z-skip` |
| (none) | `--warn`, `--info` |
| dark block written twice, with `data-theme` | one dark block; `data-theme` only in `review/theme-preview.css` |

All other tokens keep their name and value.

### Classes

| Was | Is now |
| --- | --- |
| `.focusbar .back`, `.back-link` | `.text-link` |
| `.focusbar .where` | `.focusbar-where` |
| `.who` | `.topbar-who` |
| `.brand-mark .chalk`, `.brand-mark .dust` | `.brand-chalk`, `.brand-dust` |
| `.session-title` | `.item-title` |
| `.lift-name` | `.item-title.item-title-split` |
| `.session-date`, `.part-no`, `.tile-label` | `.eyebrow` |
| `.parts-summary .what` | `.parts-summary-score` |
| `.pr-cell .load`, `.pr-cell .when` | `.pr-cell-load`, `.pr-cell-date` |
| `.pr-cell-none` | `.pr-cell.is-empty` |
| `.record .load`, `.record .note` | `.record-load`, `.record-note` |
| `.record-current` | `.record.is-current` |
| `.duration .sep` | `.duration-sep` |
| `.state-achieved`, `.state-available`, `.state-locked` | `.state.is-achieved`, `.state.is-available`, `.state.is-locked` |
| `.row-locked` | `.row.is-locked` |
| `.part-invalid` | `.part.is-invalid` |
| `.node-achieved`, `.node-available`, `.node-locked` | `.node.is-achieved`, `.node.is-available`, `.node.is-locked` |
| `.edge-pending`, `.arrow-pending` | `.edge.is-pending`, `.arrow.is-pending` |
| `progress.bar` | `progress.progress-bar` |
| `.btn[aria-pressed="true"]` | `.theme-switch .btn[aria-pressed="true"]`, in the reviewing aid |
| `.mock-bar .flag`, `.gallery-grid .file`, `.gallery-grid .issues` | `.mock-flag`, `.gallery-file`, `.gallery-issues`, in the mockups' stylesheet |
| `.review`, `.missing`, `.tag-todo`, `.tag-provisional`, `details.source` | unchanged, moved to the mockups' stylesheet (deferred feature) |
| `.btn-quiet`, `.family-grid`, `.fam`, `.actionbar > .shrink` | removed (unused) |
| (none) | `.check`, `.dialog`, `.btn.is-busy` |

### What looks different from the first pass

Small, intended differences that a side-by-side comparison would show:

- Dark theme: the primary button, the PR tag and the PR alert have a dark-gold edge and shadow instead of an invisible one.
- Warning and information alerts have a coloured border and icon; the plain alert's border is blue instead of ink.
- The top bar is 4 px shorter; the wordmark, text links and jump links have a taller hit area.
- Headings are set at line height 1.15 instead of 1.1; tags at 1.45 instead of 1.5; textareas at 1.45 instead of 1.4; score tracking is 0.02em instead of 0.01em.
- The tick of a selected segment is a drawn shape, slightly different from the "✓" character.
- Buttons, tabs and segments react to a mouse hover.
- Unavailable selects and textareas are dashed.
- The set number in the sets table is in full ink.
- From 800 px the skill tree's scrolling container reaches the edges of the content column's padding (it was inset by 8 px).
- The gap between the tick and the label of a selected segment is 12 px instead of 8 px.
- Under 360 px wide the gutters are tighter.
- Copy: no-break spaces before `: ; ! ?` and inside « »; "×" instead of "x".

## Verification

Last run on 2026-12-05 with `perl docs/ui-design/design-system/review/check.pl`. Result: **all checks pass**.

| Check | Result |
| --- | --- |
| Classes | 46 mockup pages and 16 specimen pages (10 pages and 6 full-page frames) use 229 distinct classes; every one is defined in a linked stylesheet. All 153 product classes are used and each appears in at least one specimen (`.htmx-request`, set by htmx itself, is the one allowed exception). All 81 reviewing-aid classes are used. None of the 36 retired class names is left. |
| Pages | 1782 relative links and asset paths resolve, 733 of them with a fragment that exists. Tags balance on all 62 pages. No external URL. No duplicate id. Every `for`, `aria-labelledby` and `aria-describedby` resolves. Every input, select, textarea, button and link has an accessible name. No `style` attribute, `<style>` block, inline handler or script body. One `h1` per mockup page. |
| Icons | 21 icons in `icons.svg`; every inline sprite is an exact copy (plus `i-paste` on the deferred pages); every `<use>` resolves; every icon is used. |
| Stylesheets | 66 tokens, 21 colours per theme, same set in light and dark. Braces balance. Every `var()` names a token and every token is used. No hex colour outside `tokens.css` (one `rgb()` literal, the dialog backdrop). No text in CSS `content`. Every `url()` resolves. `theme-preview.css` matches `tokens.css`. No `data-theme` in the product CSS. |
| Contrast | 33 pairings in both themes, none below its minimum. The table is in [colour](foundations/colour.md#pairings-and-contrast). The tightest: secondary text on the light page 7.02:1 (minimum 7); the dark accent edge against the yellow fill 3.08:1 (minimum 3). |
| Documentation | 19 Markdown files; 99 relative links and anchors resolve. |

**Not verified, and why.**

- **Nothing was rendered.** No browser was available. Layout, wrapping, the dark theme, sticky and fixed bars, `:has()`, the font, the SVG tree, hover, focus rings, forced colours and print have been reasoned about and sized by calculation, never seen.
- **Fit at 320 px is calculated, not measured**, from field widths, paddings and estimated glyph widths.
- **The font's tabular figures.** The first pass could not confirm that the subset file kept the `tnum` feature (see `assets/fonts/README.md`). Still open.
- **HTML validity beyond tag balance.** The script checks that tags open and close in order; no HTML validator was run, so content-model errors (an element where the specification does not allow it) would not be caught.
- **No screen reader, no keyboard walk-through, no device.**
- **htmx behaviour** (where `.htmx-request` lands, `hx-disabled-elt`) is taken from its documentation.

## To confirm in a browser

Open [`specimens/index.html`](specimens/index.html) and [`../mockups/index.html`](../mockups/index.html) at 320 px and 360 px wide, then wide, in both themes.

### The brand (owner)

1. The light palette: paper page, near-white cards, ink outlines. Does it read as "chalk", or as beige?
2. The dark palette: slate page, chalk text, grey outlines.
3. The yellow: its hue, and how much of it there is on a typical screen.
4. The tape stripe under the top bar, on every page: signature or noise?
5. Stencilled capitals in Barlow Condensed for headings, buttons and tags: legible in French, with accents, at these sizes?
6. The chalk-stick mark and the wordmark.
7. The weight of the interface: 2 px outlines everywhere, 10 px corners, no shadows except the pressed-key edge of the primary button.
8. The "new PR" alert as the one moment of celebration: enough, too much?
9. The dark-gold edge of yellow surfaces in the dark theme (`#8f7600`), chosen by calculation.

### Things that may be broken (designer, with a browser)

10. The font loads from `css/` through `../assets/fonts/`, and digits line up in columns (tabular figures present).
11. At 320 px: no horizontal scroll on any page; the sets table of a Strength part; three PR cells with "102,5 kg" and a full date; the two home tiles; the five "add a part" buttons; the four tab-bar items.
12. The tick of a selected segment: shape, size and vertical position next to the label.
13. The busy ring: shape, speed, position after the label; still under reduced motion.
14. The sticky action bar above the tab bar on a phone, including the safe area on an iPhone; the last content is not hidden behind either bar.
15. Conditional fields show and hide with the choice (`:has()`).
16. The focus ring on every kind of control, including the whole card of a card link, a segment's label, a tree node, a row and a tab-bar item.
17. Hover on buttons, tabs, segments, cards, rows and tree nodes with a mouse; no stuck hover on touch.
18. The skill tree: scrolling in both directions, the jump links, the three node states in both themes.
19. The confirmation dialog specimen, and a real modal opening with its backdrop.
20. The native controls in dark: date picker, select list, checkbox (accent colour), search field.
21. A Windows contrast theme: every row of the forced-colours section of the accessibility page.
22. The specimens' own devices: the inline frames show the phone layout at 320 and 360 px and the wide layout at 900 px whatever the window width; a forced theme reaches them (after a reload at the latest); the two theme panels of the foundations page really differ.
23. Text at 200 %, and a printed page.

## Open items

### For the architect

- **Architecture rule 15 says 360 px; the owner's accessibility decision says 320 px.** `docs/explanation/architecture.md` was not edited. It needs "320 px" for the two documents to agree.
- The application will link **two stylesheets** and, through one of them, a font two folders up. Confirm the static-file layout keeps `css/` and `assets/` as siblings, or say where they go so the `url()` can be adjusted here.
- The **busy state** assumes htmx puts `htmx-request` on the pressed button and that `hx-disabled-elt` disables it. If requests are issued by the form element instead, the class lands on the form and the selector must change here.
- The **dialog enhancement** and **focusing the error summary** need the first-party script. Both are optional; the pages work without.
- After a structural round trip of the session form without htmx, the design asks for the response to **land on the affected part** (`#partie-n`). Confirm that is feasible with a plain form post.

### For the product owner

- **"×" in score summaries**: if an acceptance criterion quotes "3x5 @ 80 kg" literally, it now differs from the display.
- **Plural at zero**: the mockup `skills-first.html` says "0 skills acquis sur 6"; the copy rule says "0 skill acquis". The mockup was left as it was; confirm the rule.
- **A page title in the mockups** reads "Confirmer : Ring muscle-up"; the copy rule would make it the page's question. Left as it was.
- **Copy of the not-found and error pages** is new and unreviewed.
- **No feedback is drawn after deleting a session or a record** (the athlete lands on the list). Is the list without the item enough?
- The checkbox has no use in version 1; its specimen copy is invented for illustration.
- The open questions of the mockups (home shortcuts, "Cap atteint" without script, adding a lift from the session form, the tree on a phone) are unchanged: see the mockups README.

### For the developer

- Follow [Copying into the application](#copying-into-the-application); never edit the copies.
- No-break spaces are typed as real characters (U+202F, U+00A0) in the resource files; date and number helpers must emit the no-break space between a number and its unit.
- Resources contain no HTML (ADR 0009): a sentence with an emphasised value (the gain in the PR message) is two resources.
- A link that is unavailable is rendered without `href`, with `aria-disabled="true"`.
- Every icon-only button needs both an accessible name and a `title`.
- Keep `novalidate` on forms and render `aria-invalid` and `aria-describedby` from the server.
- When a component here does not cover a case, ask for it to be added; do not write page-specific CSS.
