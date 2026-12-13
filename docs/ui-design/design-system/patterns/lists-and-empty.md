# Lists, empty states and long content

Specimen: [`../specimens/containers.html`](../specimens/containers.html). Components: [containers](../components/containers.md).

## Lists

- Lists are rendered by the server, in an order the server decides. There is no client-side sorting or filtering (architecture rule 2).
- Each list says its order in a line of secondary text when the order is not obvious ("Du plus lourd au plus léger").
- An item that leads somewhere is entirely a link: a `.card-link` or an `a.row`, with a chevron when it is a row or a split title.
- Cards for items with inner structure, rows for one-line or two-line items: see [containers](../components/containers.md#list-and-rows).

## Pagination

Lists that grow without bound (sessions) show 20 items, then:

1. A position line, centred, in secondary ink with tabular figures: "Séances 1 à 20 sur 47".
2. One full-width secondary button to the next page: "Afficher les 20 suivantes".

On the last page the button is not rendered and the line still shows the position ("Séances 41 à 47 sur 47"). There are no numbered pages and no infinite scroll. Each page has its own URL.

Bounded lists (the lift catalogue, the 34 skills, the records of one lift and rep-max) are shown whole.

## Filtering

A filter is a search field submitted to the server (the lift catalogue). Under it, a status line with `role="status"` gives the count and the term in guillemets, and a link to clear the filter: "5 lifts sur 22 contiennent « clean ». Effacer le filtre".

## Empty states

Every list has an empty state; a blank area is never the answer.

| Situation | What is shown |
| --- | --- |
| **First use**: the athlete has nothing yet (no session, no record, no achieved skill) | An `.empty` block: what will appear here and the primary button that creates the first one. The page keeps its `h1` and its navigation. |
| **Nothing in this slot**: one lift has no record for 5RM | In a grid, a dash with a hidden "aucun record". In a history, an `.empty` block without urging: "Aucun record. Tu n'as pas encore enregistré de max sur ce lift." |
| **No match** for a filter | An `.empty` block that repeats the term, suggests checking the spelling, and points to what follows (the "add a lift" form, pre-filled with the term). No primary button. |
| **Nothing by nature**: a skill that leads to no other | A `.card-flat` with one sentence: "Fin de branche : aucun skill ne dépend de celui-ci." |

- A first-use page also drops what would be noise with no data: counts at zero stay (they are true), shortcuts to empty pages go.
- An empty state is not an error and does not use the danger or warning colours.

## Partial content

- A session without a title shows "Séance sans titre" in italics (`.untitled`) wherever the title would be.
- A part without a score shows its type tag alone in a summary.
- An optional value that is absent (a note, a cap) is not rendered at all: no empty label, no dash. The dash is reserved for grids, where a hole would misalign the cells.

## Long content

The interface must hold with the longest values the stories allow.

| Content | Limit | Behaviour |
| --- | --- | --- |
| Lift name | 60 characters | Wraps above the PR cells and in rows; never truncated |
| Session title | 100 characters | Wraps in the card and in the `h1` |
| Skill name in the tree | Three lines of 12 characters | Wrapped by the server into `text` lines; the node does not grow |
| Notes, workout text | 2000 characters | Shown whole, with their line breaks |
| Strength summary | Many groups | Wraps over several lines in the session card |
| A word without spaces | Any | Breaks anywhere rather than widening the page |
| A session with 10 parts, a part with 20 sets | The maxima | A long page; parts are not collapsed |
| A load such as "102,5 kg" in a PR cell | 6 characters and the unit | Fits three across at 320 px (by calculation; to confirm in a browser) |

Text is never cut with an ellipsis. If it does not fit, it wraps; if wrapping breaks the layout, the layout is changed.

## Loading

Lists do not load in pieces: the page arrives whole. See [confirmation and feedback](confirmation-and-feedback.md#waiting).
