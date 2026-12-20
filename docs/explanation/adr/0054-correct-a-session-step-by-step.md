# 0054. A saved session is corrected in the steps: one editing page, untouched parts sent back as they were, one save

- Status: accepted by the owner on 2026-12-20, with the three points at its end; amended the same day by the owner, on the mockup (#766):
  - a data migration (#791) replaces « no migration »: a For Time done N times becomes N rounds, a rest saved once in a Renfo of several sets becomes one per set, and a Renfo that holds only a rest becomes a rest between two parts. The same rules apply at each save. An EMOM can no longer be entered as done several times; one that is keeps its count, carried unseen. When saved data may be converted is in « When saved data is converted »;
  - in a Renfo made of sets, a movement always shows one row per set, the same or not; in the other parts the sets are said once, unless those saved differ;
  - a rest inside a part has one duration, taken after each set, unless those saved differ;
  - « Renfo libre » and the first session after the onboarding (#795), « Refaire un autre jour » (#796) and a benchmark (#797) are entered in the steps too, opened already filled (mockup #794). The photo of the whiteboard and the proposed sessions (Renfo Skill, Haltéro, PR) keep the long form; amended by [0056](0056-proposed-sessions-on-the-summary.md) on 2026-12-20: the proposed sessions open in the steps too
- Date: 2026-12-20
- Issues: #765, for #766 to #772 (epic #754)
- Amends: [0030](0030-sessions-calendar-and-edit-page.md) (what the edit page shows), [0053](0053-wod-libre-step-by-step.md) (the steps correct a session, and hold more than « Libre » makes) and [0025](0025-offline-mode.md) (a correction has a draft)
- Builds on: [0049](0049-plan-any-session-and-planned-wods.md) (the score of a plan is asked when it is validated)

## Context

« WOD libre » is entered one short page at a time since M29. Correcting any session, and validating a plan, still open the long form. The owner decided on 2026-12-20, on the proposals of #766:

- Every session is corrected in the steps, wherever it came from.
- « Modifier », at the top of the session's page, turns it into an editing state: a blue band « Modification en cours », a tinted page, a pencil and a menu on each part.
- A pencil opens one page for the whole part. « OK » on a detail comes back to that page, never to a next step.
- « Enregistrer » saves everything once. « Annuler » and the back arrow ask first when something would be lost.
- « Valider » asks the score, then the RPE, on the pages that exist.

Three facts shape the rest:

- Saving replaces the parts of a session (ADR 0006). A field the page does not post is erased.
- The steps hold less than the database allows: one set per movement line, no rest line, no text beside the movements, EMOM intervals of 60 s only.
- « Modifier », « Valider », the notification after a plan, the home page and the muscle page all lead to `/sessions/{id}/edit`. Corrections waiting on a phone are posted there.

## Decision

### The page

- **The address stays `/sessions/{id}/edit`**, and so does its handler, with the validation and the fields of the session form. The page now holds the steps, opened on the session in its editing state, drawn like the session's page. It opens at the part that was on screen. The session's page itself gains only the button at its top.
- It is the steps of `/sessions/new/steps`, with the same script and partials, and another way round: the session in the middle, each page leading back to it. The flow of a new « WOD libre » does not change.
- **A plan whose day has come** opens on the date and the score, then the RPE, whose button saves. That page has a way to the parts. « Modifier » on that plan opens the same page on the parts. Saving still validates the plan, unless it is moved to later.
- **A plan still to come** opens on its parts, with neither score nor RPE.
- The 1RMs shown are those of the session's date (ADR 0020), not today's. A saved load changes only when the athlete changes it or its %.
- **The long form stays** at `/sessions/{id}/edit?form=full`, posting to the same address. It opens without script, through a link, and for a session the steps cannot show yet.

### Nothing is lost

- **What is not touched is sent back as it was read.** With each part, the server gives two things: what the steps show, and the fields the long form would post for it. A part whose movements are not changed posts those fields as they are. Its score comes from the score page, only if that was changed.
- A part that is changed posts what the steps hold. What has no control there is carried by its line, set or part, and leaves with it:

| Carried, not shown as a field | On |
| --- | --- |
| Benchmark and version (dropped when the type changes, as today) | part |
| Text read from a photo, and the type it was read as | part |
| First-PR search | part |
| « Échec », reps in reserve | Force set |

- **The steps learn the rest**, for the parts that have it. They do not offer it to a new « WOD libre »:

| Saved today | In the steps | Story |
| --- | --- | --- |
| Sets that differ on one movement | a list of sets on the page of the movement, 1 to 20, each with its reps, value, unit, « ×2 » and warm-up mark | #769 |
| cal/h, min, or another unit than the movement's | shown and kept on its set | #769 |
| Rest line inside a part | a line « Repos » with a duration per set | #769 |
| Text beside the movements, note of a Force part | a text field on the page of the part | #770 |
| Warm-up part | a box on the page of a Force or Renfo part | #770 |
| EMOM with another interval, or with every movement in each interval | the interval and the count on the page of its time; its lines have reps and loads, not durations | #770 |
| EMOM or For Time done several times | « Nombre de fois » on the page of its time, when it is more than 1 | #770 |
| For Time in « reps faites » | its score page keeps that field | #770 |

- **Until a story ships, a session with something the steps cannot show opens the long form**, whole. The server decides, from one list of what is missing, `SessionSteps.CanShow`. Each story shortens it; #772 removes it.

### Corrections not saved yet

- They are kept in the page, and in a draft on the phone, one per session, as a new « WOD libre » has (ADR 0053). The phone's back button cannot be stopped to ask a question, and closing the app does not ask either: with the draft, both lose nothing. Opening the session's correction again takes it up, with the notice « Saisie reprise ».
- « Annuler » and the back arrow of the editing state ask « Abandonner tes modifications ? », only when something changed, then erase the draft. Saving, queueing and signing out erase it too.
- The draft keeps the `Version` it was made from. If the session changed since, saving says so, by the rule below.

### Conflicts and the outbox

- The rules of ADR 0025 stand. A session changed elsewhere shows the conflict on the editing state, with what was typed; saving again keeps it.
- A value the server refuses opens the page that holds it. In a part sent back as it was read, which a newer rule could refuse, the message shows on the part.
- Offline, the page is among those copied for the sessions of the last 3 months, as today. The correction waits in the outbox, and takes the place of an earlier one of the same session.
- **A correction queued by the long form before the change** is sent as it is: same address, same fields. If the server refused it, opening it from the outbox leads to the long form, which can show it, and needs the network.

### When saved data is converted

Added by the owner on 2026-12-20. « No migration » was a consequence of pages that show every format, not a principle. Saved data is converted to a newer format only when all four hold:

1. The newer format says exactly the same thing. Nothing is guessed; where the data alone does not tell, the owner confirms it.
2. The older format can no longer be saved afterwards: the server applies the same rule at each save.
3. A case disappears from the code.
4. The migration is tested, and a dump of the database is taken just before it, since rolling back the image does not undo it.

| Saved | Converted? |
| --- | --- |
| For Time done N times | yes, N rounds |
| Renfo that holds only a rest | yes, a rest between two parts |
| Rest saved once in a Renfo of several sets | yes, one per set; the owner confirmed that it was taken after each set |
| EMOM with intervals other than 60 s | no, it has no equivalent |
| EMOM saved by sets, with no duration per movement | no, the order and the durations would be guessed |

## Alternatives considered

- **The editing state inside `/sessions/{id}`**, without another page. No load between reading and editing, but every session's page would carry the choice of movements, the steps and the 1RMs, also in its copy on the phone, for a button rarely used.
- **Only what the steps show is posted**, with each story adding fields. Simpler, but one forgotten field silently erases data, and the session most at risk is an old one nobody looks at.
- **Save each correction at once**, with no « Enregistrer ». Fewer taps for one figure, but moving a part and then changing its score would save a session in between, with its PRs, and several changes in the outbox for one correction. The owner kept one save.
- **A PATCH of one field or one part.** Parts have no identity across saves (ADR 0006), and the server would need a second way to validate a session.
- **Open a session the steps cannot show, with that part locked.** The score could be corrected sooner, but the athlete would meet a part that cannot be opened, for the length of three stories.
- **Remove the long form.** It still enters a photo and the proposed sessions, and it is the page without script.

## Consequences

- One data migration (#791) and no new column. Rolling back an image loses nothing and does not undo the conversion, which the release before reads; a draft of a correction stays unread on the phone.
- The fields of a part are written in C# as the form would post them, a second place beside the Razor partials. A test reads each kind of part, writes its fields, binds them again and compares: it fails when a new column is forgotten.
- That comparison covers every kind of session the database allows. Browser tests cover what only the script does: a part changed, the draft, « Annuler », the outbox, and a session opened and saved unchanged.
- `steps.js` (about 1,500 lines) grows again. #767 moves the editing state to a file of its own, which joins the scripts kept for offline use.
- The copy of the edit page on the phone changes in size; #767 measures it against today's.
- « Ignorer » on a set of « PR trouvés » (`pr_declined`) is still lost when the session is saved, as today.
- `features.md` is brought in step by each story.

## Confirmed by the owner at acceptance

1. **The draft.** Closing the app or pressing the phone's back button in the middle of a correction keeps it: « Modifier » takes it up again. Only « Annuler » and the back arrow drop it, after asking.
2. **Older things are corrected, not offered.** An EMOM « toutes les 90 s » or sets that differ can be corrected, but « WOD libre » still does not create them; the owner does not want them there for now.
3. **In between.** While #769 to #771 are being built, some older sessions still open the long form, « Valider » included.
