# 0053. « Libre » is the session form shown one step at a time; a part gains rounds by block, a buy-in, durations, a % of 1RM and a rest

- Status: accepted by the owner on 2026-12-19, with the four points at its end; amended the same day by the owner, on the mockup (#740): the date and the scores are one step; amended by [0054](0054-correct-a-session-step-by-step.md) on 2026-12-20 (the steps correct a session too, and hold more than « Libre » makes); amended by [0056](0056-proposed-sessions-on-the-summary.md) on 2026-12-20 (the proposed sessions open in the steps too)
- Date: 2026-12-19
- Issues: #739, for #740 to #750 (epic #738)
- Amends: [0006](0006-session-parts-in-one-table.md) (a seventh type of part; the score of a capped For Time), [0015](0015-structured-movement-lines.md) and [0019](0019-sets-on-movement-lines.md) (what a line says), [0017](0017-force-part-several-lifts-and-a-cap.md) (a prescribed % on a set), [0032](0032-run-a-planned-session.md) (a rest the athlete planned), [0047](0047-benchmarks.md) (comparing capped attempts, and AMRAPs scored in reps) and [0052](0052-one-new-session-button.md) (what « Libre » opens)
- Builds on: [0025](0025-offline-mode.md) (the form is edited in the browser; draft and outbox)

## Context

« Libre » opens one long form, which an athlete scrolls on a phone. The owner asked on 2026-12-19 for a succession of short pages, like the preparation of a Renfo: the type of the first part, what that type needs, another part or not, then the score.

The pages ask for things a part cannot hold today: several blocks of rounds in a For Time or a Renfo, a duration for each movement of an EMOM, a % of 1RM on a Force set, a buy-in before an AMRAP, and a rest as a part of its own. The owner also changed what « cap+15 » means: 15 reps **missing**, where Chalker stores the reps **done**.

The owner's answers are listed in #739. Only « Libre » changes: « Renfo libre », a benchmark, a photo, « Refaire un autre jour » and the correction of a session keep today's form.

## Decision

### One document, one step shown at a time

- The flow is **one page, `/sessions/new/steps`, holding the fields of the session form**, under the same names. The script shows one step at a time. Nothing is sent before the summary, which posts to the same handler, with the same validation, as today's form.
- Each step is an entry in the browser's history, so the phone's back button goes back one step and loses nothing.
- The order: for each part, its type then its steps; another part or not; one step for the date and time and, under it, the score of each AMRAP, EMOM and For Time; the RPE; the summary. With a date to come, the scores are hidden, the RPE step is left out and the summary says « Planifier », by the rules of ADR 0052.
- A value is checked when leaving its step. The server stays the judge: a refused post opens the flow at the first step with an error.
- **Offline**, the page joins those kept on the phone. The draft and the outbox are those of ADR 0025. The flow's draft has its own key, so that it never opens in today's form, nor the reverse.
- **Without script**, the page says that the steps need it and links to `/sessions/new`. Today's form stays there.
- « Libre » leads to the flow only with the last story (#748). Until then only its address opens it.

### What a part gains

Every column is new and nullable, or has a default. Saved sessions are not rewritten, except capped scores (below).

| Need | Stored as |
| --- | --- |
| Blocks of rounds (For Time, Renfo) | `session_parts.block_rounds`, `smallint[]`: the rounds of each block in order, each 1 to 99. `part_movements.block`, `smallint`, 0 by default: the block of the line |
| Buy-in (AMRAP) | `part_movements.is_buy_in`, boolean, false by default |
| Duration of a movement (EMOM) | `part_movements.interval_seconds`, `smallint`, 10 to 600 |
| Prescribed % (Force) | `strength_sets.prescribed_percent`, `smallint`, 1 to 150 |
| Rest between parts | type `rest` with `session_parts.rest_seconds`, 5 to 1800 (0:05 to 30:00), as a rest line |
| Reps missing at the cap (For Time) | `session_parts.reps_missing`, integer, 1 or more |

- **Blocks.** `block_rounds` null means a part as today. The domain gives every reader one view, `SessionPart.Blocks()`: for an older Renfo, one block of `times` rounds; for an older For Time, one block of one round. A part with `block_rounds` has `times` = 1. The limit of 15 lines is for the whole part.
- **Buy-in.** Its lines come first. They are done once and are left out of the rounds, the reps of a round and the tiles of the last round.
- **Max reps** needs no column: it is the single movement of an AMRAP's rounds when it has no reps and no quantity that counts.
- **EMOM.** The total is typed in whole minutes and stored as intervals of 60 s, so every reader of the total is unchanged. The movements follow one another and start again until the total is reached, even in the middle of a turn; the total is at least one turn. Movements shorter than a minute must fill whole minutes with their neighbours: 30 + 30, or 20 + 40. The durations are shown when one of them is not a minute. In the muscle map the movements still share the time equally.
- **% of 1RM.** The 1RM is the one the form already shows beside a lift (ADR 0020): recorded, or estimated and marked « ≈ ». The load is worked out when the set is entered, rounded to 2.5 kg, can be corrected, and is what is stored, judged and recorded as a PR. The % stays as prescribed. A later PR does not change the load of a saved plan. Without a 1RM the athlete types the load.
- **Rest.** It has no text, no movements, no score, is always done once and counts nothing. A session needs at least one part that is not a rest. In a run it is a timer, and takes the place of the rest the run adds between two parts (#320).

### The scores

- **AMRAP, two units.** Rounds + reps, or a number of reps. A number of reps is stored as today's « 87 reps »: `rounds` 0 and `extra_reps` 87. The unfinished round is typed movement by movement (`last_round_reps`) or as one total (`last_round_reps` null), which must be less than a round when the reps of a round are known. Editing keeps a total as a total: it is no longer spread over the tiles.
- **Comparing AMRAPs.** When one of two attempts has 0 rounds and the reps of a round are known, they are ordered by total reps. Otherwise 130 reps would lose to 1 round.
- **EMOM.** One number, reps and calories added. Planned reps are not asked, so nothing fills it in.
- **For Time, capped: the reps missing**, for every For Time, benchmarks included. A capped score has exactly one of `reps_missing` and `reps_at_cap`; new ones have `reps_missing`.

### From reps done to reps missing

- **Two columns, and two form fields.** `reps_at_cap` and `RepsAtCap` keep their meaning, reps done. `reps_missing` and `RepsMissing` are new. A draft or an entry queued on a phone before the change still posts `RepsAtCap`, so it cannot be read the wrong way.
- **Saved scores** are converted by the migration when the total of the WOD is known: every line counts reps or calories, the part has no text unless it is a benchmark, and the total is greater than the reps done. A WOD with a run or a row in metres is left alone, because nobody can tell whether the metres were counted.
- **The others keep `reps_at_cap`**, shown as « reps faites ». Today's form, when it corrects one, shows that field.
- **Comparing two capped attempts**: fewer reps missing is better. Between a score in reps missing and one in reps done there is no order and no figure.
- The photo reading is asked for the reps missing.

### Today's form must not lose any of it

Correcting a session, and « Refaire un autre jour », open today's form on parts made by the flow. Saving replaces the parts (ADR 0006), so a field the form does not know would be erased. **Each story that adds a column also makes today's form show and keep it, on the parts that have it.** The form does not offer to create a block, a buy-in, durations or a rest on other parts.

## Alternatives considered

- **One server page per step**, the choices in the address, as the preparation of a Renfo does. That holds two or three choices, not ten parts with their movements, and the phone keeps one copy of a page whatever its query string, so it would not work offline.
- **A draft session saved on the server at each step.** It needs the network, and a half-typed session would have to be hidden everywhere sessions are read.
- **A `part_blocks` table.** Cleaner, but a third level to load, save and replace for one number per block.
- **Rounds written as one set per round on each line**, as the benchmarks do. It needs no column, but it caps at 20 rounds, and cannot say that a block of 3 rounds comes before one of 2.
- **The rest as a field of the part before it.** The owner asked for it among the types, at its own place in the list.
- **Reusing `reps_at_cap` with the new meaning.** One column fewer, but scores that cannot be converted, and entries still waiting on a phone, would silently say the opposite.

## Consequences

- The flow and today's form share their fields, validation and templates, but are two ways to show them. A later change to a part is checked in both.
- Migrations only add columns and change checks, one per story. **Rolling back** an image past them: the previous release ignores the new columns, showing a part without its blocks or buy-in, and a capped score in reps missing as « Cap + 0 rep ». It cannot read a part of type `rest`, so those are deleted first: `delete from session_parts where type = 'rest'`.
- Converted scores cannot be told from new ones. The reps done can be worked out again from the total, and the daily dump (ADR 0012) holds the figures from before.
- Tests: the domain for the blocks, the EMOM durations, the comparisons and the conversion; PostgreSQL for the migration of the scores; the browser for the steps, the back button, the draft and a session saved offline.
- Each story brings `data-model.md` and `features.md` in step.
- M24 (#627) adds a load to bodyweight movements in today's form. Whichever ships second brings it to the other.

## Confirmed by the owner at acceptance

The answers of #739 did not settle these.

1. A % uses an estimated 1RM too, marked « ≈ », not only a recorded one.
2. A load worked out from a % is rounded to 2.5 kg.
3. Old capped scores of WODs with metres (Helen, Nancy, Jackie, Murph) are not converted: they stay in « reps faites » and no longer compare with new capped ones.
4. A rest lasts 0:05 to 30:00.
