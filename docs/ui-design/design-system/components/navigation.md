# Navigation and shell

Specimen: [`../specimens/navigation.html`](../specimens/navigation.html). Styles: section 2 of [`../css/chalker.css`](../css/chalker.css). When to use which bar: [page types](../patterns/page-types.md).

## Skip link

`a.skip-link`, "Aller au contenu", first element of `body`, pointing to `main`. Off-screen until focused, then an accent-filled label at the top left.

## Top bar

`header.topbar`: the wordmark, and the main navigation.

- **Wordmark** (`a.brand`): the chalk mark and "Chalker" in the display face. It links to the home page and is 48 px tall. On public pages (access denied, sign-in unavailable, not found, error) it is a `span`, or a link where a home page makes sense, and it is alone in the bar.
- **Name and sign-out** (`.topbar-who`): the display name and a small "Se déconnecter" button, shown from 800 px wide only. On a phone both are on the "Profil" page. Sign-out is a button in a form, never a link (architecture rule 11).

## Tape

`div.tape`: the yellow and dark diagonal stripe under the bar, 8 px tall. It is the brand signature and appears on every page, directly under the top bar or the focus bar. It is decoration: no role, no text.

## Main navigation

`nav.mainnav` with `aria-label="Navigation principale"`, inside the top bar in the markup.

- **Four destinations, fixed**: Séances, PRs, Skills, Profil, each with its icon and its word. Home is reached by the wordmark; "Lifts" from the PR board. A fifth item does not fit the thumb zone at 320 px with a readable label: a new area needs a decision, not a fifth tab.
- **On a phone** it is a bar fixed to the bottom of the screen, 64 px tall, icons above labels, each item a quarter of the width.
- **From 800 px** it is a row of links in the top bar, icons before labels.
- **Current destination**: `aria-current="page"`, a tape-coloured bar (above the item on a phone, below it on wide screens), stronger ink, and an underline. A page deeper in an area (a session's detail) keeps its area current.
- Labels are never hidden: no icon-only navigation.

## Focus bar

`header.focusbar`: replaces the top bar on focused tasks. It holds one `.text-link` with the chevron-left icon and "Annuler", which leads back to where the athlete came from, and `.focusbar-where` at the end, the wordmark as plain text, so the athlete still sees where they are. No navigation and no sign-out: one way out, one way forward.

## Page head and section head

- `.page-head`: the `h1` and, at the end of the line, one forward `.text-link` ("Tous les lifts"). It wraps on a narrow screen.
- `.section-head`: an `h2` and, at the end, a plain link ("Tout voir") or a `.count`.

A detail page starts with the back `.text-link` to its list, then an optional `.eyebrow`, then the `h1`.

## Jump links

`ul.jump` in a labelled `nav`: plain fragment links that scroll to a part of a long page or of the tree ("Tirage", "Poussée et anneaux", …). 48 px tall each, wrapping.

## Rules

- The athlete always has a way back that is not the browser's button: the tab bar on browse pages, "Annuler" on tasks, the back text link on details.
- Navigation never changes state. Everything in a bar is a link, except sign-out.
- The order in the markup is: skip link, bar (with navigation), tape, `main`. The tab bar is drawn at the bottom but read first.
