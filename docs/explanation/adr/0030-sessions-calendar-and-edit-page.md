# 0030. A calendar over the sessions list; a session is edited on its own page

- Status: accepted by the owner on 2026-12-15; amended by [0054](0054-correct-a-session-step-by-step.md) on 2026-12-20 (the edit page holds the steps, opened on the session)
- Date: 2026-12-13
- Issues: #211
- Supersedes the editing in place of #102

## Context

An athlete wants to find a session and see how often they train without scrolling through the list. The list loads 20 sessions at a time, and since [0029](0029-planned-sessions-and-proposed-renfo.md) holds plans of later dates. A form opened inside a card does not live well under a calendar that follows the scroll.

## Decision

**The server renders the whole calendar with the list.** Every week from the month of the oldest session to the month of the newest, or of today, is in the page, and all but one week (or one month) is hidden. A stretch of more than 12 months without a session is left out. `sessions.js` moves between weeks and months, follows the scroll and unfolds the month, without a request.

**Older sessions are added by the script**, which asks for the list with more rows (`?shown=`) and inserts the items it lacks, so that open cards stay open.

**Without script** the arrows, "Mois" and "Semaine" are links (`?at=`, `?cal=month`), a day is a link to its card, and "Afficher les 20 suivantes" remains. The strip does not follow the scroll and the list does not open at today.

**A session is edited on `/sessions/{id}/edit`**, with no calendar and no other session.

## Alternatives considered

- **Draw the calendar in the script from a list of days.** A smaller page, but a second place that formats dates and holds French text, and nothing without script.
- **Fetch each week or month from the server.** A request on most scrolls, and no calendar offline.
- **Keep editing in place.** The card grows to several screens under a strip that moves with the scroll.

## Consequences

- The sessions page grows with the history: about one hundred bytes per day, before compression.
- For offline reading (#193, [0025](0025-offline-mode.md)): the cached list holds its calendar, but only the cards it was rendered with; a day beyond them needs the network. Editing a session offline needs its `/sessions/{id}/edit` page among the pages kept.
