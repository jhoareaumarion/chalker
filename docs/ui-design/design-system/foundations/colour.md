# Colour

Source of truth: [`../css/tokens.css`](../css/tokens.css). Specimen: [`../specimens/foundations.html`](../specimens/foundations.html), which shows both themes side by side. Proposal page with the 0.1 values next to the 0.2 ones: [`../review/colour-proposal.html`](../review/colour-proposal.html) (reviewing aid).

The palette is quiet on purpose: a warm off-white page and near-white cards in light, a dark slate page and cards in dark, grey hairlines, ink text, and **one accent, yellow, kept for the primary action and the current PR**. Status: provisional until seen in a browser (see the README, "To confirm in a browser").

## Tokens

46 colour tokens, each with a light and a dark value. Draft 0.2 changed three values (`--ink-2`, `--line`, `--accent-edge` in light) and added two tokens (`--pressed`, `--accent-pressed`). The six priority tokens (`--priority-*`) were added on 2026-12-15 for the priority map and the home tile (#388, ADR 0039). The six volume tokens (`--volume-*`) were added on 2026-12-15 for the volume map of the muscle review (#387, ADR 0039). The nine muscle-map tokens (`--body-*`, `--muscle-*`) were added on 2026-12-05 for the [muscle map](../components/muscle-map.md), at the owner's values; the six muscle colours were replaced on 2026-12-14 by stronger steps, chosen by the owner, so that the three levels stay apart with a colour-vision deficiency. The six effort tokens (`--effort-*`, `--on-effort-*`) were added on 2026-12-12 for the effort pill (#142, ADR 0021). The six skillset tokens (`--family-*`) were added on 2026-12-13 for the skillsets, at the owner's choice of palette. The two `--skip*` tokens and the blue of the timer buttons are those of the run of a session (#298).

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `--bg` | `#f3efe6` | `#131719` | The page. Also the fill of inset blocks on a card (workout text, PR cells, the bar of a form part). |
| `--surface` | `#fffdf8` | `#1d2326` | Cards, lists, inputs, buttons, the top bar, the tab bar, the action bar. |
| `--ink` | `#15181a` | `#f2efe6` | Text. Icons. The progress value. The bar of the current tab-bar item. |
| `--ink-2` | `#3d4449` | `#ccd1cd` | Secondary text, the locked and unavailable states. On `--bg`, `--surface` and `--pressed` only. |
| `--line` | `#767d82` | `#7d8582` | The 1 px outline of a control: input, select, secondary button, segment, link tab, tag. |
| `--line-soft` | `#cfc8b8` | `#3a4246` | Hairlines: the edge of cards, lists and bars, separators between rows, the progress track. Decorative only: never the only boundary of a control. |
| `--accent` | `#ffd400` | `#ffd400` | The primary button, the current PR (tag, row edge, the "new PR" alert), the skip link. |
| `--accent-pressed` | `#e6bf00` | `#e6bf00` | The primary button while it is pressed. |
| `--on-accent` | `#15181a` | `#15181a` | Text and icons on the accent. |
| `--accent-edge` | `#8f7600` | `#8f7600` | The 1 px edge of an accent surface. |
| `--inverse-bg` | `#15181a` | `#f2efe6` | Type tags, the selected segment or tab, the achieved skill. |
| `--inverse-ink` | `#fffdf8` | `#15181a` | Text on `--inverse-bg`. |
| `--pressed` | `#e4ddcf` | `#343d42` | Any neutral control, row or card while it is pressed. |
| `--ok` / `--ok-bg` | `#136b3a` / `#dff2e3` | `#7ee19a` / `#173a25` | Success alert: border and icon / fill. |
| `--danger` / `--danger-bg` | `#b3261e` / `#fbe4e1` | `#ff9a90` / `#4a1c19` | Error text, destructive buttons, invalid fields: border, icon, text / fill; the pressed fill of the danger outline button. |
| `--on-danger` | `#fffdf8` | `#1d2326` | Text on the solid danger button. |
| `--warn` / `--warn-bg` | `#6b4a00` / `#fff3bf` | `#ffd866` / `#3d3400` | Warning alert: border and icon / fill. |
| `--info` / `--info-bg` | `#1d4f91` / `#e6ecf2` | `#9cc4f0` / `#22303b` | Information alert: border and icon / fill. |
| `--sleep` / `--sleep-soft` | `#5b45b0` / `#d9d2f2` | `#a898f2` / `#3b3366` | The night measure sleep, in « Avant ta séance » (#961): the dot and the marker / the filled part of its mini scale. Violet, a hue no other measure uses. |
| `--hrv` / `--hrv-soft` | `#9a2f6b` / `#f1d6e5` | `#ec8fc0` / `#5a2c46` | The night measure HRV (RMSSD) of the same card: the dot, the band and the marker / a soft fill. Plum. |
| `--load` / `--load-soft` | `#a8650a` / `#f3e1c2` | `#d9963a` / `#4d3a1c` | The session load (#1012, #1005): the dot and the last 7 days' bars of « Forme » and « Tendances » / the blocks before. Amber, warm like effort, none of the alarm hues. |
| `--skip` / `--skip-bg` | `#8a3b00` / `#ffe6d1` | `#ffb27a` / `#43260f` | The button that skips a set of a run: edge and icon / fill. |
| `--focus` | `#0b57d0` | `#8fc7ff` | The focus ring, and nothing else. |
| `--body-fill` / `--body-stroke` | `#f1f5f9` / `#94a3b8` | `#cbd2da` / `#7d8a9b` | Muscle map only: the silhouette and its outline. |
| `--muscle-off` | `#e2e8f0` | `#bac3ce` | Muscle map only: a muscle the lift does not work. |
| `--muscle-1-core` / `--muscle-1-edge` | `#f0872b` / `#d87a27` | `#f0872b` / `#d87a27` | Muscle map only: en soutien, as a radial gradient from core to edge, in the map and the swatch of its legend. |
| `--muscle-2-core` / `--muscle-2-edge` | `#cf4f0a` / `#ba4709` | `#cf4f0a` / `#ba4709` | Muscle map only: secondaires. |
| `--muscle-3-core` / `--muscle-3-edge` | `#8a2108` / `#7c1e07` | `#8a2108` / `#7c1e07` | Muscle map only: principaux. Never any of these for text or for a state; the level is always written as well. |
| `--volume-1-core` / `--volume-1-edge` | `#17a596` / `#159487` | `#17a596` / `#159487` | Volume map of the muscle review only: faible, a radial gradient from core to edge, in the map and the swatch of its legend (ADR 0039). |
| `--volume-2-core` / `--volume-2-edge` | `#0e7369` / `#0d685e` | `#0e7369` / `#0d685e` | Volume map only: moyen. |
| `--volume-3-core` / `--volume-3-edge` | `#07423c` / `#063b36` | `#07423c` / `#063b36` | Volume map only: élevé. Never for text or for a state; the level is always written as well. Measured on the core colours in OKLab ΔE×100, normal vision and simulated protanopia, deuteranopia and tritanopia: adjacent levels differ by 12 or more, and the lowest from an unworked muscle by 24 or more in the light theme, 13 or more in the dark one. In the dark theme the highest level is only 1.4:1 against the card: it is read on the light grey silhouette, and its swatch has a border. |
| `--priority-1-core` / `--priority-1-edge` | `#5b9cf0` / `#528cd8` | `#5b9cf0` / `#528cd8` | Priority map and tile of the muscle review only: priorité faible, a radial gradient from core to edge, in the map and in the disc and bullets of its level (ADR 0039). |
| `--priority-2-core` / `--priority-2-edge` | `#2b6bd9` / `#2760c3` | `#2b6bd9` / `#2760c3` | Priority map and tile: moyenne; also the top edge of the tile. |
| `--priority-3-core` / `--priority-3-edge` | `#163a85` / `#143478` | `#163a85` / `#143478` | Priority map and tile: haute. Never for text or for a state; the level is always written as well. Same measures as the volume tokens. |
| `--effort-reserve` / `--on-effort-reserve` | `#14532d` / `#fffdf8` | `#7ee19a` / `#15181a` | Effort pill only: green, 2 reps or more in reserve. The fill, and the label on it. |
| `--effort-near` / `--on-effort-near` | `#f2b300` / `#15181a` | `#ffd866` / `#15181a` | Effort pill only: yellow, near the predicted maximum. An amber, kept apart from the accent yellow. |
| `--effort-beyond` / `--on-effort-beyond` | `#a1231c` / `#fffdf8` | `#ff9a90` / `#15181a` | Effort pill only: red, beyond the predicted maximum. Never alone: the pill also has the zone's icon and words. |
| `--hrz-1` | `#808890` | `#8f989d` | Heart rate zone 1 of a watch's workout only (grey, Polar's colour; #901, ADR 0061): a band behind the heart rate chart (at 20 % opacity), the bar of its zone, its part of the stacked bar of a card and its swatch. |
| `--hrz-2` | `#1f7ac4` | `#3fa3e6` | Heart rate zone 2 of a watch's workout only (blue, Polar's colour; #901, ADR 0061): a band behind the heart rate chart (at 20 % opacity), the bar of its zone, its part of the stacked bar of a card and its swatch. |
| `--hrz-3` | `#2e8b36` | `#5cbf4f` | Heart rate zone 3 of a watch's workout only (green, Polar's colour; #901, ADR 0061): a band behind the heart rate chart (at 20 % opacity), the bar of its zone, its part of the stacked bar of a card and its swatch. |
| `--hrz-4` | `#c07a00` | `#f2c300` | Heart rate zone 4 of a watch's workout only (yellow-orange, Polar's colour; #901, ADR 0061): a band behind the heart rate chart (at 20 % opacity), the bar of its zone, its part of the stacked bar of a card and its swatch. |
| `--hrz-5` | `#d3172b` | `#ff4d57` | Heart rate zone 5 of a watch's workout only (red, Polar's colour; #901, ADR 0061): a band behind the heart rate chart (at 20 % opacity), the bar of its zone, its part of the stacked bar of a card and its swatch. Never alone: Z1 to Z5 are always written beside them. |
| `--family-pulling` | `#1033b0` | `#63a9f4` | Skillset `pulling`: chip, achieved and available skill, progress bar. |
| `--family-pushing` | `#b1010b` | `#fe817a` | Skillset `pushing`: chip, achieved and available skill, progress bar. |
| `--family-inversion` | `#722699` | `#e089f4` | Skillset `inversion`: chip, achieved and available skill, progress bar. |
| `--family-core` | `#6b3317` | `#d19c11` | Skillset `core`: chip, achieved and available skill, progress bar. |
| `--family-legs` | `#3a6200` | `#8bde57` | Skillset `legs`: chip, achieved and available skill, progress bar. |
| `--family-rope` | `#005c7e` | `#1cd9db` | Skillset `rope`: chip, achieved and available skill, progress bar. |
| `--family-cardio` | `#9b0062` | `#ff85c8` | Skillset `cardio`: chip, achieved and available skill, progress bar. |

## Rules

1. **One accent, used sparingly.** Yellow marks the primary action or the current PR, and nothing else: not the navigation, not decoration. It is never a text colour and never a background for running text other than the "new PR" alert.
2. **Colour is never the only signal.** Every state also has a word, an icon or a shape: see [accessibility](accessibility.md).
3. **Text takes `--ink`; secondary text takes `--ink-2` on `--bg`, `--surface` and `--pressed` only.** On any tinted or filled surface the stylesheet remaps `--ink-2` so that `.muted` cannot fall below 7:1: to `--on-accent` on accent surfaces, to `--inverse-ink` on inverse surfaces, to `--ink` inside alerts. A new filled component must do the same.
4. **Semantic colours come in pairs.** The strong colour (`--ok`, `--danger`, `--warn`, `--info`) is for borders, icons and, for danger only, text. The `-bg` colour is the fill behind `--ink` text. Success, warning and information messages are written in `--ink`, not in their colour.
5. **A control is bounded by `--line`, `--danger` or `--accent-edge`**, all of which keep 3:1 against the page and the card. A surface (card, list, bar) is bounded by the `--line-soft` hairline, which does not, and does not need to: it is not a control.
6. **No colour outside the tokens.** The stylesheet contains no hex value. The one literal is the backdrop of the confirmation dialog (`rgb(21 24 26 / 0.7)`), because `::backdrop` does not inherit custom properties in every supported browser.
7. **Skillset colours name a skillset, nothing else.** (One exception, at the owner's choice: the round bubbles of a run show them without the name; the accessible name gives the round, and no state rests on the colour.) Each skillset also has its name written where its colour shows, and the state of a skill never rests on the colour. Text on them keeps the house 7:1, which makes the light values dark and closer to each other. With a colour-vision deficiency some skillsets look alike, such as Gainage and Jambes in light: the written name is what tells them apart.

## Pairings and contrast

These are the only pairings the system uses. Ratios are computed by [`../review/check.pl`](../review/check.pl) with the WCAG relative-luminance formula; the minimum is the house rule where it is stricter than WCAG 2.2 AA.

| Foreground on background | Light | Dark | Minimum | Where |
| --- | --- | --- | --- | --- |
| `--ink` on `--bg` | 15.54 | 15.69 | 7 | text on the page |
| `--ink` on `--surface` | 17.54 | 13.83 | 7 | text on a card |
| `--ink-2` on `--bg` | 8.63 | 11.65 | 7 | secondary text on the page |
| `--ink-2` on `--surface` | 9.74 | 10.27 | 7 | secondary text on a card |
| `--ink` on `--pressed` | 13.20 | 9.65 | 7 | text on a pressed control, row or card |
| `--ink-2` on `--pressed` | 7.33 | 7.17 | 7 | secondary text on a pressed row or card |
| `--ink` on `--info-bg` | 14.99 | 11.75 | 7 | information alert |
| `--ink` on `--ok-bg` | 15.24 | 10.95 | 7 | success alert |
| `--ink` on `--warn-bg` | 15.99 | 10.81 | 7 | warning alert |
| `--on-effort-reserve` on `--effort-reserve` | 8.96 | 11.15 | 7 | label on the green fill of the effort pill |
| `--on-effort-near` on `--effort-near` | 9.53 | 12.97 | 7 | label on the yellow fill of the effort pill |
| `--on-effort-beyond` on `--effort-beyond` | 7.45 | 8.73 | 7 | label on the red fill of the effort pill |
| `--ink` on `--danger-bg` | 14.68 | 12.41 | 7 | error alert, invalid field |
| `--on-accent` on `--accent` | 12.46 | 12.46 | 7 | primary button, PR tag, PR alert |
| `--on-accent` on `--accent-pressed` | 10.04 | 10.04 | 7 | primary button while pressed |
| `--inverse-ink` on `--inverse-bg` | 17.54 | 15.51 | 7 | selected segment and tab, achieved node |
| `--inverse-ink` on `--family-pulling` | 9.73 | 7.23 | 7 | name on an achieved skill, current chip |
| `--family-pulling` on `--surface` | 9.73 | 6.45 | 3 | outline of an available skill, dot, progress bar |
| `--inverse-ink` on `--family-pushing` | 7.18 | 7.33 | 7 | name on an achieved skill, current chip |
| `--family-pushing` on `--surface` | 7.18 | 6.54 | 3 | outline of an available skill, dot, progress bar |
| `--inverse-ink` on `--family-inversion` | 8.42 | 7.69 | 7 | name on an achieved skill, current chip |
| `--family-inversion` on `--surface` | 8.42 | 6.86 | 3 | outline of an available skill, dot, progress bar |
| `--inverse-ink` on `--family-core` | 9.79 | 7.20 | 7 | name on an achieved skill, current chip |
| `--family-core` on `--surface` | 9.79 | 6.42 | 3 | outline of an available skill, dot, progress bar |
| `--inverse-ink` on `--family-legs` | 7.06 | 10.77 | 7 | name on an achieved skill, current chip |
| `--family-legs` on `--surface` | 7.06 | 9.60 | 3 | outline of an available skill, dot, progress bar |
| `--inverse-ink` on `--family-rope` | 7.29 | 10.19 | 7 | name on an achieved skill, current chip |
| `--family-rope` on `--surface` | 7.29 | 9.08 | 3 | outline of an available skill, dot, progress bar |
| `--inverse-ink` on `--family-cardio` | 8.04 | 8.02 | 7 | name on an achieved skill, current chip |
| `--family-cardio` on `--surface` | 8.04 | 7.15 | 3 | outline of an available skill, dot, progress bar |
| `--hrz-1` on `--surface` | 3.54 | 5.41 | 3 | bar and swatch of heart rate zone 1 on a card |
| `--hrz-2` on `--surface` | 4.45 | 5.75 | 3 | bar and swatch of heart rate zone 2 on a card |
| `--hrz-3` on `--surface` | 4.25 | 6.83 | 3 | bar and swatch of heart rate zone 3 on a card |
| `--hrz-4` on `--surface` | 3.43 | 9.53 | 3 | bar and swatch of heart rate zone 4 on a card |
| `--hrz-5` on `--surface` | 5.26 | 4.88 | 3 | bar and swatch of heart rate zone 5 on a card |
| `--on-danger` on `--danger` | 6.43 | 7.78 | 4.5 | solid danger button |
| `--danger` on `--bg` | 5.70 | 8.83 | 4.5 | error text, danger button on the page |
| `--danger` on `--surface` | 6.43 | 7.78 | 4.5 | error text, danger button on a card |
| `--danger` on `--danger-bg` | 5.38 | 6.98 | 4.5 | error tag; danger button while pressed |
| `--ok` on `--ok-bg` | 5.62 | 7.87 | 3 | icon and border of the success alert |
| `--warn` on `--warn-bg` | 7.23 | 9.04 | 3 | icon and border of the warning alert |
| `--info` on `--info-bg` | 6.84 | 7.44 | 3 | icon and border of the information alert |
| `--ok`, `--warn`, `--info` on `--bg` | 5.73, 7.03, 7.09 | 11.27, 13.11, 9.94 | 3 | alert borders against the page |
| `--sleep` on `--surface` | 7.07 | 6.39 | 3 | dot and marker of the sleep row of a card; the filled part (`--sleep-soft`, 1.43 / 1.40) is decoration, the marker and the figure carry the value |
| `--hrv` on `--surface` | 6.90 | 7.01 | 3 | dot, band and marker of the HRV row of a card |
| `--load` on `--surface` | 4.56 | 6.34 | 3 | dot and last bars of the load of a card; the blocks before (`--load-soft`) are decoration, the figure carries the value |
| `--line` on `--bg` | 3.64 | 4.77 | 3 | control outlines on the page |
| `--line` on `--surface` | 4.11 | 4.20 | 3 | control outlines on a card |
| `--ink-2` on `--bg` / `--surface` | 8.63 / 9.74 | 11.65 / 10.27 | 3 | dashed outline of an unavailable control |
| `--focus` on `--bg` | 5.57 | 10.12 | 3 | focus ring |
| `--focus` on `--surface` | 6.28 | 8.92 | 3 | focus ring on a card |
| `--accent-edge` on `--bg` | 3.85 | 4.09 | 3 | edge of accent surfaces |
| `--accent-edge` on `--surface` | 4.34 | 3.60 | 3 | edge of accent surfaces on a card |
| `--accent-edge` on `--accent` | 3.08 | 3.08 | 3 | the edge against the yellow fill |
| `--inverse-bg` on `--surface` | 17.54 | 13.83 | 3 | selected segment, achieved badge |
| `--ink` on `--line-soft` | 10.71 | 8.92 | 3 | progress value against its track |
| `--ink` on `--surface` | 17.54 | 13.83 | 3 | bar of the current tab-bar item |

Pairings that are below 3:1 on purpose, and why that is acceptable:

| Pair | Light | Dark | Why |
| --- | --- | --- | --- |
| `--line-soft` on `--surface` | 1.64 | 1.55 | Hairlines around cards and lists and between rows. Decorative: the content and the spacing carry the grouping; no control relies on them. |
| `--accent` on `--surface` | 1.41 | 11.11 | The yellow edge of the current PR row in light. The state is carried by the star tag, the words "PR actuel" and the larger load. |
| `--accent` on `--bg` | 1.25 | 12.60 | The yellow fill against the page. The `--accent-edge` hairline carries the boundary, and the label carries the meaning. |
| `--pressed` on `--surface` | 1.33 | 1.43 | The pressed fill. It is feedback while the finger is down, not information; the next page is the answer. |

## Themes

- The theme follows the device setting (`prefers-color-scheme`) and nothing else. There is no theme choice in the product and no stored preference (owner's decision). `tokens.css` holds one light set on `:root` and one dark set inside the media query.
- `color-scheme: light dark` is declared, so native controls (date picker, select list, scrollbars, checkbox) follow the theme.
- The accent, its pressed fill, its edge and the text on it are the same in both themes.
- The `data-theme` attribute seen in the mockups and specimens is a reviewing aid defined in [`../review/theme-preview.css`](../review/theme-preview.css). It is not in the product stylesheets and must not be added to them.

## Forced colours

In a forced-colours mode (Windows contrast themes) the system replaces backgrounds. The stylesheet keeps every state readable by borders and system colours: see [accessibility](accessibility.md#forced-colours).
