# Chalker design system

How Chalker looks, behaves and speaks: the tokens, the components, the patterns and the words, with a reference stylesheet and a specimen of every component.

**Status: draft 0.2, 2026-12-05. Provisional.** Draft 0.2 makes the system minimalist and plans every control for one thumb on a phone (owner's request, 2026-12-05; what changed is under [Changes in draft 0.2](#changes-in-draft-02)). The visual direction is not final, and nothing here has been seen in a browser yet: no browser was available where either draft was written. Everything that could be checked by script was; the rest is listed under [To confirm in a browser](#to-confirm-in-a-browser). The version becomes 1.0 when that list has been gone through and the owner accepts the look.

Chalker is a French-only, phone-first, server-rendered training log for one athlete per account. The design system serves that and nothing more general.

## Who reads what

| You are | Start with |
| --- | --- |
| The owner or a reviewer | [`review/colour-proposal.html`](review/colour-proposal.html) and [`specimens/index.html`](specimens/index.html) in a browser, then [To confirm in a browser](#to-confirm-in-a-browser) and the [decision log](#decision-log) |
| A designer drawing a screen | [Touch and mobile](foundations/layout.md#touch-and-mobile), [page types](patterns/page-types.md), then the component pages; [voice and copy](content/voice-and-copy.md) for every word |
| The developer | [Copying into the application](#copying-into-the-application), then the component pages for markup and states |

## Principles

1. **Less, and quieter.** A screen is content on a calm surface: no ornament, no shadow, hairlines only where space is not enough, words in plain sentence case. One accent, yellow, for the primary action and the current PR, and nowhere else. What is left is what the athlete came for: the numbers, and the next thing to do.
2. **Thumbs first.** Designed for one hand on a 320 px phone, wider screens as an enhancement. The primary action sits at the bottom of the screen, full width, nearest the thumb; the way out is quieter than the way forward. Every target is at least 48 px, 8 px from its neighbours, and shows that it is pressed.
3. **Focused tasks.** A form or a confirmation shows one way forward and one way out, and nothing else.
4. **Numbers are the content.** Scores and loads are the largest text of their block, in tabular figures, readable at arm's length.
5. **Never colour alone.** Every state has a word and a shape as well as a colour, and survives a forced-colours mode.
6. **The server is the source.** Every screen is a page; every interaction is a link or a form; everything works without the enhancement. The scripts that are required (notifications, and opening or saving without a network: architecture rule 3, ADR 0025) are the stated exceptions; any other script only makes a page that already works smoother, as the confirmation dialog and the action sheet do.
7. **Plain words.** "Tu", short sentences, the facts with their values, the gym's own English terms left alone.

## What is here

```
README.md                 this page: status, principles, how to use, decisions, migration, checks
foundations/
  colour.md               the 23 colour tokens in both themes, pairings, contrast, theming
  typography.md           families, sizes, weights, headings, numbers
  layout.md               touch and mobile (thumb zone, targets, pressed), spacing, shape, sizes, widths, page structure
  iconography.md          the 22 icons and how to use them
  accessibility.md        WCAG 2.2 AA plus the binding house rules
components/
  actions.md              button levels and placement, button row, text link, link tabs, action bar, dialog
  forms.md                field, controls, units, duration, segments, conditional fields, checkbox, filter
  navigation.md           skip link, top bar, main navigation, heads, jump links
  containers.md           card, list and rows, definition list, empty state
  status.md               tags, alerts, error summary, skill states, progress
  numbers.md              scores, loads, counts
  domain.md               session card, part view, session-form part, PR board, records, skill tree
  lift-pictogram.md       the drawing of each lift on the PR board
  figure-pictogram.md     the stick figure of each movement, skill and skillset, and the pick tiles of a planned Renfo
  equipment.md            the equipment tiles of a run, the bar tile and the drawing of each implement
  muscle-map.md           lift families and the muscle map: where they appear, muscle levels and their sources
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
  lift-pictograms.svg     one symbol per catalogue lift, written inline by the server
  figure-pictograms.svg   one symbol per movement, skill and skillset, written inline by the server
  equipment-pictograms.svg  one symbol per implement, written inline by the server
  body-map.svg            the reference muscle map, every part neutral, muscle parts tagged data-muscle
  lifts.json              each catalogue lift's family and muscles by level
tools/
  body_map.py             generates assets/body-map.svg and assets/lifts.json (design tool, never shipped)
  stick_figures.py        generates assets/figure-pictograms.svg and the copy the app serves (design tool, never shipped)
specimens/                every component in every state, as static HTML (open index.html);
                          frames/ holds the full pages shown inside inline frames
review/                   reviewing aids, never shipped: theme preview (CSS, JS), check.pl, and
                          colour-proposal.html (the 0.2 palette next to 0.1, with contrast)
```

The mockups of the screens are next door, in [`../mockups/`](../mockups/README.md). They are built from this folder: they link `css/`, `review/` and, through the stylesheet, `assets/fonts/`. The two folders must stay side by side.

**Deferred, not specified:** the "paste a workout as text and review it" step (#45 to #47). Its mockups keep their own styles in `../mockups/assets/mockup.css`.

## Copying into the application

`css/` and `assets/` are the reference implementation (owner's decision): the application ships these files unchanged. They are written for production: plain CSS, no preprocessor, no `@import`, no external request, nothing that needs `unsafe-inline`.

1. Copy `css/tokens.css`, `css/chalker.css`, `assets/icons.svg` and `assets/fonts/` (the WOFF2 file and `OFL.txt`) into the static files of the web project, **keeping `css/` and `assets/` as sibling folders**: `chalker.css` loads the font from `../assets/fonts/`.
2. Do **not** copy `review/`, `specimens/`, `tools/` or anything from the mockups folder. `assets/body-map.svg` is the markup the server writes inline for the muscle map, `assets/lift-pictograms.svg` the drawings it writes inline on the PR board, `assets/figure-pictograms.svg` the figures of movements and skills, and `assets/lifts.json` the data behind the map: sources for the application, not files to serve. `data-theme` must not appear in the application.
3. In the layout, link the two stylesheets in this order: `tokens.css`, then `chalker.css`.
4. Preload the font from the layout: `<link rel="preload" href="…/assets/fonts/barlow-condensed-700-latin.woff2" as="font" type="font/woff2" crossorigin>`.
5. Serve `assets/` with a long, immutable cache lifetime, and the stylesheets with whatever cache-busting the project uses for static files.
6. Reference icons from the one sprite file: `<svg class="icon" aria-hidden="true" focusable="false"><use href="…/assets/icons.svg#i-plus"/></svg>`.
7. The Content-Security-Policy of ADR 0002 needs no change: everything is same-origin, and no page needs a `style` attribute.
8. The layout's viewport is `<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">`: the bars add the safe-area insets themselves. Never `user-scalable=no` or `maximum-scale`.

The copies in the application are never edited there. A change of look is made here first (stylesheet, documentation, specimen, check), reviewed, then copied again. If the application needs something the stylesheet cannot do, that is a gap to report to the designer, not a local override.

**Markup.** The component pages and the specimens show the markup each class expects. The mockups illustrate screens and are not templates to copy verbatim.

## Conventions

**Tokens** are CSS custom properties on `:root`, with short names: a role (`--bg`, `--ink`, `--accent`), or a scale and a step (`--s4`, `--text-lg`, `--display-xl`). A value that appears in more than one rule is a token. Components never use a raw colour.

**Classes** are flat, lower case, hyphenated:

| Form | Meaning | Examples |
| --- | --- | --- |
| `.component` | a block | `.btn`, `.card`, `.pr-cell` |
| `.component-part` | a piece of that block | `.row-title`, `.alert-body`, `.pr-cell-load` |
| `.component-variant` | a lasting look, added to the component | `.btn-primary`, `.tag-pr`, `.card-flat` |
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
| O9 | 2026-12-13: the navigation gains "Accueil" as a fifth item, and on a phone the pages that carry it have no wordmark bar (#164). |

### Decisions of the designer

Taken while writing this draft. None was put to the owner; each can be contested.

| # | Decision | Why |
| --- | --- | --- |
| D1 | One `.text-link` replaces the two back-link implementations (`.focusbar .back`, `.back-link`). | They were the same control; the second name was also used for forward and edit links. |
| D2 | The stylesheet is reordered into sections; the "late additions" block is gone; the pressed look of the theme buttons moved to the reviewing aid. | It was mockup chrome living among product rules. |
| D3 | Dead rules removed: `.btn-quiet`, `.family-grid`, `.fam`, `.actionbar > .shrink`. | No page used them. |
| D4 | Headings: the element follows the outline, the look follows a class. `.eyebrow` and `.item-title` replace five one-off classes. | Five classes did two jobs. In 0.2 the look of headings changed (D32); the element-and-class rule stands. |
| D5 | Selected state has two languages on purpose: inverted fill with a mark for a choice among peers (segment, tab), the accent bar for the current destination in the navigation. | The accent stays rare; a choice and a location are different things. Documented, not changed. Partly replaced in 0.2 by D45: the navigation now uses an ink bar. |
| D6 | Hover thickens the outline by 1 px, only where a pointer can hover. | Works on every background and in both themes without a new colour; no stuck hover on touch. In 0.2 the hover outline is 1 px over a 1 px border; the rule stands. |
| D7 | One look for "unavailable" on buttons, inputs, selects, textareas, segments and checkboxes: dashed, secondary ink, no fill. | Select and textarea had none. |
| D8 | Secondary grey is allowed on the page and card colours only; accent, inverse and alert surfaces remap it in CSS. | Grey on yellow would be 1.35:1 in dark; this makes the mistake impossible. |
| D9 | French spacing: narrow no-break space before `; ! ?`, no-break space before `:` and inside « ». Applied to the mockups (207 places). Text typed by the athlete is left as typed. | A mark could start a line. |
| D10 | Five date formats, chosen by context; the existing mockups already fit the rule, so none was changed. | Three formats were in use without a stated rule. |
| D11 | "×" replaces the letter x in set and interval notation (20 places in the mockups). | Typography; and "x" reads as a letter to a screen reader. |
| D12 | Counts: two texts per count, and 0 is singular in French. | The resource format has no plurals. |
| D13 | The tick of a selected segment is drawn as a CSS shape, not a "✓" character in `content`. | Architecture rule 14 keeps text out of CSS; the glyph was also outside the font subset. |
| D14 | `--accent-edge` (dark gold `#8f7600` in dark) is the border and key shadow of accent surfaces; the tape uses `--on-accent`. | The ink edge and shadow were invisible in dark (1.01:1). Replaced in 0.2 by D31 (no shadow, no tape) and D35 (one gold edge in both themes). |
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

### Decisions of the designer, draft 0.2 (2026-12-05)

Taken to answer the owner's request for "a minimalist design system, thought mobile first, with buttons planned for mobile". The owner's O5 (the look is provisional) lets this override the "chalk and floor tape" ornament of 0.1 where the two conflict. None of these was put to the owner; each can be contested. Where one replaces a 0.1 decision, it says so.

| # | Decision | Why |
| --- | --- | --- |
| D31 | The tape stripe and the key shadow are gone (`.tape`, `--shadow-key`). There is no ornament and no shadow anywhere. | They were decoration on every page; minimalism starts by removing what carries no information. Replaces D14's shadow and the tape half of principle 1. |
| D32 | Every word is in the body face, in sentence case: headings, buttons, tabs, segments, tags, eyebrows, the tab bar. Barlow Condensed is kept for numbers and the wordmark; the wordmark is the only text in capitals. | Condensed capitals on every control were the loudest part of the look, and capitals read slower; numbers are where the condensed face earns its place. Replaces the "stencil" look of D4. |
| D33 | All lines are 1 px. Cards, lists and bars are a surface with a `--line-soft` hairline; only controls keep a 3:1 outline, now a mid grey (`--line` `#767d82` / `#7d8582`) instead of ink. | 2 px ink around every card, list, bar and control drew a grid over the content. A hairline is enough to edge a surface; a control still needs a visible boundary (WCAG 1.4.11). |
| D34 | `--ink-2` is darker in light (`#3d4449`) and lighter in dark (`#ccd1cd`). | Secondary text must keep 7:1 (O7) on the new pressed fill as well as on page and card. |
| D35 | `--accent-edge` is one dark gold (`#8f7600`) in both themes, drawn as a 1 px edge. | The ink edge in light was part of the heavy outline look; the gold keeps 3:1 against page, card and yellow in both themes. Replaces the light value of D14. |
| D36 | Four button levels: primary, secondary (`.btn`), ghost (`.btn-ghost`, new: no outline, underlined) and danger (outline to enter, solid to confirm). "Annuler" next to a confirm is a ghost button. | In 0.1 "Annuler" and the confirm were two equal outlined boxes side by side: the way out competed with the way forward. |
| D37 | The action bar stacks its buttons at full width on a phone, in markup order: "Annuler" above, the confirm at the bottom, nearest the thumb, 8 px apart. From 800 px they sit on one line, confirm last. | Equal halves at 320 px are 140 px targets touching each other, an easy wrong tap. One rule everywhere: the action the page exists for is the lowest. Contestable: iOS action sheets put Cancel at the bottom; see the open questions. |
| D38 | The primary action of a browse page is always in the action bar above the tab bar, never at the top of the page. The home mockup's "Nouvelle séance" moved there. The first-use empty state is the one exception: its button, mid-screen, replaces the action bar. | The top of a phone screen is out of one thumb's reach; 0.1 allowed a top primary "when the page is short". |
| D39 | `.btn-row` stacks at full width on a phone (12 px apart), side by side from 800 px; the safe action first, the destructive entry or the confirm last. The error page's buttons were reordered to match. | Two equal buttons side by side was the 0.1 default and the wrong-tap risk the owner pointed at. |
| D40 | Every tappable component has a pressed state: a darker fill (`--pressed`, `--accent-pressed`, `--danger-bg`), never a movement. The browser's tap flash is turned off. | 0.1 had a pressed state on buttons only (a 2 to 3 px shift); rows, cards, tabs, segments and the tab bar gave no feedback but the grey flash, which ignores their shape. |
| D41 | `--tap-gap` (8 px) is the least space between two targets. Raised from 4 px: the part tools, jump links, the sets table; set to the token: segments, link tabs, filter, type row, "add a part" grid. | Adjacent 48 px targets 4 px apart are mis-tapped with a thick or chalky finger. |
| D42 | `touch-action: manipulation` on every tappable element; `user-select: none` on button, segment, tab and tab-bar labels. Pinch zoom is never disabled. | Removes the double-tap delay and the text selection that a slow tap starts, without taking zoom away from anyone. |
| D43 | Safe-area insets on all four sides (top bars, tab bar, action bar, gutters), with `viewport-fit=cover`. The action bar above the tab bar no longer adds the bottom inset a second time; the page reserves the inset under the tab bar. | 0.1 counted the home indicator twice above the tab bar and not at all under the last content. |
| D44 | The stylesheet is mobile first: the base rules are the 320 px phone; media queries only add, from 360 px and from 800 px. The `max-width: 359px` block is gone. | The owner's request; and a narrow phone should never depend on an override. |
| D45 | The current tab-bar item is marked by a 4 px ink bar and a bold label, not by yellow. | The yellow was a third use of the accent, often right next to the yellow primary in the action bar above. Replaces the navigation half of D5. |
| D46 | The page title is 28 px at every width (was 36 px from 800 px). | One size less; the title is not the content. |
| D47 | The empty state has no frame; the progress bar has no outline and is 8 px tall; alerts keep a 1 px border in their colour. | Fewer boxes. The empty state is already told apart by its large icon and centred text. |
| D48 | Each link of an error summary is 48 px tall; a text link's target reaches 4 px past its text on each side. | Both were targets shorter than the house rule or flush with their text. |
| D49 | Fields: guidance on `inputmode`, `autocapitalize`, `type="search"`, no `autofocus` on phone pages. | The keyboard is half the screen on a phone; asking for the right one is part of the design. |
| D50 | `review/colour-proposal.html`, a self-contained page with the 0.1 and 0.2 values side by side and their contrast, is kept as a reviewing aid. | The owner asked for a swatch proposal to review the palette change. Its ratios were computed by script when it was written; `check.pl` does not read it, so it must be updated by hand if a colour changes again. Never shipped. |
| D52 | No focus bar: a task keeps the main navigation and has a back button beside its title; the run has that button alone. | Owner's request (2026-12-14): the bar looked like another application. |
| D51 | The profile is a settings menu: grouped rows showing current values, one page per subject. No new class, and no leading icon: none of the set has these meanings. | Three forms, three save buttons and the notification and about blocks made one long page. Contestable: folding each card in a `details` keeps one page, but still three saves and no overview. |
| D53 | A new component, the **action sheet** (`.dialog-sheet`, a native dialog rising from the bottom), for one primary action that leads to several ways of doing the same thing. First use: "Nouvelle séance" offers a photo of the whiteboard, a photo from the gallery, or by hand. Each row has an icon (`i-camera`, `i-image`, `i-notepad`). On a phone it is a sheet at the bottom; from 800 px a centred window. The confirmation dialog's rule "never a choice of options" now has this one exception. | Owner's request (2026-12-15): a photo import must not cost a second button or a long page, and the primary action must stay single (placement rule). Three buttons in the action bar would take about 190 px of fixed screen on every list page. Contestable: the by-hand path costs one more tap than before. **No longer used** (ADR 0052, 2026-12-18): « Nouvelle séance » is a plain link to a page of choices; the component leaves the style sheet with #704. |
| D54 | Principle 6 is reworded to follow architecture rule 3: everything works without the enhancement, with the required scripts named as exceptions. | The old wording ("nothing needs a script") was stricter than the accepted architecture since ADR 0025 and contradicted it. |
| D55 | `.empty-screen`, a modifier of the empty state: the block is centred vertically in the visible space of the page (`min-height`, so a short screen scrolls). The icon of the welcome page is the Chalker mark, not the star. | Owner's request (2026-12-16, #576): the welcome page sat at the top of a tall screen with a generic star. |
| D56 | On a phone every action bar is in the flow of the page, stuck just above the tab bar, and a short page fills the screen so that its bar is at the bottom. No bar is `position: fixed` but the run's. Replaces the fixed `.actionbar-above-tabs` of #154 and the sticky form bar, which came loose at the end of the page. | A fixed bar reserves no height of its own: the page can only guess it, and a guess fails with two or three buttons or a button on two lines. A bar in the flow reserves what it needs, with no script (#678). |
| D57 | Where a 1RM comes from has three signs on the Renfo Haltéro pages: the yellow tag and star of a PR, an outlined « ≈ » for an estimate, a sprout with no box (`.tag-start`) for a starting base. | Owner’s choice (2026-12-18, #698) among an icon alone, a tag and a gauge: the words « PR » and « Départ » alone looked the same on the tiles. |

## Changes in draft 0.2

What the owner asked for (2026-12-05): a minimalist design system, thought mobile first, with buttons and controls planned for a phone. Decisions D31 to D50 above say what was chosen and why; this section is for anyone holding 0.1 markup or comparing screens.

### Tokens

| Was (0.1) | Is now (0.2) |
| --- | --- |
| `--border` 2 px, `--border-strong` 3 px | 1 px and 2 px |
| `--ink-2` `#4a5157` / `#b7bcb8` | `#3d4449` / `#ccd1cd` |
| `--line` `#15181a` / `#9aa19e` | `#767d82` / `#7d8582` |
| `--accent-edge` `#15181a` / `#8f7600` | `#8f7600` in both themes |
| `--shadow-key` | removed (no elevation) |
| `--track-lg` | removed (no tracked small capitals left) |
| (none) | `--pressed`, `--accent-pressed` (colours), `--edge` (4 px), `--tap-gap` (8 px) |
| breakpoint `max-width: 22.4375rem` (narrow overrides) | `min-width: 22.5rem` (360 px enhancements); the 320 px values are the base |

### Classes and markup

| Was (0.1) | Is now (0.2) | Pages changed |
| --- | --- | --- |
| `div.tape` under every bar | removed, with its CSS | all 46 mockups and 6 specimen pages (one line each) |
| "Annuler" in an action bar or a dialog: `.btn` | `.btn.btn-ghost` | `session-delete`, `pr-delete`, `skill-remove-confirm`, `skill-locked-confirm`; the confirm frame and the dialog specimen |
| Home: `.btn-primary.btn-block` at the top of the page | the same link in `.actionbar.actionbar-above-tabs`, last in the content | `home.html` |
| Error page: "Réessayer" then "Retour à l'accueil" | "Retour à l'accueil" then "Réessayer" (primary last) | the error frame of the specimens |
| (none) | `.btn-ghost` | |

No other markup changes: the new button hierarchy, stacking, gaps and pressed states come from the stylesheet.

### What looks different from 0.1

- No tape stripe; no shadow under the primary button or the PR alert.
- Headings, buttons, tabs, segments, tags, eyebrows and the tab bar are in the system font, in sentence case, not in condensed capitals.
- Cards, lists and bars have a faint hairline instead of a 2 px ink outline; inputs, secondary buttons, segments and tabs have a 1 px grey outline.
- In an action bar on a phone the buttons are stacked at full width; "Annuler" is an underlined text button above the confirm button.
- "Modifier" and "Supprimer" at the end of a detail page are stacked at full width.
- On home, "Nouvelle séance" is at the bottom of the screen, above the tab bar.
- Every tappable thing darkens while it is pressed; buttons no longer move.
- The current tab-bar item has an ink bar, not a yellow one.
- The page title is 28 px on wide screens too; the empty state has no dashed frame; the progress bar is thinner and unframed; the current PR has a 4 px yellow edge.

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

Last run on 2026-12-05, for draft 0.2, with `perl docs/ui-design/design-system/review/check.pl`. Result: **all checks pass**.

| Check | Result |
| --- | --- |
| Classes | 46 mockup pages and 16 specimen pages (10 pages and 6 full-page frames) use 233 distinct classes; every one is defined in a linked stylesheet. All 153 product classes are used and each appears in at least one specimen (`.htmx-request`, set by htmx itself, is the one allowed exception). All 85 reviewing-aid classes are used. None of the 37 retired class names (now including `tape`) is left. |
| Pages | 1783 relative links and asset paths resolve, 734 of them with a fragment that exists. Tags balance on all 62 pages. No external URL. No duplicate id. Every `for`, `aria-labelledby` and `aria-describedby` resolves. Every input, select, textarea, button and link has an accessible name. No `style` attribute, `<style>` block, inline handler or script body. One `h1` per mockup page. |
| Icons | 21 icons in `icons.svg`; every inline sprite is an exact copy (plus `i-paste` on the deferred pages); every `<use>` resolves; every icon is used. |
| Stylesheets | 68 tokens, 23 colours per theme, same set in light and dark. Braces balance. Every `var()` names a token and every token is used. No hex colour outside `tokens.css` (one `rgb()` literal, the dialog backdrop). No text in CSS `content`. Every `url()` resolves. `theme-preview.css` matches `tokens.css`. No `data-theme` in the product CSS. |
| Contrast | 38 pairings in both themes, none below its minimum. The table is in [colour](foundations/colour.md#pairings-and-contrast). The tightest: secondary text on the pressed fill 7.17:1 in dark (minimum 7); the accent edge against the yellow fill 3.08:1 (minimum 3); the control outline on the light page 3.64:1 (minimum 3). |
| Documentation | 19 Markdown files; 111 relative links and anchors resolve. |

The colour proposal page (`review/colour-proposal.html`) is outside the script's scope; its 32 ratios were computed by script when it was written, none below its minimum, and it was checked to contain no URL.

**Not verified, and why.**

- **Nothing was rendered**, in 0.1 or in 0.2. No browser was available. Layout, wrapping, the stacked action bar, the dark theme, sticky and fixed bars, the safe areas, `:has()`, the font, the SVG tree, hover, pressed states, focus rings, forced colours and print have been reasoned about and sized by calculation, never seen.
- **Fit at 320 px is calculated, not measured**, from field widths, paddings and estimated glyph widths. Draft 0.2 moved words from a condensed face to the system font, which is wider: labels that fitted on one line in 0.1 (segments inside a form part, "add a part" buttons, tab-bar labels) may now wrap.
- **Pressed states on iOS.** Safari has long applied `:active` to a tapped element only when a touch listener exists on the page; with the tap flash turned off, an iPhone could show no feedback at all. See the open items for the architect.
- **The font's tabular figures.** The first pass could not confirm that the subset file kept the `tnum` feature (see `assets/fonts/README.md`). Still open.
- **HTML validity beyond tag balance.** The script checks that tags open and close in order; no HTML validator was run, so content-model errors would not be caught.
- **No screen reader, no keyboard walk-through, no device, no one-handed test on a real phone.**
- **htmx behaviour** (where `.htmx-request` lands, `hx-disabled-elt`) is taken from its documentation.

## To confirm in a browser

Open [`review/colour-proposal.html`](review/colour-proposal.html), [`specimens/index.html`](specimens/index.html) and [`../mockups/index.html`](../mockups/index.html) at 320 px and 360 px wide, then wide, in both themes. On a real phone if possible, held in one hand.

### The look (owner)

1. Minimal enough, or too bare? The page is still a warm off-white in light and slate in dark; only lines, type and ornament changed. Should the page go neutral (grey or white) as well?
2. Headings, buttons and tags in the system font, sentence case: does Chalker still feel like Chalker without the condensed capitals?
3. The yellow: its hue, and that it now appears only on the primary button and the current PR.
4. The wordmark kept in condensed capitals, the only capitals left.
5. The grey control outlines (`#767d82`): visible enough in a bright gym?
6. The "new PR" alert, now without a shadow: still a moment of celebration?
7. The ghost "Annuler": clearly a button, or does it read as a link?

### Things that may be broken (designer, with a browser)

8. The font loads from `css/` through `../assets/fonts/`, and digits line up in columns (tabular figures present).
9. At 320 px: no horizontal scroll on any page; the sets table of a Strength part (268 px in 278 px); three PR cells with "102,5 kg" and a full date; the five "add a part" buttons in the body font; the four tab-bar items; segments inside a form part.
10. The stacked action bar of a confirmation (128 px plus the safe area) on a short phone in landscape: it must not cover the warning it confirms.
11. Pressed states on every tappable component, on Android Chrome and on iOS Safari (with and without the first-party script).
12. `:active` on a whole card link (`.card-link:active`, set when the stretched link is pressed).
13. The tick of a selected segment: shape, size and position next to a body-font label.
14. The busy ring: shape, speed, position after the label; still under reduced motion.
15. The sticky action bar above the tab bar on a phone, with `viewport-fit=cover` on an iPhone: the home indicator counted once, the last content not hidden behind either bar.
16. Conditional fields show and hide with the choice (`:has()`).
17. The focus ring on every kind of control with a keyboard, and no ring left after a tap on a button.
18. Hover with a mouse; no stuck hover on touch.
19. The skill tree: scrolling in both directions, the jump links, the three node states with the thinner lines, in both themes.
20. The confirmation dialog specimen, and a real modal opening with its backdrop.
21. The native controls in dark: date picker, select list, checkbox, search field.
22. A Windows contrast theme: every row of the forced-colours section of the accessibility page, including the ghost button and the progress bar.
23. The specimens' own frames at 320, 360 and 900 px, and the theme panels.
24. Text at 200 %, and a printed page.

## Open items

### For the product owner

- **Order of a confirmation on a phone.** The design puts the confirm ("Supprimer") at the bottom, nearest the thumb, and "Annuler" just above it (D37). iOS action sheets do the opposite (Cancel at the bottom, as the safe default). Chalker's confirmation is already a second, separate page, so the design favours the action the athlete came for. Confirm, or ask for the iOS order for destructive confirmations only.
- **Home**: answered by the owner on 2026-12-05 (a dashboard, with no "Nouvelle séance" action, so D38 no longer applies to it) and on 2026-12-13 (it shows the skill progress, #168; then one section per area, Skills first as one tile per skillset with "Ton niveau" and "À travailler", PRs and sessions to follow, #176). The skillset tiles are its only tiles.
- **The look**: the brand questions above (items 1 to 7) replace those of 0.1; the tape, the stencilled capitals and the 2 px outlines they asked about are gone.
- **"×" in score summaries**: if an acceptance criterion quotes "3x5 @ 80 kg" literally, it now differs from the display.
- **A page title in the mockups** reads "Confirmer : Ring muscle-up"; the copy rule would make it the page's question. Left as it was.
- **Copy of the not-found and error pages** is new and unreviewed.
- **No feedback is drawn after deleting a session or a record** (the athlete lands on the list). Is the list without the item enough?
- The checkbox has no use in version 1; its specimen copy is invented for illustration.
- The open questions of the mockups ("Cap atteint" without script, adding a lift from the session form, the tree on a phone) are unchanged: see the mockups README.

### For the architect

- **Pressed states on iOS** may need one empty, passive `touchstart` listener registered by the first-party script (`document.addEventListener("touchstart", function () {}, { passive: true })`). Without script the pages still work; only the feedback may be missing on an iPhone. Confirm the script can carry it, or say if the tap flash should be kept instead.
- **Return key in the session form.** A Return in a single-line field submits the form with its *first* submit button, which in the session form is the structural "Monter la partie 1" (disabled, so nothing happens today). That is fragile: any change in button order would make Return move or remove a part. The design wants Return to do nothing structural; how (a first, visually hidden default button that saves, or ignoring implicit submission server-side) is an architecture choice.
- **`viewport-fit=cover`** in the layout's viewport, so that the safe-area insets are non-zero where they matter.
- **Architecture rule 15 says 360 px; the owner's accessibility decision says 320 px.** `docs/explanation/architecture.md` was not edited. It needs "320 px" for the two documents to agree.
- The application will link **two stylesheets** and, through one of them, a font two folders up. Confirm the static-file layout keeps `css/` and `assets/` as siblings, or say where they go so the `url()` can be adjusted here.
- The **busy state** assumes htmx puts `htmx-request` on the pressed button and that `hx-disabled-elt` disables it. If requests are issued by the form element instead, the class lands on the form and the selector must change here.
- The **dialog enhancement** and **focusing the error summary** need the first-party script. Both are optional; the pages work without.
- After a structural round trip of the session form without htmx, the design asks for the response to **land on the affected part** (`#partie-n`). Confirm that is feasible with a plain form post.

### For the developer

- Follow [Copying into the application](#copying-into-the-application); never edit the copies.
- "Annuler" next to a confirm button is `.btn.btn-ghost`; the confirm comes after it in the markup.
- Fields ask for the right keyboard: see [forms](components/forms.md#keyboards-on-a-phone). Never `autofocus`.
- No-break spaces are typed as real characters (U+202F, U+00A0) in the resource files; date and number helpers must emit the no-break space between a number and its unit.
- Resources contain no HTML (ADR 0009): a sentence with an emphasised value (the gain in the PR message) is two resources.
- A link that is unavailable is rendered without `href`, with `aria-disabled="true"`.
- Every icon-only button needs both an accessible name and a `title`.
- Keep `novalidate` on forms and render `aria-invalid` and `aria-describedby` from the server.
- When a component here does not cover a case, ask for it to be added; do not write page-specific CSS.
