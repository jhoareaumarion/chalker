# 0045. A PR session is a plan of Force parts; a heavier Force set becomes a PR by itself

- Status: accepted by the owner on 2026-12-16; amended by [0056](0056-proposed-sessions-on-the-summary.md) on 2026-12-20 (the PR session opens on the summary of the steps, and the chart of a lift follows its sets); amended by [0060](0060-prs-from-wod-and-renfo-lines.md) on 2026-12-21 (a Renfo set of a lift becomes a record too, a WOD line never); amended by [0077](0077-warm-up-of-a-pr-session.md) on 2026-12-29 for the app (a warm-up part comes first)
- Date: 2026-12-16
- Issues: #543, for #545, #546, #547, #567, #570 and #571 (epic #541); research #542 and #566, mockups #544 and #569
- Amends: [0017](0017-force-part-several-lifts-and-a-cap.md), [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md) (the hang clean ratio), [0029](0029-planned-sessions-and-proposed-renfo.md) and [0032](0032-run-a-planned-session.md); supersedes, for Force parts, "a session set is not a record" ([0021](0021-effort-zones-of-a-set.md), #43)

## Context

An athlete wants to plan a Force session to attempt their PRs on lifts they choose, see which of them interfere, and get a warm-up ramp and attempts for each (#541). The research is in three reference pages the owner signed off on 2026-12-16:

- [Attempting a PR](../../reference/pr-attempts.md) (#549): the protocol and the target;
- [Estimating a lift from other lifts, and the first PR](../../reference/lift-links.md) (#568): ratios between lifts, and how to find a first record;
- [Lifts that interfere](../../reference/lift-interference.md) (#568): a rule by movement pattern.

A PR is entered by hand only today (#28): a Force set heavier than the PR changes nothing (#43, ADR 0021). The owner decided on 2026-12-16 (#541, review of the mockup #544):

- **any Force set heavier than the PR becomes a record by itself**, PR session or not; the end of the session says so, and a push notification celebrates it at 19:00;
- Force sets of sessions saved before this change are offered once, to add or ignore;
- the session view marks the set that is the athlete's current PR;
- chosen lifts that interfere are warned about as soon as they are chosen, naming them; nothing reorders or removes a lift;
- a lift with no record gets an estimate from the athlete's other lifts, labelled as such; with nothing to estimate from, the session searches for a first record;
- in a run, a Force set can be marked failed.

What Chalker has: a plan is a session with `is_planned` (ADR 0029), and **a plan can already hold a Force part**: its score is derived and its cap is required (ADR 0017). A run steps through Force sets and their warm-up flags (ADR 0032). The 1RM, recorded or estimated, is `OneRepMaxes.Of` (ADR 0020); the PR is `PrRules.CurrentPr`. Reminders are sent by a hosted service (ADR 0031).

## Decision

### The PR session

**A PR session is an ordinary plan with one Force part per chosen lift.** It is edited, moved, run, validated and reminded as ADR 0029, 0031 and 0032 say. `planned_skills` stays empty.

- From the PR board, « Prévoir une séance PR » opens a picker of the seeded lifts: tiles with their pictogram, one group per family, wrapping in rows, each showing the PR, an estimate or « Aucun PR ». A search field filters every group by name or keyword, accents ignored; it is written by the first-party script, so without script there is none.
- The athlete chooses **1 to 3 lifts**, and for each the rep count to attempt: 1, 3 or 5, with the load to beat under it. A lift with `drop` in the seed (the Olympic lifts and the jerks) is attempted at 1 only. At three, the other tiles cannot be ticked (`data-max-picks`, as the Renfo picker).
- The chosen lifts travel in the address of the plan page, in the order chosen: `?lift=<movement id>:<reps>`, repeated. The proposal fills the ordinary session form, which the athlete changes freely before saving.
- **Each Force part has its warm-up sets flagged `is_warmup`** (ADR 0028), even when `Chalker__Features__Warmup` is off (then without the flag).
- **The cap** of a part is 20 minutes for a 1RM or a `drop` lift, 15 for a 3RM or 5RM. The athlete can change it.

**The plan page draws each lift as a chart**, rendered by the server as SVG (no script, no library): its pictogram, then the loads over time, a point per set (hollow for a warm-up, yellow for the target), spaced by the rests; the current PR or the estimate as a dashed line in the PR colour; the effort zones of ADR 0021 for the reps attempted as faint bands behind. The legend sits under the chart. The sets are folded under it as the tiles of the session view, with their effort pills, the rests as tiles too. The gain on the PR is a green chip with an upward triangle.

### The suggestion

**`PrAttempts` in the domain computes the sets of one lift and is never stored**, from the athlete's records on the plan's date. Loads are **rounded to 2.5 kg** (the smallest plate is 1.25 kg, `BarbellPlates`), never under the 20 kg bar.

1. **A record at that rep count**, R: target T = R × 1.025, at least R + 2.5 kg. The ramp and attempts of `pr-attempts.md`: for a 1RM 5 @ 50 %, 3 @ 70 %, 1 @ 85 % of R, then 92 %, 97 % and 100 % of T; for a 3RM or 5RM 5 @ 50 %, 3 @ 70 %, 2 @ 85 % of R, then 95 % and 100 % of T; for a `drop` lift 3 @ 50 %, 2 @ 70 %, 1 @ 80 %, 1 @ 88 % of R, then 94 %, 97 % and 100 % of T. Rests: 3 minutes between attempts at 1 rep, 4 at 3 or 5, 2 for a `drop` lift, 1 min 30 in the warm-up.
2. **An estimate E** (below): an open ramp with no fixed target: 3 @ 50 %, 2 @ 70 %, 1 @ 80 % of E, then sets of the chosen reps at 88 %, 94 % and 100 % of E, then two more at 102.5 % and 105 %, to do only while the bar moves easily. Rests 2 minutes.
3. **Nothing to estimate from**: the first-PR search (below).

**The estimate E** follows `lift-links.md`:

- the athlete's own record of the lift at another rep count, converted as ADR 0020 does (3RM × 1.1, 5RM × 7/6, then back to the rep count chosen);
- else **one link** from another lift: the family ratios of the seed (ADR 0020 rule 3, with **Hang clean 0.90** in place of 0.95), and the links across families of `lift-links.md`, at the low end of their range: Clean from Front squat × 0.80 or Back squat × 0.68; Snatch from Clean and jerk × 0.78 or Clean × 0.76; Overhead squat from Snatch × 1.05; Thruster from Clean and jerk × 0.90; Deadlift from Back squat × 1.15; Back squat from Deadlift ÷ 1.15; Strict press from Push press ÷ 1.30 or Bench press × 0.65.
- Links run only in the direction listed: a technique-limited lift (clean, snatch, jerk) never estimates a strength lift, and the Hip thrust estimates nothing.
- **Never two links in a row** ("a converted value is never converted again", ADR 0020).
- Among several sources: the smallest error class of `lift-links.md`, then the most recent record, then the lower estimate.
- **No estimate at all** for Sots press, Muscle clean, Hang power snatch and Hip thrust, whose links have no evidence: they go to the first-PR search.
- E is rounded **down** to 2.5 kg, and always shown as « Estimation », with the lift it comes from.

**The first-PR search** (`lift-links.md`):

- **A strength lift** is attempted as a 3RM: the empty bar for 10 reps, then sets of 3. After each set the athlete says how many reps they had left (0, 1, 2, 3, 4, 5 or more). The next load adds, for 5 or more, 3 to 4, and 2 left: 10, 5 and 2.5 kg on a lower-body lift; 5, 2.5 and 2.5 kg on an upper-body lift. Rest 2 minutes, 3 once 3 or fewer were left. It stops at 0 or 1 left, at a failed set, or when the athlete stops; the heaviest completed set of 3 becomes a record, as any automatic PR.
- **A `drop` lift** is attempted as a 1RM by singles from the empty bar, adding 10, then 5, then 2.5 kg, and stops at the first miss or technique fault. Reps in reserve mean nothing on these lifts.
- The plan holds only the first set; the run computes each next load (#571). The part says what it is by **`session_parts.first_pr_search`**, set by the plan page. The answer of each set is kept in **`strength_sets.reps_in_reserve`**.

### Interference

**`LiftInterference` in the domain gives, for two lifts, a level and a reason**, from `lift-interference.md`. Each seeded lift has a **movement pattern** (new seed field `pattern`: `squat`, `hinge`, `clean`, `snatch`, `overhead-press`, `jerk`, `horizontal-press`) and may **contain** others (new seed field `contains`: Thruster an overhead press; Clean, Squat clean and Hang clean a squat; Clean and jerk a squat and a jerk; Snatch a squat).

- **Strong**: the same pattern, or one lift contains the other's pattern (two contained patterns are never compared). Shown « Gêne … ».
- **Moderate**: squat with hinge, clean or snatch; hinge with clean or snatch; clean with snatch; overhead press with jerk or horizontal press. Shown « Peut gêner … ».
- **Explicit pairs**, in the seed field `interferesWith` with a level: Push press with Push jerk and Split jerk (strong), Sots press with Overhead squat and Snatch (moderate).
- Everything else interferes with nothing. A lift an athlete added has no pattern until the seed completes it (ADR 0040).

The catalogue refuses an unknown pattern, an unknown name in `interferesWith`, a movement that is not a lift, the lift itself and a name twice; such a seed stops the application and `migrate`.

**The warning is shown as soon as a lift is chosen**: the server writes, on each tile, the lifts it interferes with by level, and the first-party script writes « Gêne Back squat » or « Peut gêner Deadlift » under the tiles that would interfere, and the reasons under the chosen lifts. The plan page repeats it for the chosen pairs, with advice: a strong pair is better on different days; with a moderate one, start with the more technical lift. Without script, the plan page alone warns. The reasons are full sentences from the resource file (« les deux font travailler les hanches et le bas du dos »). Nothing blocks the choice or changes the order.

### Automatic PRs

**When a done session is saved** (the form, a validated plan, the end of a run, the outbox of ADR 0025), for each lift and rep count of 1, 3 or 5, the heaviest Force set that is not a warm-up and not failed, strictly heavier than the athlete's PR for that lift and rep count among the records performed on or before the session's date, **becomes a rep-max record**, in the same transaction:

- performed on the session's date, with no note, through `RepMaxInput`;
- **linked to the session** by `rep_max_records.session_id`;
- movement lines of a WOD or a Renfo never count: only Force parts.

**Saving a session again keeps its records in step**: a linked record is deleted when no Force set of the session, done and not failed, has its lift and reps with at least its load any more; the records are then computed again. Deleting the session deletes its linked records (`on delete cascade`). A wrong record is deleted from the lift page, as any record.

**The athlete is told**: the page after the save (the end of the run, or the session after the form) lists the PRs recorded, with the gain chip. Saved offline, it says they will be recorded when the session is sent; the outbox's notice of ADR 0032 then names them.

**Sessions saved before this change** are never recorded by themselves. **`PrOffers.Of` in the domain** derives, from a done session and the records, its Force sets that would have been recorded, have no record yet and are not declined. On the PR board, a line « N PR trouvés dans tes anciennes séances » opens `/records/offers`: newest session first, each with « Ajouter » and « Ignorer », and « Ajouter les N » at the top. « Ajouter » creates the record as above, linked; « Ignorer » sets **`strength_sets.pr_declined`**. Since a session saved after this change records its sets itself, the list only ever holds sessions not saved since; the line goes once it is empty.

### The notification of 19:00

**The reminders' hosted service (ADR 0031) sends one notification per athlete and per day of new automatic PRs**, due from 19:00 in the athlete's time zone (ADR 0043) until midnight; a PR recorded later that evening is sent at the next tick, none the next day. A fixed title, « Nouveau PR ! », then the day's PRs (lift, load, rep count), then one sentence drawn at random among twelve in the resource file (`PR.Notice.Body.1` to `12`), as the reminders do. A tap opens the PR board.

Each record is marked **`rep_max_records.notified_at`** by one conditional update before sending, so two pods never send it twice. A record typed by hand or added from « PR trouvés » is created already marked: only automatic PRs are celebrated. Nothing is sent without push keys or subscriptions.

### Failed sets

**In the run of any Force part, each set offers « Échec » beside « Fait »** (#570). A failed set is saved with its load and planned reps, flagged **`strength_sets.failed`**, and shown « Échec » in the session. It never becomes a record and has no effort pill; it counts in the muscle load as a set done, since the effort was made. After a failed attempt in a PR session, the run says what to do: retry the load once, or lower it by 2.5 to 5 %.

### The PR mark in the session view

**A Force set is marked « PR » when it is the athlete's current PR**: a record linked to the session has the set's lift, reps and load, and that record is `PrRules.CurrentPr` of its lift and rep count today. One set per lift and rep count is marked, the first in position order. The mark is derived on each view: it leaves when a later record beats it, and when the record is deleted.

### What changes in the data

- `rep_max_records.session_id` uuid null, references `sessions(id)`, on delete cascade; same athlete (ADR 0005). Index on (`session_id`).
- `rep_max_records.notified_at` timestamptz null.
- `strength_sets.pr_declined` boolean not null, false by default.
- `strength_sets.failed` boolean not null, false by default.
- `strength_sets.reps_in_reserve` smallint null, 0 to 5 (5 meaning 5 or more).
- `session_parts.first_pr_search` boolean not null, false by default; only on a Force part.
- `seed/movements.json`: `pattern` and optional `contains` on lifts; optional `interferesWith` as `{ "lift": name, "level": "strong" | "moderate" }`; Hang clean `maxRatio` 0.90.

Each issue adds the columns it uses in its own migration, with their defaults; no data is moved.

## Alternatives considered

- **The athlete confirms each new PR**: the first version of this ADR. The owner preferred the record to be made at once; a wrong one is deleted like any record.
- **Interference by a shared principal muscle**: the glutes are principal in nearly every lower-body lift and every clean, so almost every pair was flagged. The research found no definition of interference between two lifts; the order studies point to the movement.
- **Chaining two links** for an estimate: errors add, and the overestimate for recreational athletes compounds (`lift-links.md`). An estimate rests on one link or none.
- **Storing the target and the rests**: the plan stores sets; the chart computes the rest of the picture.
- **A chart library or script for the chart**: the CSP and ADR 0002 rule them out; an SVG written by the server is enough for a dozen points.

## Consequences

- #545 builds the automatic record, the link, `PrOffers`, « PR trouvés », the PR mark and their columns; #567 the notification and `notified_at`; #546 the picker, its search, `LiftInterference` and the seed fields; #547 `PrAttempts`, the estimates and the chart; #570 the failed sets; #571 the first-PR search, `first_pr_search` and `reps_in_reserve`.
- `features.md` loses "A session set never creates a record"; `data-model.md` gains the columns and the seed fields; `pr-attempts.md` keeps its interference section as history, pointing to `lift-interference.md`.
- A set entered by mistake becomes a record. Deleting it from the lift page does not stop a later save of the same session from recording it again if the set is left unchanged: the athlete corrects the set.
- The interference levels are an ordering by similarity of movement, not a measured loss; the warning keeps saying « peut ».
