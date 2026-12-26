# Containers

Specimen: [`../specimens/containers.html`](../specimens/containers.html). Styles: section 3 of [`../css/chalker.css`](../css/chalker.css).

## Card

`.card`: a surface on the page, edged by a hairline, with 10 px corners and 16 px padding. It groups what belongs to one thing: one session, one lift, one block of a detail page, one small form.

| Class | Look | Use |
| --- | --- | --- |
| `.card` | Surface fill, hairline edge | The default |
| `.card .card-flat` | No fill, dashed grey outline | Something that is absent on purpose: "Fin de branche : aucun skill ne dépend de celui-ci." |
| `.card .card-link` | As `.card`; the whole card is one target | A card that leads to one page |

**Whole-card link.** The card contains one link, in its title, with `.stretched`; its hit area covers the card. The whole card shows the pressed fill while it is held; hover tints it; focus rings the whole card. Rules: one link per card and no other control inside it; the link text is the title of the thing, so the link makes sense out of context.

Cards are not nested. Inside a card, inset blocks use the page colour and the small radius (`.pr-cell`).

A list of cards is a `ul.stack-sm` of `li.card`.

## List and rows

`ul.list` (or `ol.list` when the order matters): several `.row` in one surface edged by a hairline, separated by hairlines. For many similar items with one line or two each: lifts, skills, prerequisites.

```html
<ul class="list">
  <li><a class="row" href="…">
    <span class="state-badge is-achieved">…</span>
    <span class="row-main"><span class="row-title">Ring row</span><br /><span class="muted small num">depuis le 10 sept. 2025</span></span>
    <span class="row-end"><span class="state is-achieved">Acquis</span></span>
  </a></li>
</ul>
```

- `.row`: 56 px tall at least, full width: the whole row is the target. It is an `a` when it leads somewhere, a `div` otherwise. Rows touch, separated by a hairline; that is the one place where two targets have no gap.
- `.row-main` takes the room and wraps; `.row-title` is the name; a second line is `.muted.small`.
- `.row-end`: a date, a state or a chevron, in secondary ink, never wrapping under the title.
- `.app-icon`: the icon of an application, first in its row of « Applis et appareils » in Profil (#832): 40 px, 32 px below 360 px wide, the same image in both themes, decorative (`alt=""`).
- `.app-tiles` / `.app-tile` (#855): the apps catalogue, one card per app in a grid of 15 rem tiles (one column at 320 px). `.app-tile-head` holds the `.app-icon` or, without a logo, `.app-initial`, and the name; `.app-tile-foot` the state. `.is-soon` makes a tile dashed and flat: « Bientôt », neither a link nor focusable.
- A leading `.state-badge` is optional.
- `.row.is-locked` dims the title of a locked skill; the padlock badge and the word carry the state.
- A link row shows the pressed fill while held; hover tints it; focus draws the ring inside the row.

Choose a list of rows over a list of cards when items have no inner structure. Choose cards when each item has several parts (a session and its parts, a lift and its three cells).

## Definition list

`dl.dl`: label and value pairs in two columns, labels in secondary ink, values in weight 600. For the facts of one thing (intervals, total duration, load; display name, member since). The label column is 9 rem at most (7 rem under 360 px) and long values wrap.

## Facts

`ul.facts`: what to know before choosing, two to four facts, each a decorative icon and a sentence whose first words are in `strong`. On a `.card`. Not a list of links, nor label and value pairs (`dl.dl`).

## Empty state

`.empty`: a centred block, without a frame, that stands where a list would be.

- Content, in order: a 48 px icon of the area, an `h2` that says what is missing, one sentence that says what will appear here, and, when the athlete can fix it from here, the button that does ("Nouvelle séance").
- The button is full width (`.btn-block`) and stands in the middle of the screen, within reach of the thumb; on first use it replaces the action bar.
- An empty state that results from a filter has no primary button: the way out is to change the filter, or the form that follows it.
- Wording: [voice and copy](../content/voice-and-copy.md#empty-states).
- `.empty-screen` (modifier): for a first-use screen with nothing else on it, such as the welcome page. The block is a flex column centred horizontally and vertically in the visible space of the page (the viewport minus the page padding, the tab bar on a phone, the top bar from 50 rem). It uses `min-height`, so a short screen still scrolls. The icon may be the Chalker mark (`.brand-mark`, also drawn at 48 px).

The patterns that use these (lists, pagination, first use) are in [lists and empty states](../patterns/lists-and-empty.md).
