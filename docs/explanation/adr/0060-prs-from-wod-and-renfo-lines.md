# 0060. A Renfo set of a lift becomes a record at its rep count; a WOD line, counted as 5 reps at most, and any set of 1 to 10 reps give an Epley estimate, offered as a PR to attempt

- Status: accepted by the owner on 2026-12-21 (#882), after answering its questions: 10 reps for Renfo and Force sets; Force sets feed rule 2; no PR to attempt without a record; 12 weeks, 2.5 kg and 3 lines kept; « PR à tenter » is a block of its own; a WOD line is split in ways Chalker does not know, so it never makes a record and counts as 5 reps at most (option A); amended on 2026-12-21 when the owner merged the mockup #872 (#894): one line per lift in « PR à tenter », « Ignorer » hides the lift, « Ignorer » on the lift page too, a line after the save for a WOD set, the board cell without « kg »; the block « PR à tenter » of the home page and the order of the PRs to attempt superseded by [0064](0064-home-page-in-three-sections.md) on 2026-12-22 (the tile « Force » of « Progression »; the largest expected gain in % first)
- Date: 2026-12-21
- Issues: #871, for #872, #873, #874 and #875 (epic #870)
- Amends: [0045](0045-pr-session-and-pr-offers.md) (« movement lines of a WOD or a Renfo never count ») and [0048](0048-home-page-of-the-day.md) (a block « PR à tenter » in the order of the page, and the retest question); uses the estimate of [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md) (Epley, as amended by #463)

## Context

Since ADR 0045, a Force set heavier than the PR becomes a record by itself. The movement lines of an AMRAP, For Time, EMOM or Renfo part never count, and `part_movement_quantities` says « a load here never creates a rep-max record ». An athlete who does 5 × 100 kg of Deadlift in a WOD has to do it again in a Force part to have it recorded.

The owner asked on 2026-12-21 (#870):

- with no 5RM, or a 5RM under 100 kg, the WOD's 5 × 100 kg becomes the 5RM;
- with a 1RM or a 3RM, Epley estimates them from the set. An estimate above the current PR shows beside it: the real value and the estimated one;
- a section of the home page lists the PRs worth attempting next, to plan or to ignore.

The owner then pointed out (2026-12-21) that **a WOD line can be paced and split**: 12 Clean and jerks of a For Time may be done as 3 × 4, 2 × 6 or singles. Chalker stores the reps of the line, never how they were split. A Renfo or Force set is one set done in one go.

What Chalker has:

- A line is stored one row per set (`part_movements`, ADR 0019), with `reps` and a `kg` quantity, `pair` for one bell in each hand (ADR 0015).
- A Renfo part is `type = 'accessory'`, and its sets may be warm-ups (ADR 0028).
- The 1RM, recorded or estimated, is `OneRepMaxes.Of`, with Epley, `load × (1 + reps / 30)` (ADR 0020, #463). The PR is `PrRules.CurrentPr`.
- The automatic record, its link to the session and « PR trouvés » are `PrOffers` (ADR 0045).
- The home page's « Mes PR » offers a lift to retest (`PrRetests`, ADR 0048, #614).

### The owner's data (production, 2026-12-21)

Two athletes, 12 done sessions since 2026-12-05. There are 24 sets of a lift with a `kg` load in WOD and Renfo lines, none with `pair` and none a warm-up: 17 in Renfo, 5 in an AMRAP and 2 in a For Time.

| Reps | Sets |
| --- | --- |
| 5 | 7 |
| 9 to 11 | 6 |
| 12 or more | 11 |

With the rules below:

- **Rule 1 would create one record.** The owner's Strict press 5RM of 30 kg, from the Renfo of 2026-12-14. The owner's own example, the AMRAP of 2026-12-18 with 5 × 100 kg of Deadlift, is a WOD line, which never makes a record; their 5RM is 110 kg anyway. The Renfo Bench press 5 × 45 kg of 2026-12-21 equals the 5RM; it is not heavier.
- **Rule 2 would list no PR to attempt.** No estimate reaches a PR + 2.5 kg. The Deadlift set gives a 1RM of 115 kg against a record of 135 kg.
- **Without the limit of 10 reps**, the Renfo set of 12 × 30 kg of Strict press of 2026-12-07 would give a 1RM of 40 kg (42.0 rounded down) against the record of 35 kg. Either Epley overestimates at 12 reps, or the 1RM of September is out of date. The two cannot be told apart, and the literature says not to use the equations there (below).

The home page will not be flooded. Most Renfo sets have too many reps to be read.

### What the literature says

The research of ADR 0045 is in [lift-links.md](../../reference/lift-links.md#prediction-from-submaximal-reps) and [pr-attempts.md](../../reference/pr-attempts.md); the numbers are the references of lift-links.md:

- A 5RM predicts the 1RM best: the bench 1RM is predicted within about 3 kg [19].
- The equations should not be used above 10 reps [19].
- The equations underestimated the deadlift 1RM by 9 to 14 % in untrained students [20].
- The reps-at-%1RM relationship varies widely between individuals [21].
- Epley is accurate enough at 3 to 5 reps. It is not validated on the Olympic lifts.

A set inside a WOD or a Renfo is rarely taken to failure, and it often comes after other movements. Both make the estimate low, not high. The split of a WOD line works the other way: 12 reps done as 3 × 4 read as 12 would make the estimate far too high. Counting a WOD line as 5 reps at most removes the large error; a line split below 5 still reads about 3 % high for sets of 4 and 13 % for singles, which the PR attempt settles.

## Decision

### The sets that count

A **set of a movement line** counts when all of the following hold:

- it is in a done session, never a plan;
- its part is an AMRAP, For Time, EMOM or Renfo (`accessory`);
- its movement is a lift (`is_lift`);
- it has `reps` and a `kg` quantity, without `pair`;
- in a Renfo, it is not a warm-up (`is_warmup`).

A buy-in set counts like any other.

**A WOD set (AMRAP, For Time, EMOM) counts as `min(reps, 5)` reps**, whatever its reps, because it may have been split (owner, 2026-12-21). **It never becomes a record**: it only feeds rule 2. A Renfo set counts its real reps, and is the only line that feeds rule 1.

A Force set keeps ADR 0045's rules (not a warm-up, not failed). Free text in a part's description never counts.

### Rule 1: a record at the same rep count

**A Renfo set of exactly 1, 3 or 5 reps becomes a record as a Force set does** (ADR 0045, « Automatic PRs »):

- per lift and rep count, the heaviest set, Force sets and lines together, strictly heavier than the PR among the records performed on or before the session's date, or with no record at that rep count;
- performed on the session's date, linked to the session by `rep_max_records.session_id`, in the transaction of the save;
- kept in step when the session is saved again, deleted with it;
- listed on the page after the save, celebrated by the notification of 19:00, and marked « PR » in the session view on the line's set.

Example: no 5RM of Deadlift, then a Renfo with a set of 5 × 100 kg of Deadlift → a 5RM of 100 kg, dated the session's day. The same 5 × 100 kg in a For Time records nothing: it is a PR to attempt if a record exists (rule 2), and the record comes from the attempt.

Each rep count is independent, as in ADR 0045: a set of 5 never becomes a 3RM or a 1RM by itself. That is rule 2's job.

**Sessions saved before this change** are never recorded by themselves. Their Renfo sets that would have been recorded join « PR trouvés » (`PrOffers.Of`) beside the Force sets, with « Ajouter » and « Ignorer ». « Ignorer » sets **`part_movements.pr_declined`**, as `strength_sets.pr_declined` does for a Force set.

### Rule 2: an estimate at the other rep counts

**`PrAttempts` is computed on each view, never stored.** It is a new domain function; ADR 0045's ramp computation keeps its own name in the code.

- **Sets read**, from the done sessions of the last **12 weeks**, in the athlete's zone (ADR 0043):
  - every WOD set that counts, as `min(reps, 5)` reps;
  - every Renfo set that counts, and every Force set that is neither a warm-up nor failed, of 1 to **10 reps**.
- **The estimate:** `e1RM = load × (1 + reps / 30)`. For n = 1, 3 and 5, `e1RM / (1 + n / 30)`, rounded **down** to 2.5 kg, as the estimate of ADR 0045.
- **A PR to attempt** is a lift and a rep count n where:
  - the athlete has a record at n;
  - the estimate is at least the current PR + **2.5 kg**.

  It holds the PR, the estimate, and the set it comes from with its session. Among several sets, the highest estimate wins, then the most recent set.
- **A `drop` lift** (Olympic lifts and jerks, ADR 0045) gets a 1RM only, and only from sets of 3 reps or fewer. Technique limits these lifts more than strength, and Epley is not validated on them.
- **A rep count without a record** gets no PR to attempt. The PR board already shows its estimate (ADR 0020, the outlined « ≈ » of ADR 0046).
- **It leaves by itself** when a record reaches the estimate, or when its set is older than 12 weeks.

Example: 1RM of Deadlift 110 kg, 3RM 100 kg. A WOD with 5 × 100 kg gives an e1RM of 116.7 kg. That makes a 1RM ≈ 115 kg and a 3RM ≈ 105 kg (106.1 rounded down), and both are PRs to attempt.

Example in a WOD: 12 × 100 kg of Deadlift in a For Time reads as 5 × 100 kg, so the same 1RM ≈ 115 kg, not 140 kg.

Rule 1 and rule 2 can come from the same Renfo set. With a 5RM of 90 kg and a 1RM of 110 kg, a Renfo set of 5 × 100 kg records a 5RM of 100 kg and offers a 1RM ≈ 115 kg.

### Beside the PR

On the PR board's tile, a PR to attempt shows **in its cell, under the PR and its date**, in the outlined « ≈ » tag of the estimates, **without « kg »** so that 112,5 fits a cell at 360 px (« kg » is still read by screen readers); the set it comes from is one line under the cells (« ≈ D’après 5 × 95 kg, For Time du 21 déc. »). The row stays one link to the lift page, so the session is not linked there.

On the lift page, the tab of each rep count with a PR to attempt shows **a card under the current PR**: « ≈ 110 kg possible en 1RM », the set it comes from linked to its session, the reminder that a WOD set counts as 5 reps at most, and two buttons, « Prévoir une séance PR » (the picker with the lift at that rep count) and « Ignorer » (that rep count only). The PR stays the heaviest record, as everywhere (vocabulary of `CLAUDE.md`). The mockup (#872) places it.

### « PR à tenter » on the home page

**A block « PR à tenter », of its own** (owner, 2026-12-21), holds the PRs to attempt. In ADR 0048's order of the page it comes **after Régularité and before Mes PR**: what to attempt next, then what was done. With no PR to attempt, the block is left out, as every block that has nothing to say (ADR 0048). It shows:

- **one line per lift** (amended, #872): a set usually raises its estimate at several rep counts at once (5 × 95 kg gives ≈ 110, ≈ 100 and ≈ 95 kg), so a line per rep count would fill the block with one lift;
- the lifts by their newest set first, at most 3, then « Voir les N » to the PR board;
- each line gives the lift with its pictogram and name, which opens the lift page, then one row per rep count to attempt, the PR, an arrow and the estimate (« 1RM  105 kg → ≈ 110 kg »), then the set it comes from (« D’après 5 × 95 kg, For Time du 21 déc. »);
- each line has two buttons, « Prévoir » and « Ignorer », side by side, the first not the primary one: the block must not outweigh « Nouvelle séance ».

**« Prévoir »** opens « Prévoir une séance PR » with the lift chosen at its **lowest rep count to attempt** (`/prs/session?lift=<id>&reps-<id>=<n>`, the address of #614); the athlete changes it there. A plan of today or later that holds a Force part of that lift at one of its rep counts to attempt shows « Prévu le mer. 23 déc. » in its place, linked to the plan.

**« Ignorer »** is a form post, so it works without script, with no confirmation. On the home page it hides **the whole lift**: it stores one row of **`pr_attempt_dismissals`** per rep count of the line (athlete, movement, reps, `estimate_kg`, `created_at`, unique on (athlete, movement, reps)). On the lift page (below) it stores the row of the rep count shown. A rep count stays hidden until a set gives a higher estimate at that lift and rep count, and the lift's line comes back with it. Ignoring again replaces the stored estimate. « Réinitialiser mon compte » deletes the rows (ADR 0005).

**While « PR à tenter » is shown, the retest question of #614 is not shown in Mes PR**; Mes PR then shows only when it has a recent PR. Both answer « which PR do I attempt next? », and a PR to attempt rests on a set, not on the age of a record. The lift picker's retest marks (#623) do not change.

Unlike the retest question, the block is shown even when a plan is dated today or PR offers wait. It is a list to choose from later, not today's task.

### After the save

**The page after the save** (the end of a run, or the session after the form) lists the records as ADR 0045 says, a Renfo set's included. When a WOD set of the session raises a PR to attempt, **one line « Nouveau PR à tenter : Back squat »** follows the records, with its rep counts as in the block and « Un WOD ne fait pas de record : ses séries ont pu être coupées. »; it opens the home page (amended, #872). It names one lift per line, and nothing when the session raised no estimate. Saved offline, the line is left out: the outbox's notice of ADR 0032 names records only.

### What changes in the data

- `part_movements.pr_declined` boolean, not null, false by default.
- `pr_attempt_dismissals`: `id` uuid primary key; `athlete_id` uuid not null, references `athletes(id)`; `movement_id` uuid not null, references `movements(id)`; `reps` smallint not null, 1, 3 or 5; `estimate_kg` numeric(5,2) not null; `created_at` timestamptz not null. Unique on (`athlete_id`, `movement_id`, `reps`).
- `features.md` and `data-model.md` say that a Renfo set's load can create a record, a WOD line's never.

Each story adds the columns it uses in its own migration, with their defaults; no data is moved.

The constants are conventions of `PrAttempts`: 10 reps, 5 reps for a WOD set, 3 reps for a `drop` lift, 12 weeks, 2.5 kg and 3 lines. Changing one needs no new ADR.

## Alternatives considered

- **Every rep count from every set, records included** (a 5 × 100 kg recorded as a 3RM of 100 kg): a 5-rep set would claim a 3RM below what it shows. ADR 0045 keeps the rep counts apart. The estimate says it better, and it says it as an estimate.
- **No rep limit, or 15**: in the owner's data, 11 of 24 sets have 12 reps or more. At 12 reps, Strict press would give 40 kg against a 1RM of 35 kg. The literature advises against the equations above 10 reps [19].
- **Storing estimates**: they change with each record and each session. Derived, they cannot drift, as `PrOffers` and `PrRetests`.
- **A list at the top of Mes PR**: the first version of this ADR, as Mes PR already holds the retest question. The owner preferred a section of its own (2026-12-21), the « Pending PRs » of their request.
- **A lower rep limit (6) for sets done in a WOD**: dropped (owner, 2026-12-21); a limit hides a set, while the cap of 5 reads it at a rep count it has likely been done at.
- **A WOD line makes a record too, at 5RM at most** (option B): the owner's first request. A split Chalker cannot see would make records that were never done in one set, to delete by hand. A record stays a fact; a WOD gives an estimate.
- **Asking the split on the line** (« en séries de … »): one more field on every WOD, left empty during a session.
- **Brzycki or the NSCA table**: a second formula beside ADR 0020's single estimate (ADR 0021 already rejected it).

## Consequences

- #873 builds rule 1: Renfo sets in the automatic record and in « PR trouvés », the « PR » mark on a Renfo set, `part_movements.pr_declined`.
- #874 builds `PrAttempts`, with the cap of WOD sets, and its display beside the PR.
- #874 also builds the card of the lift page with its « Ignorer ».
- #875 builds the block « PR à tenter », « Prévoir », « Ignorer », `pr_attempt_dismissals`, the line after the save, and hides #614's question while the block is shown. ADR 0048's order of the page gains the block.
- A set typed wrong in a Renfo now becomes a record, as a Force set already can; a WOD set never does. It is deleted from the lift page, and the athlete corrects the set (ADR 0045).
- An athlete whose PR is out of date sees nothing from sets of more than 10 reps. The retest question still covers the age of a PR.
