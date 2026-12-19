# 0006. Session parts in one table with typed columns

- Status: accepted by the owner on 2026-12-04; the level (Rx or Scaled) is withdrawn: the owner removed the notion on 2026-12-06 and #39 is closed as not planned, so parts have no `level` or `scaling_note` column, except that a benchmark attempt is marked with its Rx, Scaled or Beginner version ([0047](0047-benchmarks.md), 2026-12-17); "the last save wins" is superseded by [0025](0025-offline-mode.md) (a conflict on `Version`); a part read from a photo is `source_kind = image` ([0041](0041-whiteboard-photo-reading.md), amended on 2026-12-15); amended by [0053](0053-wod-libre-step-by-step.md) on 2026-12-19 (a seventh part type, `rest`, and the reps missing of a capped For Time)
- Date: 2026-12-04
- Issues: #2, #26, #31, #32, #33, #38, #39, #43, #45

## Context

A session has 1 to 10 ordered parts. A part is one of five types (Free-form, AMRAP, For Time, EMOM, Strength), each with a few parameters and its own score shape. Only Strength has structured content (a lift and sets). The workout text is always kept. Creating a part from pasted text, with the original kept unchanged, is deferred by the owner (#45 to #48) but must remain possible, as must the image import (#49). Later stories will compare results over time (#9) and chart them (#10).

## Decision

**One table, `session_parts`, with a `type` column and typed, nullable columns for each type's fields.** In code it is one class hierarchy mapped to that table. Check constraints state which columns each type requires and forbids, so a row that violates a story's rules cannot exist whatever wrote it. Strength sets are rows in a child table, `strength_sets`.

The columns and constraints are in the [data model reference](../../reference/data-model.md). The choices that shape them:

- **Durations are whole seconds; loads are `numeric(5,2)` kilograms.** No floating point, no unit column.
- **The score is stored as its components** (rounds and extra reps; outcome with time or reps; all intervals or a count). The display form ("5+12", "Cap + 143 reps", "6/10 ... @ 60 kg") is produced by one function in the domain, used by the list and the detail page alike.
- **Level is nullable** (`rx`, `scaled` or none). None is what Free-form and Strength parts have, and what scored parts saved before #39 have.
- **Origin is two columns**: `source_kind` (`manual` or `text`; `image` later) and `source_text`, the pasted text exactly as received. `source_text` is written when the part is created from a confirmed proposal and is not changed by later edits of the description or fields. `description` is the athlete's editable text. Paste-and-parse is deferred (ADR 0008), so in v1 every part is `manual` and `source_text` is null. Both columns are created with the table all the same: adding the feature, or the image import (#49), then needs no change to existing rows.
- **Order is a `position` column**, rewritten for the whole session on save.
- **Editing a session replaces its parts as a whole** inside one transaction. Parts have no identity that outlives an edit and no URL of their own.
- **Deletion is real deletion**, cascading from session to parts to sets. The stories exclude a trash and an edit history.

## Alternatives considered

- **One table per part type.** Cleaner rows, but five tables to join for every list row and detail page, for types that share most of their columns.
- **A JSON document per part.** Flexible, but the rules move out of the database, and the future comparisons and charts would query inside JSON. The fields are few and well known.
- **A generic score column pair** (a number and a unit). Hides the differences that the stories are precise about (a For Time result is a time or a count at the cap; an EMOM result is a fraction and maybe a load).
- **Storing the display string.** It would have to be recomputed on every wording change and could disagree with the fields.

## Consequences

- A new part type means new columns, a migration and new check constraints. The types are few and change rarely.
- The table has many nullable columns. The check constraints, not the application alone, keep them consistent.
- Results are queryable with plain SQL when #9 and #10 arrive.
- Because parts are replaced on edit, nothing may refer to a part by its identifier. If a later story needs a stable reference to a part (for example "repeat this workout", #9), this decision must be revisited then.
- Two tabs editing the same session: the last save wins. Accepted for one athlete editing their own data.
- An image source (#49) adds a value to `source_kind` and a place to keep the image if the owner wants it kept; the rest of the table is unaffected.
