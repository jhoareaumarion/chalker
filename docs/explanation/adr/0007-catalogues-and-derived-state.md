# 0007. Catalogues from seed files; PR status and skill states derived

- Status: accepted by the owner on 2026-12-04; "never updates" is amended by [0040](0040-seed-completes-movements-athletes-added.md) (`completed_at`); the skill figures (27, then 34 skills in 6 families, 7 available) are those of their date: [0038](0038-skill-tree-covers-rx.md) adds skills and a `cardio` family, families are called skillsets since #350, and the seed test holds the current figures
- Date: 2026-12-04
- Issues: #3, #4, #25, #27, #28, #29, #35, #36, #37, #41

## Context

Chalker ships with 20 lifts and a tree of 27 skills in 6 families, both signed off by the owner.

- Lifts can be added in the app by any athlete (#27). Redeploying must neither duplicate nor remove entries (#25).
- The skill tree changes only by pull request (epic #4). Redeploying with an updated tree must not lose achievements, and the build must fail on a cycle or an unknown prerequisite (#29).
- PR status is "derived from the records, never stored" (epic #3). Skill states (locked, available, achieved) follow from the tree and the athlete's achievements.

## Decision

**Seed files.** Two JSON files at the root of the repository, embedded in the build: `seed/lifts.json` and `seed/skills.json`. Their formats are in the [data model reference](../../reference/data-model.md#seed-files).

**Lifts live in the database.** The `migrate` step (ADR 0003) inserts each seeded name that is not already present and never updates or deletes. Uniqueness is on a normalised name (trimmed, case-insensitive), the same rule #27 applies to a lift an athlete adds. A seeded lift has no creator.

**The skill tree lives in the file, not in the database.** At startup the file is loaded into an immutable skill catalogue held in memory. There are no skill or prerequisite tables. An achievement refers to a skill by its key, a stable slug such as `ring-muscle-up`.

- Keys are permanent. A skill may be renamed (its `name` changes, its key does not).
- A skill removed from the file leaves its achievements stored but not shown.
- French family names are interface text: resources looked up by family key (ADR 0009).

**Validation of the tree.** One validator in the domain checks that keys are unique, every prerequisite exists and there is no cycle. It is run by a unit test on the committed file, which fails the pull request check and so prevents an image from being built, and again when the application and the `migrate` command start, which then refuse to run. The same test file asserts the signed-off numbers: 34 skills, 6 families, the family totals, and exactly 7 skills available to a new athlete.

**Tree layout.** Each skill's rank is the length of its longest prerequisite chain, so an easier skill is always above a harder one. Family order and the order of skills within a family come from the file. The file may carry an optional per-skill placement hint if the computed layout needs help; the validator checks hints. The page draws from these positions (ADR 0002).

**Derived, never stored:**

- *Skill state*: a pure function of the catalogue and the set of achieved keys. Achieved if marked; available if not achieved and every prerequisite is achieved (or there is none); otherwise locked.
- *PR status*: a pure function of an athlete's records for one lift and one rep count. It works with two orders of the same records:
  - *Display order*: load, heaviest first; then date, earliest first; then creation time, earliest first. This is the order of a lift's history (#36).
  - *Time order*: date, then creation time.
  - The **current PR** is the first record in display order: the heaviest, and on equal loads the one with the earlier date (#35).
  - A record is a **PR at its date** when its load is strictly greater than every record before it in time order. The current PR always is one. The others are **past PRs**. Each PR at its date has a gain: the difference with the PR at its date that precedes it in time order; the first has none.
  - On entry (#28) the message depends only on the other records' loads, whatever their dates: strictly heavier than all of them is a new PR, with a gain over the previous heaviest load; equal to the heaviest "equals the current PR"; lighter is not a PR. A backdated record that is not the heaviest is saved without a "new PR" message and appears in the history as a past PR if it was one at its date.

Both functions live in `Chalker.Domain` and are recomputed on each page view. The volumes are tiny: tens of records per lift, 27 skills.

## Alternatives considered

- **Skills and prerequisites as database tables, synchronised on deploy.** Gives a foreign key from achievements to skills, at the price of a synchronisation routine with its own failure modes (renames, removed links, order of operations) for data that only ever changes with a deployment. The file would still be the source of truth. If skills ever become editable in the app, moving to tables is a single migration.
- **Lifts in the file only.** Impossible: athletes add lifts in the app.
- **Checking the tree in an MSBuild task or source generator**, so that compilation itself fails. More machinery for the same outcome; a failing test already blocks the merge and the image.
- **Storing a PR flag on records, or a state per athlete and skill.** Every backfill, edit and delete would have to repair the stored values (#36, #40, #37). Deriving costs nothing at this size and cannot go stale.
- **A hand-drawn layout with coordinates for every skill in the file.** Predictable, but every new skill becomes a layout exercise and nothing guarantees "easier above harder". Computed ranks give the guarantee; hints cover the exceptions.

## Consequences

- Changing the tree is a pull request on `seed/skills.json`, checked by tests, live at the next deployment, with no migration.
- Nothing in the database guarantees that an achievement's skill key exists. The application accepts only keys present in the catalogue; a key that later disappears is ignored when rendering. The `migrate` step logs how many achievements refer to unknown keys.
- Removing or renaming a lift stays an operator action in the database (#27 puts it out of scope).
- The PR rules follow the owner's decision "PR must be ordered by value then date", with past PRs shown in the history. Creation time as the last tie-breaker (same load and same date, or same date in time order) is this design's addition, so that every case has one answer.
- The gain announced on entry and the gain shown in the history can differ for a backdated record that becomes the heaviest: the first compares with the previous heaviest load, the second with the PR that precedes it in time. Adding, editing or deleting a record can also change which later records are past PRs. Nothing is stored, so nothing needs repair.
- Group comparisons (epic #5) can aggregate records in SQL; the derivation function stays the definition of a PR.
- Levels within a skill (#15) extend the file format (`levels`) and the achievements table (`level`). A skill state is now locked, available, first rep, in progress or achieved, still derived; only achieved counts for prerequisites.
