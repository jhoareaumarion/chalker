# 0056. A proposed session opens on the summary of the steps; the server keeps drawing its movements and its charts

- Status: accepted by the owner on 2026-12-20, with the three points at its end; the choices left to the mockup (#820) were made the same day
- Date: 2026-12-20
- Issues: #819, for #820 to #822 (epic #817)
- Amends: [0054](0054-correct-a-session-step-by-step.md) and [0053](0053-wod-libre-step-by-step.md) (the proposed sessions leave the long form), [0029](0029-planned-sessions-and-proposed-renfo.md) (what a proposal fills), [0045](0045-pr-session-and-pr-offers.md) and [0046](0046-renfo-for-a-lift-pr.md) (where a lift is drawn, and from which sets)

## Context

Chalker prepares three sessions: PR (`/sessions/plan/pr`), Renfo Haltéro and Renfo Skill (`/sessions/plan`). Each fills the long form, under cards that already show every lift. Since M30, « Refaire un autre jour » and a benchmark open on « Ta séance », a summary already filled, with a page per part. The owner decided on 2026-12-20 that the proposed sessions open there too, and that **when a load is changed, the chart of the lift shows the new load**.

What the code says:

- **A saved proposal is already corrected in the steps** (#772), with its warm-ups, notes, loaded holds and first-PR search. Only its opening before the first save is missing.
- **The skills, the lifts and the area are in the address**, read again when the plan is saved. The form does not hold them.
- **The die and the choice of another movement run on the server**: they need the skills, the area, the records and the sessions done before. They change the reps, the load, and sometimes the sets, the rest and the note of the part.
- **The chart and the effort pills are drawn by the server** (`PrChart`, `SetEffort`), from the sets proposed, not from those of the form.
- A proposal is always a plan, dated now when it opens. It is never queued for later, and keeps no draft.

## Decision

### The page

- **The addresses do not change**, nor do the pages of choice before them. `/sessions/plan` and `/sessions/plan/pr` open the steps on the summary, as `/sessions/new/filled` does, and post to themselves.
- The proposal is read as « Refaire » reads a session: the parts, checked as a plan, then `SessionSteps.Of`. There is no second way to describe a part to the script.
- The summary holds what the proposal rests on, the date, one card per part and « Planifier ». A lift is shown once: its chart, target and sets are in the card of its Force part.
- The estimated length stays that of the proposal as made, as today.
- **The long form stays** at the same address with `form=full`, without script or for a proposal the steps cannot show.

### One question to the server: a part, changed

The script sends the session as it stands, with the fields it would save, and what is asked: draw another movement for a line, put this movement on a line, or only read the part again. The same page answers with **the part as the steps hold it and, for a lift, its chart, its target and its tiles**. The plan is not saved.

- **The die and the choice of a movement** use the code of the long form, unchanged in its rules. The movements already drawn travel with the part, so that the die does not offer them again at once.
- The steps count a Renfo in rounds where the proposal counts times. The server reads both as one before it changes the sets of a part.
- The die is on each movement of a proposed Renfo part, warm-up left out. With nothing else to draw, the page says so.
- **« Changer », in the menu of the same movements**, opens the choice of movements for that line. It is new in the steps, where a movement is otherwise removed and another added. A movement added, or one of a part the athlete added, stays in the browser as in « WOD libre »: it is not part of the proposal.

### The chart follows the sets

`PrAttempts` gains one rule, in the domain: the attempt of a lift **from the sets as they stand**. The same `PrChart` draws it. It is asked when the athlete comes back from a set, and when a draft is taken up.

| | Follows the sets | Does not change |
| --- | --- | --- |
| PR, with a record | points, scale, effort pills; the target is the heaviest set at the reps attempted, with its gain, if it beats the PR; otherwise there is no target, and the card says that no set beats the PR | the line of the PR |
| PR, from an estimate | the same; the target is the first set that reaches the estimate, the heavier ones are « en plus » | the line of the estimate |
| First-PR search | the examples start again from the first set | |
| Renfo Haltéro | points, scale, effort pills; there is no target | the line of the 1RM or of the base |

- Warm-up sets are those flagged. With the warm-up feature off, they are the sets lighter than the first attempt proposed.
- The rests drawn are those of the rules of ADR 0045 and 0046; they are not stored.
- **A chart never shows an old load.** It is hidden as soon as a set changes, until the answer comes. Without network it stays hidden, with a line that says why; the sets stay right and can still be changed.
- A Force part whose lift was replaced, or that holds a second one, is an ordinary part: it has no chart.

### The date

Today a proposal must be dated today or later, and stays a plan whatever its time. The owner chose on the mockup (#820) what a past day does:

- **A. Refused, as today: chosen.** Nothing to build: the session is run or validated from its plan.
- **B. Entered as done**, with its RPE: not chosen. Today would still have to mean a plan, or every proposal would open as done. The save would have to record the PRs of the Force sets, and to keep the sets as proposed (`planned_sets`), without which the next loads would not follow what was lifted (#323).

### Draft, refusal, offline

- **A draft, as for the other new sessions**, kept only once something was changed, and found again at the same address. Another entry waiting is never erased without asking (#796). A draft of a proposal made on an earlier day is dropped: its date and its loads are no longer those Chalker would propose.
- « Changer le type de travail », the place and « Garder seulement » lead to another proposal. They ask first when something was changed.
- A refused save opens the page that holds the error, with what was entered.
- **Still never queued** (ADR 0025): proposing needs the network, and so does saving. Without it, the page says so and the draft keeps the changes.

## Alternatives considered

- **Draw the chart in the browser.** It would follow without a request, but the zones, the scale, the target and the words would be written twice, in C# and in JavaScript. A request a change is enough: a proposal already needs the network.
- **Move only the points of the chart in the browser.** The scale, the target and the gain would be wrong as soon as a load leaves the range drawn.
- **Keep the chart of the proposal, marked « proposition d'origine ».** Refused by the owner.
- **Send the rules of the die to the browser**, or every possible movement with its load. Much more code and data for a button pressed now and then.
- **Save the plan first, then open it in its editing state.** Nothing to build for the summary, but a proposal only looked at would leave a plan, with its reminders.

## Consequences

- No migration and no new column. Rolling back the image brings the long form back; a draft left on the phone stays unread.
- #821 builds the opening on the summary, the question to the server for a lift, and the rule of `PrAttempts`. #822 adds the die, the choice of a movement and the context of a Renfo. Neither needs to be split.
- The long form keeps its die and its picker for use without script: both pages call the same code.
- Tests: the domain for the attempt from changed sets; the Web tests for each proposal read by the steps and saved unchanged, which must give the plan the long form gives, and for the answers of the server; the browser only for what the script does, a load changed and a movement drawn.
- `features.md` is brought in step by each story.

## Confirmed by the owner at acceptance

1. Without network, the chart is hidden rather than shown with an old load.
2. A changed proposal is kept as a draft for the day only.
3. When no set beats the PR any more, the card says so and shows no target; nothing is refused.

## Chosen on the mockup (#820)

The owner merged the mockup on 2026-12-20 with the options it proposed:

1. In a PR session, the chart of a lift is visible on its card, its sets folded under it.
2. In a Renfo Haltéro, the chart is folded with the sets.
3. A past date is refused, as today.
