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

- **Five destinations, fixed**: Accueil, Séances, PRs, Skills, Profil, each with its icon and its word. "Lifts" is reached from the PR board. Five is the most that fits at 320 px (64 px each, no side padding): a new area needs a decision, not a sixth tab.
- **On a phone** it is a bar fixed to the bottom of the screen, in the thumb zone, 64 px tall plus the safe area, icons above 13 px labels, each item a fifth of the width. Each item shows the pressed fill while it is held.
- **From 800 px** it is a row of links in the top bar, icons before labels.
- **Current destination**: `aria-current="page"`, a 4 px ink bar (above the item on a phone, below it on wide screens), full ink instead of secondary, and a bold label. Not yellow: the accent is kept for the primary action, which often sits in the action bar just above. A page deeper in an area (a session's detail) keeps its area current.
- Labels are never hidden: no icon-only navigation.

## Focus bar

`header.focusbar`: replaces the top bar on focused tasks. It is at the top of the screen, out of easy reach of the thumb, on purpose: leaving a task should take a deliberate gesture. On a confirmation, a second "Annuler" sits in the action bar, within reach. It holds one `.text-link` with the chevron-left icon and "Annuler", which leads back to where the athlete came from, and `.focusbar-where` at the end, the wordmark as plain text, so the athlete still sees where they are. No navigation and no sign-out: one way out, one way forward.

The run of a session has no bar at all, neither this one nor the navigation: a back button named "Quitter" sits beside the title of each of its screens (`.back-title`, on a `.page.page-bare`), and leaving a begun run is confirmed in a dialog.

## Page head and section head

- `.page-head`: the `h1` and, at the end of the line, one forward `.text-link` ("Tous les lifts"). It wraps on a narrow screen.
- `.section-head`: an `h2` and, at the end, a plain link ("Tout voir") or a `.count`.

- `.back-title`: a back button (`.btn-ghost.btn-icon`, `i-back`, named with `aria-label`, "Retour au profil") beside the `h1`, for the pages of a [settings menu](../patterns/page-types.md#settings-menu).

A detail page starts with the back `.text-link` to its list, then an optional `.eyebrow`, then the `h1`.

## Jump links

`ul.jump` in a labelled `nav`: plain fragment links that scroll to a part of a long page or of the tree ("Tirage", "Poussée et anneaux", …). 48 px tall each, wrapping.

## Rules

- The athlete always has a way back that is not the browser's button: the tab bar on browse pages, "Annuler" on tasks, the back text link on details.
- Navigation never changes state. Everything in a bar is a link, except sign-out.
- The order in the markup is: skip link, bar (with navigation), `main`. The tab bar is drawn at the bottom but read first.
- Bars are edged by a hairline, not a rule: the top bar and the focus bar at their bottom, the tab bar and the action bar at their top.

## Chip row

`ul.chip-row` inside a named `nav`: links between sibling views, on one line that scrolls sideways. Used for the jump links of the whole skill tree.

- Use it for more items than tabs can hold (tabs stop at three). Keep names short: each chip is one line.
- The row runs to the screen edges, so that a cut chip shows there is more. The scrollbar is hidden; touch, a trackpad and keyboard focus scroll it.
- From 50rem the chips wrap and nothing scrolls.
- A chip with a `.family-<key>` class has a dot in the family colour.

## Family picker

`nav.family-picker` around `ul.picker-row`: one link per skill family, drawn as a progress ring (achieved / total) with the family name under it, three to a screen. Used above the tree of one family.

- The row is swiped sideways and snaps to each ring, so it can stop on any three in a row. The edge of the next ring stays in sight and fades, which is what says the row slides.
- The current family has `aria-current="page"`: filled with the family colour, bold. No underline.
- With `data-family-picker`, the first-party script keeps the row where the athlete left it from one family to the next (for the tab; else, or when that would hide the current family, it opens on the group of the current family), shows an arrow on each side and six evenly spaced dots under the row (lit for the three families in sight), and moves the row once per device (never with reduced motion). Without script the row starts at its first family and still scrolls.
- The arrows move a whole group of three; only a ring changes family.
- From 50rem the six rings share the width, without arrows or dots.
