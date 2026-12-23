# Navigation and shell

Specimen: [`../specimens/navigation.html`](../specimens/navigation.html). Styles: section 2 of [`../css/chalker.css`](../css/chalker.css). When to use which bar: [page types](../patterns/page-types.md).

## Skip link

`a.skip-link`, "Aller au contenu", first element of `body`, pointing to `main`. Off-screen until focused, then an accent-filled label at the top left.

## Top bar

`header.topbar`: the wordmark, and the main navigation.

**Below 800 px, a page with the main navigation shows no wordmark bar**: the header only holds the tab bar, "Accueil" leads home, and the content starts under the status bar. Public pages, which have no navigation, keep their bar.

- **Wordmark** (`a.brand`): the chalk mark and "Chalker" in the display face, in capitals: the only capitals in the product. From 800 px it links to the home page and is 48 px tall. On public pages (access denied, sign-in unavailable, not found, error) it is a `span`, or a link where a home page makes sense, and it is alone in the bar.
- **Name and sign-out** (`.topbar-who`): the display name and a small "Se déconnecter" button, shown from 800 px wide only. On a phone both are on the "Profil" page. Sign-out is a button in a form, never a link (architecture rule 11).

## Main navigation

`nav.mainnav` with `aria-label="Navigation principale"`, inside the top bar in the markup.

- **Five destinations, fixed**: Accueil, Séances, Haltéro, Skills, Profil, each with its icon and its word. "Lifts" is a tab of Haltéro (ADR 0063). Five is the most that fits at 320 px (64 px each, no side padding): a new area needs a decision, not a sixth tab.
- **On a phone** it is a bar fixed to the bottom of the screen, in the thumb zone, 64 px tall plus the safe area, icons above 13 px labels, each item a fifth of the width. Each item shows the pressed fill while it is held.
- **From 800 px** it is a row of links in the top bar, icons before labels.
- **Current destination**: `aria-current="page"`, a 4 px ink bar (above the item on a phone, below it on wide screens), full ink instead of secondary, and a bold label. Not yellow: the accent is kept for the primary action, which often sits in the action bar just above. A page deeper in an area (a session's detail) keeps its area current.
- Labels are never hidden: no icon-only navigation.

## Page head and section head

- `.page-head`: the `h1` and, at the end of the line, one forward `.text-link` ("Tous les lifts"). It wraps on a narrow screen.
- `.section-head`: an `h2` and, at the end, a plain link ("Tout voir") or a `.count`.

- `.back-title`: a back button (`.btn-ghost.btn-icon`, `i-back`, named with `aria-label`) beside the `h1`, on the pages of a [settings menu](../patterns/page-types.md#settings-menu), on every [focused task](../patterns/page-types.md#focused-task-page) and on the screens of a run, where it is named "Quitter" and leaving a begun run is confirmed. The run has no navigation either (`.page.page-bare`).

A detail page starts with the back `.text-link` to its list, then an optional `.eyebrow`, then the `h1`.

## Jump links

`ul.jump` in a labelled `nav`: plain fragment links that scroll to a part of a long page or of the tree ("Tirage", "Poussée et anneaux", …). 48 px tall each, wrapping.

## Rules

- The athlete always has a way back that is not the browser's button: the tab bar, the back button beside the title of a task, the back text link on details.
- Navigation never changes state. Everything in a bar is a link, except sign-out.
- The order in the markup is: skip link, bar (with navigation), `main`. The tab bar is drawn at the bottom but read first.
- Bars are edged by a hairline, not a rule: the top bar at its bottom, the tab bar and the action bar at their top.

## Chip row

`ul.chip-row` inside a named `nav`: links between sibling views, on one line that scrolls sideways. Used for the jump links of the whole skill tree.

- Use it for more items than tabs can hold (tabs stop at three). Keep names short: each chip is one line.
- The row runs to the screen edges, so that a cut chip shows there is more. The scrollbar is hidden; touch, a trackpad and keyboard focus scroll it.
- From 50rem the chips wrap and nothing scrolls.
- A chip with a `.family-<key>` class has a dot in the skillset colour.

## Skillset picker

`nav.family-picker` around `ul.picker-row`: one link per skillset, drawn as a progress ring (achieved / total) with the skillset name under it, three to a screen. Used above the tree of one skillset.

- The row is swiped sideways and snaps to each ring, so it can stop on any three in a row. The edge of the next ring stays in sight and fades, which is what says the row slides.
- The current skillset has `aria-current="page"`: filled with the skillset colour, bold. No underline.
- With `data-family-picker`, the first-party script keeps the row where the athlete left it from one skillset to the next (for the tab; else, or when that would hide the current skillset, it opens on the group of the current skillset), shows an arrow on each side and six evenly spaced dots under the row (lit for the three skillsets in sight), and moves the row once per device (never with reduced motion). Without script the row starts at its first skillset and still scrolls.
- The arrows move a whole group of three; only a ring changes skillset.
- From 50rem the six rings share the width, without arrows or dots.

## Anchor bar

`nav.anchor-bar[data-anchor-bar]` around `ul` of plain links to the sections of a long page (« Tendances »). Sticky at the top, links in equal parts of the width, 44 px tall, no icons.

- The current section has `aria-current="true"`: ink text and a 3 px ink bar under it. The accent stays for the primary action and the PR.
- Each target carries `.anchor-target`, a scroll margin so that the bar does not hide its heading.
- Without script the links are plain; the first-party script sets `aria-current` on the section in view.

**As tabs of one page** (the page of a done session: Contenu, Effort, Corps; #1027): the same bar with `data-session-tabs`, its targets carrying `.anchor-target`. Under the title, above the date and its icons, which stay above every tab. The first-party script shows one part at a time with `hidden`, marks its link `aria-current="true"`, scrolls to the top on a tap and keeps the tab in the address without a step in the history; an address naming a part opens on it. Nothing is fetched. What a part needs from elsewhere, such as SVG gradients, sits outside all of them. Without script the whole page shows and the links are plain.

**As links to other pages** (ADR 0063): the tabs of Haltéro, « PR », « Progrès » and « Lifts », at the top of the three pages. Same look, two or three links in equal parts of the width, inside a labelled `nav.anchor-bar` without `data-anchor-bar`: the server marks the current page with `aria-current="page"` and no target needs `.anchor-target`. The first-party script shows the page of a tab in place, without loading it again (#991, `data-section-tabs`). The same links in the same order on each of the pages.
