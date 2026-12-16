# 0045. A PR session is a plan of Force parts; a heavier Force set is offered as a PR

- Status: proposed
- Date: 2026-12-16
- Issues: #543, for #545, #546 and #547 (epic #541); research #542, mockup #544
- Amends: [0017](0017-force-part-several-lifts-and-a-cap.md) and [0029](0029-planned-sessions-and-proposed-renfo.md); supersedes, for Force parts, "a session set is not a record" ([0021](0021-effort-zones-of-a-set.md), #43)

## Context

An athlete wants to plan a Force session to attempt their PRs on lifts they choose, see which of them interfere, and get a warm-up ramp and attempts for each (#541). The protocol, the target and the interfering lifts are in [Attempting a PR, and lifts that interfere](../../reference/pr-attempts.md), which the owner signed off on 2026-12-16 (#549).

Separately, a PR is entered by hand only today (#28): a Force set heavier than the PR changes nothing (#43, ADR 0021), and the automatic PR of #44 was closed in December. The owner decided on 2026-12-16 (#541):

- any Force part, planned or not, can raise a PR when it holds a heavier load, and the athlete confirms each one;
- the session view marks the set that is the athlete's current PR;
- Force parts saved before the change are offered too;
- chosen lifts that interfere are only warned about, naming them; nothing reorders or removes a lift.

What Chalker has: a plan is a session with `is_planned` (ADR 0029), and only AMRAP, For Time and EMOM are refused in a plan, so **a plan can already hold a Force part**: its score is derived, never stored, and its cap is required (ADR 0017). A run already steps through Force sets and their warm-up flags (`SessionRun`). The 1RM, recorded or estimated, is `OneRepMaxes.Of` (ADR 0020); the PR is `PrRules.CurrentPr`.

## Decision

### The PR session

**A PR session is an ordinary plan with one Force part per chosen lift.** No new table, no new column on `sessions`, no flag: once saved it is a plan like any other, edited, moved, run, validated and reminded as ADR 0029, 0031 and 0032 say. Nothing remembers that it came from the PR page. `planned_skills` stays empty.

- From the PR board, "Prévoir une séance PR" opens a picker of the athlete's lifts, each with its current 1RM, 3RM and 5RM PRs. The athlete chooses **1 to 3 lifts** (three lifts fill an hour at the research's rest times) and, for each, the rep count to attempt: 1, 3 or 5. A lift with `drop` in the seed (the Olympic lifts and the jerks) is offered at 1 only.
- The chosen lifts travel in the address of the plan page, in the order chosen: `?lift=<movement id>:<reps>`, repeated. The proposal fills the ordinary session form, which the athlete changes freely before saving, as the Renfo proposal does.
- The parts are in the order the athlete chose. **Each Force part has its warm-up sets flagged `is_warmup`** (ADR 0028) and its attempts unflagged. The ramp is part of the protocol: it is proposed even when `Chalker__Features__Warmup` is off, without the flag then.
- **The cap** of a part is 20 minutes for a 1RM or a `drop` lift, 15 for a 3RM or 5RM (the research's estimate). The athlete can change it.

### The suggestion

**`PrAttempts` in the domain computes the sets of one lift and is never stored**, from the athlete's records on the plan's date, under the research:

- **Reference load R**: the PR at the rep count; else, at 1 rep, `OneRepMaxes.Of` (estimated or converted); at 3 reps, that 1RM ÷ 1.1; at 5 reps, × 6/7.
- **Target T**: R × 1.025 when R is a record of the lift at that rep count, at least R + 2.5 kg; R itself when it is estimated or converted.
- **Ramp and attempts** as in the research's tables: for a 1RM 5 @ 50 %, 3 @ 70 %, 1 @ 85 % of R, then 92 %, 97 % and 100 % of T; for a 3RM or 5RM 5 @ 50 %, 3 @ 70 %, 2 @ 85 % of R, then 95 % and 100 % of T; for a `drop` lift 3 @ 50 %, 2 @ 70 %, 1 @ 80 %, 1 @ 88 % of R, then 94 %, 97 % and 100 % of T.
- **Loads are rounded to the nearest 2.5 kg and are never under the 20 kg bar.** The research said the nearest kilogram; the smallest plate Chalker knows is 1.25 kg (`BarbellPlates`), so a barbell is loaded in steps of 2.5 kg. Two attempts that round to the same load are kept: the athlete sees what to repeat.
- **The rests** of the research are not stored: a Force set has none. The plan page shows them once, beside each part ("3 min entre les essais").
- **A lift with no R**: no record at any rep count and none to convert from. It can be chosen; its part has no sets proposed and the page says which PR to record. The form then needs a set, as for any Force part.

### Interference

**`LiftInterference` in the domain names the pairs of chosen lifts that interfere**, for the picker and the plan page. Two lifts interfere when:

1. they have the same `family`; or
2. they share a `principal` muscle; or
3. one lists the other in a new optional seed field, `interferesWith` (names of lifts, read in both directions). Only `Clean and jerk` uses it: `Push jerk`, `Split jerk`, `Push press`.

The catalogue refuses an `interferesWith` that names an unknown movement, a movement that is not a lift, the lift itself or a name twice; such a seed stops the application and `migrate`. A lift an athlete added has no family and no muscles until the seed completes it (ADR 0040), so it interferes with nothing.

The warning only names the lifts ("Back squat et Deadlift peuvent se gêner : tu les tentes dans la même séance."), says "peuvent", and links to nothing. It is shown on the picker as soon as two interfering lifts are chosen, and again on the plan page; it never blocks the choice and never changes the order.

### PR offers

**A PR offer is derived, never stored**: a Force set of a done session (`is_planned` false) that is not a warm-up, of 1, 3 or 5 reps, strictly heavier than the athlete's PR for that lift and rep count among the records performed on or before the session's date, and the heaviest such set of the session for that lift and rep count (the first in position order on a tie). A set already declined (below) is not offered. Movement lines of a WOD or a Renfo are not offered: only Force parts.

**`PrOffers.Of` in the domain** gives them from a session and the athlete's records, so a recorded offer disappears by itself: once its record exists, the set is no longer heavier than the PR on its date.

**Where they are offered, two pages, one form:**

- **After saving a done session** (the form, a validated plan, the end of a run), when it has offers, the save goes to `/sessions/{id}/prs`, which lists them: lift, reps, load and the PR it beats ("Back squat 3RM : 102,5 kg, ton PR était 100 kg"). Each offer has "Enregistrer" and "Pas un PR". Leaving the page decides nothing. Then the page sends the athlete where the save would have gone. A session saved offline (ADR 0025) skips the page; its offers wait on the PR board.
- **On the PR board**, a line "N PR possibles dans tes séances" when any done session of the athlete has offers, opening `/records/offers`: the same list across sessions, newest session first, each with a link to its session. This is how Force parts saved before the change are offered: no batch job, no migration step.

**"Enregistrer" creates a rep-max record** for the lift, reps and load, performed on the session's date, with no note, and **linked to the session** by a new column `rep_max_records.session_id`. It goes through `RepMaxInput` like a record typed in, and the athlete is told the outcome as today (`PrRules.OnEntry`). The record is an ordinary record afterwards: it can be corrected or deleted from the record screens; correcting it keeps its link.

**"Pas un PR" sets `strength_sets.pr_declined`** on the set. Since a session's sets are replaced when it is edited (ADR 0006), an edit forgets the refusals: the session's offers come back once after an edit, which is rare enough to accept.

**A record linked to a session follows it:**

- Deleting the session deletes its linked records (`on delete cascade`).
- Saving the session again deletes a linked record when no Force set of the session, warm-up or not, has its lift and reps with at least its load any more. Then the offers are computed again.
- The athlete is not asked before either: the set the record came from no longer exists.

### The PR mark in the session view

**A Force set is marked "PR" when it is the athlete's current PR**: a record linked to the session has the set's lift, reps and load, and that record is `PrRules.CurrentPr` of its lift and rep count today. One set per lift and rep count is marked, the first in position order. The mark is derived on each view, so it moves when a later record beats it, and it disappears when the record is deleted. A record typed by hand on the same date, not linked, marks nothing. The mark is a resource text with its own style ("PR"), next to the effort zone of ADR 0021, as in the mockup of #544.

### What changes in the data

- `rep_max_records.session_id` uuid null, references `sessions(id)`, on delete cascade; same athlete (application rule, ADR 0005). Index on (`session_id`).
- `strength_sets.pr_declined` boolean not null, false by default.
- `seed/movements.json`: optional `interferesWith` on lifts.

One migration adds both columns with their defaults; no data is moved. Rolling back drops them: the records keep everything but their link.

## Alternatives considered

- **Records created without confirmation** (#44): rejected by the owner; a heavy set done for a laugh, or entered by mistake, would become a PR.
- **Storing the offers**, or a table of declined offers keyed by lift, reps and load: it would survive an edit, but it is a table for a rare case. The flag on the set is forgotten on edit, and the offer then comes back once.
- **A flag or a type for the PR session**, to name it or colour its run: nothing asks for it; its Force parts already say what it is.
- **An interference list for every pair, in the seed**: 276 pairs to keep by hand. Family and principal muscles already say it for all but one lift.
- **Loads to the nearest kilogram**, as the research wrote: they cannot be put on a bar with the plates Chalker knows.

## Consequences

- #545 builds the offers, the link, the decline flag and the PR mark, and its migration; #546 the picker, `LiftInterference` and `interferesWith`; #547 `PrAttempts` and the proposal of the plan page.
- `features.md` loses "A session set never creates a record" and describes the offers; `data-model.md` gains the two columns and the seed field.
- The warning may flag pairs whose interference was never measured at one heavy single each; it says "peuvent" for that reason.
- A PR session's warm-up sets are flagged even if the athlete never used warm-up flags before: they count nothing in the muscle map, which is right for a ramp.
