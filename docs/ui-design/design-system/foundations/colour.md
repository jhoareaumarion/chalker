# Colour

Source of truth: [`../css/tokens.css`](../css/tokens.css). Specimen: [`../specimens/foundations.html`](../specimens/foundations.html), which shows both themes side by side.

The palette is "chalk dust and floor tape": a chalk-dusted paper page in light, a slate board in dark, ink-thick outlines, and one accent, floor-tape yellow. Status: provisional until seen in a browser (see the README, "To confirm in a browser").

## Tokens

21 colour tokens, each with a light and a dark value.

| Token | Light | Dark | Use |
| --- | --- | --- | --- |
| `--bg` | `#f3efe6` | `#131719` | The page. Also the fill of inset blocks on a card (workout text, PR cells, the bar of a form part). |
| `--surface` | `#fffdf8` | `#1d2326` | Cards, lists, inputs, buttons, the top bar, the tab bar, the action bar. |
| `--ink` | `#15181a` | `#f2efe6` | Text. Icons. The progress value. |
| `--ink-2` | `#4a5157` | `#b7bcb8` | Secondary text, the locked and unavailable states. On `--bg` and `--surface` only. |
| `--line` | `#15181a` | `#9aa19e` | The 2 px border of every card and control. |
| `--line-soft` | `#cfc8b8` | `#3a4246` | Separators between rows and the edge of quoted text. Decorative only: never the only boundary of a control. |
| `--accent` | `#ffd400` | `#ffd400` | Floor-tape yellow: the primary button, the current PR, the "new PR" alert, the brand stripe, the bar of the current tab. |
| `--on-accent` | `#15181a` | `#15181a` | Text and icons on the accent. The dark stripe of the tape. |
| `--accent-edge` | `#15181a` | `#8f7600` | The border and the hard shadow of an accent surface. |
| `--inverse-bg` | `#15181a` | `#f2efe6` | Type tags, the selected segment or tab, the achieved skill. |
| `--inverse-ink` | `#fffdf8` | `#15181a` | Text on `--inverse-bg`. |
| `--ok` / `--ok-bg` | `#136b3a` / `#dff2e3` | `#7ee19a` / `#173a25` | Success alert: border and icon / fill. |
| `--danger` / `--danger-bg` | `#b3261e` / `#fbe4e1` | `#ff9a90` / `#4a1c19` | Error text, destructive buttons, invalid fields: border, icon, text / fill. |
| `--on-danger` | `#fffdf8` | `#1d2326` | Text on the solid danger button. |
| `--warn` / `--warn-bg` | `#6b4a00` / `#fff3bf` | `#ffd866` / `#3d3400` | Warning alert: border and icon / fill. |
| `--info` / `--info-bg` | `#1d4f91` / `#e6ecf2` | `#9cc4f0` / `#22303b` | Information alert: border and icon / fill. |
| `--focus` | `#0b57d0` | `#8fc7ff` | The focus ring, and nothing else. |

## Rules

1. **One accent, used sparingly.** Yellow marks at most one thing per screen region: the primary action, or the current PR. It is never a text colour and never a background for running text other than the "new PR" alert.
2. **Colour is never the only signal.** Every state also has a word, an icon or a shape: see [accessibility](accessibility.md).
3. **Text takes `--ink`; secondary text takes `--ink-2` on `--bg` and `--surface` only.** On any tinted or filled surface the stylesheet remaps `--ink-2` so that `.muted` cannot fall below 7:1: to `--on-accent` on accent surfaces, to `--inverse-ink` on inverse surfaces, to `--ink` inside alerts. A new filled component must do the same.
4. **Semantic colours come in pairs.** The strong colour (`--ok`, `--danger`, `--warn`, `--info`) is for borders, icons and, for danger only, text. The `-bg` colour is the fill behind `--ink` text. Success, warning and information messages are written in `--ink`, not in their colour.
5. **Borders that bound a control use `--line`, `--danger` or `--accent-edge`**, all of which keep 3:1 against the page and the card. `--line-soft` does not, and is only for separators inside an already bounded block.
6. **No colour outside the tokens.** The stylesheet contains no hex value. The one literal is the backdrop of the confirmation dialog (`rgb(21 24 26 / 0.7)`), because `::backdrop` does not inherit custom properties in every supported browser.

## Pairings and contrast

These are the only pairings the system uses. Ratios are computed by [`../review/check.pl`](../review/check.pl) with the WCAG relative-luminance formula; the minimum is the house rule where it is stricter than WCAG 2.2 AA.

| Foreground on background | Light | Dark | Minimum | Where |
| --- | --- | --- | --- | --- |
| `--ink` on `--bg` | 15.54 | 15.69 | 7 | text on the page |
| `--ink` on `--surface` | 17.54 | 13.83 | 7 | text on a card |
| `--ink-2` on `--bg` | 7.02 | 9.36 | 7 | secondary text on the page |
| `--ink-2` on `--surface` | 7.93 | 8.25 | 7 | secondary text on a card |
| `--ink` on `--info-bg` | 14.99 | 11.75 | 7 | information alert |
| `--ink` on `--ok-bg` | 15.24 | 10.95 | 7 | success alert |
| `--ink` on `--warn-bg` | 15.99 | 10.81 | 7 | warning alert |
| `--ink` on `--danger-bg` | 14.68 | 12.41 | 7 | error alert, invalid field |
| `--on-accent` on `--accent` | 12.46 | 12.46 | 7 | primary button, PR tag, PR alert |
| `--inverse-ink` on `--inverse-bg` | 17.54 | 15.51 | 7 | type tag, selected segment and tab, achieved node |
| `--on-danger` on `--danger` | 6.43 | 7.78 | 4.5 | solid danger button |
| `--danger` on `--bg` | 5.70 | 8.83 | 4.5 | error text, danger button on the page |
| `--danger` on `--surface` | 6.43 | 7.78 | 4.5 | error text, danger button on a card |
| `--danger` on `--danger-bg` | 5.38 | 6.98 | 4.5 | error tag |
| `--ok` on `--ok-bg` | 5.62 | 7.87 | 3 | icon and border of the success alert |
| `--warn` on `--warn-bg` | 7.23 | 9.04 | 3 | icon and border of the warning alert |
| `--info` on `--info-bg` | 6.84 | 7.44 | 3 | icon and border of the information alert |
| `--ok`, `--warn`, `--info` on `--bg` | 5.73, 7.03, 7.09 | 11.27, 13.11, 9.94 | 3 | alert borders against the page |
| `--line` on `--bg` | 15.54 | 6.84 | 3 | card and control borders |
| `--line` on `--surface` | 17.54 | 6.03 | 3 | control borders on a card |
| `--ink-2` on `--bg` / `--surface` | 7.02 / 7.93 | 9.36 / 8.25 | 3 | dashed border of an unavailable control |
| `--focus` on `--bg` | 5.57 | 10.12 | 3 | focus ring |
| `--focus` on `--surface` | 6.28 | 8.92 | 3 | focus ring on a card |
| `--accent-edge` on `--bg` | 15.54 | 4.09 | 3 | edge of accent surfaces |
| `--accent-edge` on `--surface` | 17.54 | 3.60 | 3 | edge of accent surfaces on a card |
| `--accent-edge` on `--accent` | 12.46 | 3.08 | 3 | key shadow against the yellow fill |
| `--inverse-bg` on `--surface` | 17.54 | 13.83 | 3 | selected segment, achieved badge |

Pairings that are below 3:1 on purpose, and why that is acceptable:

| Pair | Light | Dark | Why |
| --- | --- | --- | --- |
| `--line-soft` on `--surface` | 1.64 | 1.55 | Row separators. Decorative: the rows are still distinct by their content and the list has a `--line` border. |
| `--accent` on `--surface` | 1.41 | 11.11 | The bar of the current tab in light. The state is carried by the stronger ink, the underline and `aria-current`. |
| `--accent` on `--bg` | 1.25 | 12.60 | The yellow fill against the paper page. The `--accent-edge` border carries the boundary. |

## Themes

- The theme follows the device setting (`prefers-color-scheme`) and nothing else. There is no theme choice in the product and no stored preference (owner's decision). `tokens.css` holds one light set on `:root` and one dark set inside the media query.
- `color-scheme: light dark` is declared, so native controls (date picker, select list, scrollbars, checkbox) follow the theme.
- The accent and the text on it are the same in both themes. What changes in dark is the edge: an ink border and an ink shadow would vanish against the slate page (1.01:1), so `--accent-edge` becomes a dark gold that reads against both the page and the yellow.
- The `data-theme` attribute seen in the mockups and specimens is a reviewing aid defined in [`../review/theme-preview.css`](../review/theme-preview.css). It is not in the product stylesheets and must not be added to them.

## Forced colours

In a forced-colours mode (Windows contrast themes) the system replaces backgrounds and removes shadows. The stylesheet keeps every state readable by borders and system colours: see [accessibility](accessibility.md#forced-colours).
