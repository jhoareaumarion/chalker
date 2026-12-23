# Iconography

Source of truth: [`../assets/icons.svg`](../assets/icons.svg). Specimen: [`../specimens/foundations.html`](../specimens/foundations.html#s-icons).

## The set

22 icons, drawn for Chalker. Grid 24 by 24, stroke only, stroke width 2, round caps and joins, no fill. They are plain line drawings, a little heavier than the 1 px lines of the interface, so that they read at 18 px.

| Symbol | Drawing | Used for |
| --- | --- | --- |
| `i-home` | House | "Accueil" in the navigation |
| `i-sessions` | Clipboard | "Séances" in the navigation; empty state of sessions |
| `i-prs` | Barbell | « Haltéro » in the navigation (ADR 0063); empty state of records |
| `i-skills` | Tree of nodes | "Skills" in the navigation; the "Arbre" tab |
| `i-profile` | Person | "Profil" in the navigation |
| `i-plus` | Plus | Create or add: "Nouvelle séance", "Enregistrer un max", "Ajouter une série" |
| `i-check` | Tick | Save and confirm buttons; success alert; achieved skill |
| `i-edit` | Pencil | "Modifier" |
| `i-trash` | Bin | Delete a session or a record; remove a part |
| `i-x` | Cross | Remove a set |
| `i-up`, `i-down` | Arrows | Move a part up or down |
| `i-back` | Chevron left | Back link; back button beside a title |
| `i-chevron` | Chevron right | A row or a card that leads somewhere |
| `i-pause`, `i-play` | Two bars, triangle | Pause and resume a run; `i-play` also marks the link to a video (#1029) |
| `i-search` | Magnifier | The filter button; "no match" empty state |
| `i-list` | List | The "Liste" tab |
| `i-star` | Star | The current PR |
| `i-target` | Target | An available skill |
| `i-lock` | Padlock | A locked skill |
| `i-info` | Circled i | Information alert |
| `i-warn` | Warning triangle | Warning and error alerts, error messages, the "À corriger" tag |
| `i-logout` | Door with arrow | "Se déconnecter" |
| `i-camera` | Camera | The row that takes a photo of the whiteboard (« Quel WOD ? ») |
| `i-image` | Picture with a sun and hills | The row that chooses a photo from the gallery |
| `i-notepad` | Notepad with a pencil | The row that fills a session by hand |
| `i-dumbbell` | Dumbbell, slanted | « Renfo » in the sheet « Prévoir » of the PR board (ADR 0046); not the barbell of `i-prs`, which names the PRs |
| `i-trophy` | Cup | « Séance PR » in the sheet « Prévoir »: an attempt at a record (ADR 0045) |
| `i-sprout` | Sprout with two leaves | The starting base of a lift without a PR (#698) |

One icon has one meaning. `i-check` is the exception by design: "done" covers both the save button and the achieved state.

The deferred "paste a workout" mockups use one more icon, `i-paste`, which is not part of the set.

## Using an icon

```html
<svg class="icon" aria-hidden="true" focusable="false"><use href="/assets/icons.svg#i-plus"/></svg>
```

- `.icon` is 24 px; add `.icon-sm` for 18 px inside tags, error messages, state badges and text links. No other size, except the 48 px icon that `.empty` draws by itself.
- An icon takes the colour of the text around it (`stroke: currentColor`). Do not colour an icon on its own; alerts colour theirs through the alert class.
- **An icon never stands alone as the only carrier of meaning to a sighted reader unless it is one of the conventional controls below.** Next to a label it is decoration: `aria-hidden="true"`, and the label is the name.
- **Icon-only buttons** are allowed for: move up, move down, remove a part, remove a set, the filter submit, and in a run the previous set, pause and skip. Each has an accessible name that says what it acts on ("Monter la partie 2", "Retirer la série 3") through `aria-label` or a `.visually-hidden` span, and a `title` with the short verb. They are 48 by 48 px (`.btn-icon`).
- Icons are always inline SVG referencing a symbol: no icon font, no image file per icon, no icon from another origin.

## Where the symbols live

- **In the application:** one self-hosted sprite file, referenced with `<use href="…/icons.svg#id">`. Symbols inherit `stroke` and `fill` from the `.icon` class of the referencing `<svg>`, so the sprite file carries geometry only. The sprite is cached as immutable, so the app adds its file version to every reference (`IconSpriteTagHelper` turns `/assets/icons.svg#id` into `/assets/icons.svg?v=…#id`): an icon added later shows in a browser that cached the older sprite.
- **In the mockups and specimens:** the same symbols are repeated inline at the top of each page, because Chromium does not load an external `<use>` from `file://`. The check script verifies that every inline copy is identical to the canonical file.

## Adding an icon

Add one only when a new concept appears that no existing icon covers and that a word alone does not serve. Draw it on the 24 grid with a 2 px stroke, round caps, no fill, inside a 2 px margin; give it an id `i-<noun>`; add it to `icons.svg`, to the table above and to the specimen. Check it at 18 px: a drawing that closes up at that size is too detailed.

## Other drawings

- **The brand mark** is a stick of chalk with three specks of dust, drawn inline next to the wordmark (`.brand-mark`). It uses `--ink` and `--ink-2`, not the accent. The favicon (`assets/favicon.svg`) is the same drawing in fixed colours, the dark theme's `--ink` and `--ink-2` on a tile of the light theme's `--ink`, so it reads on light and dark browser chrome alike; keep the two in step.
- **The glyphs inside skill-tree nodes** (tick, target, padlock) are redrawn at the node's coordinates by the server as part of the tree SVG. They mirror `i-check`, `i-target` and `i-lock`.
- **The muscle map** is drawn by the server as inline SVG, like the skill tree: a flat front and back body chart, coloured by classes. See [muscle map](../components/muscle-map.md).
- **The lift pictograms** are not icons of the set: one drawing per lift on a 48 grid, shown at 48 px on the PR board. See [lift pictogram](../components/lift-pictogram.md).
- There is no illustration and no photograph anywhere in the product.
