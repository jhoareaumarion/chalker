# 0035. Each skill of a proposed Renfo has a type, which sets the prescription of its movements

- Status: accepted by the owner on 2026-12-15; the decisions were confirmed on 2026-12-14, with no change; the reps of a movement without a load are amended by [0073](0073-reps-of-a-movement-without-a-load.md), for the app only; the steps of a barbell and the reps filled in are amended by [0075](0075-progression-of-a-renfo.md), for the app only
- Date: 2026-12-14
- Issues: #348 (epic), #349 to #361
- Extends: [0029](0029-planned-sessions-and-proposed-renfo.md) and [0034](0034-training-places.md). Supersedes the limit of four movements a skill of [0026](0026-movements-that-support-a-skill.md), and the single prescription of [0029](0029-planned-sessions-and-proposed-renfo.md) (4 times, 12 reps, 65 %, 1:30 for every movement).

## Context

A proposed Renfo gives every movement 4 sets of 12 to 15 reps at 65 % of the 1RM, whatever the skill and the athlete's progress on it. The [review of the proposed Renfo](../../reference/renfo-review.md) found that this suits neither a skill limited by maximal strength nor one the athlete starts to do, and that a proposal often holds two variants of one gesture. The owner decided the answer on 2026-12-14; the research and the reasons are in that page, section "Types of Renfo". This ADR records the decisions and how the code carries them.

Words: a **type** belongs to a chosen skill; a **prescription** is what a movement is proposed with (sets, reps or time, share of the 1RM, rest). "Strength" here is a type and a prescription, not the Strength part of a session: every part of a proposed Renfo stays a Renfo part.

## Decision

### A type on each chosen skill

Each chosen skill has one of three types: **base**, **strength**, **transfer** (`RenfoType`). Chalker proposes it from the athlete's progress, and the athlete can change it, skill by skill.

| Progress on the skill | Proposed type |
| --- | --- |
| Single-under, Double-under, Triple-under, whatever the progress | base, until a power type exists |
| Available (no rep done) | strength when the skill can take it, else base |
| First rep done, or in progress | transfer (#361), except for a skill of the cardio skillset: strength when the goal is 5 or fewer (in its own unit) and the skill can take it, else base |
| Achieved | base |

- A skill **can take strength** when at least one movement of its `supportedBy` can take the strength prescription for this athlete (below). When none can, strength cannot be chosen for it, and the page names the lift whose PR would open it: the reference lift of the first unmarked movement of its list.
- The three rope skills are a constant of `RenfoPlanner`, not a mark in the seed: the exception ends with a power type.
- The rule is one pure function of the domain; the proposed type is never stored.

### Three prescriptions

One record in the domain, `Prescription`, replaces the constants `Rounds`, `RestSeconds`, `Reps`, `MaxReps` and `LoadShare` of `RenfoPlanner`. It has three values:

| Prescription | Sets | Reps prefilled | Target | Share of the 1RM | Rest | In a superset |
| --- | --- | --- | --- | --- | --- | --- |
| Base | 4 | 12 | 12 to 15 | 65 % | 1 min 30 | yes |
| Strength | 5 | 5 | 3 to 6 | 85 % | 2 min 30 | yes |
| Power | 5 | 3 | 3 | 65 % | 2 min | never |

- A held movement in base keeps its time in place of the reps: 30 s prefilled, target 30 to 45 s, as today.
- Loads are rounded as today: a barbell to the nearest 5 kg, a bell to the closest standard one.
- To estimate the length of the session, a set of base lasts 45 s as today and a set of strength or power 30 s. The session still fits in an hour with the warm-up, each part counted with its own sets and rest.

### Two marks on movements, and the prescription of a movement

`seed/movements.json` gets two optional marks, `"isolation": true` and `"power": true`, never both on one movement; the catalogue refuses both together.

- Isolation: Bicep curl, Wrist curl, DB Pullover, DB Prone overhead raise, Overhead shrug, Standing calf raise, KB Bottom-up press.
- Power: Hang power clean, Hang power snatch, Push jerk.

A movement **works for a type**: strength when a chosen skill in strength or in transfer lists it, else base. Its prescription follows from the movement and that type, the first rule that applies:

1. A power movement takes the power prescription, whatever the type. Without a 1RM it has no load, and keeps its sets and reps.
2. A held movement (`RenfoPlanner.IsHeld`) and an isolation movement take base.
3. A movement that works for strength takes strength when it **can take it**: a load can be worked out from a 1RM (its own for a lift, else that of its reference lift in `BarbellReferences` or `BellReferences`), and for a dumbbell or kettlebell movement 85 % of its estimated 1RM is not over the heaviest standard bell.
4. Any other movement takes base.

So that the planner can apply rule 3, the page gives it the athlete's 1RM by lift, recorded or estimated. The planner stays pure: it already owns the reference tables and the rounding.

### Families of variants: `variantOf`

Movements that are variants of one gesture form a family, and a proposal holds at most one movement of a family.

- In `seed/movements.json` a movement names its gesture: `"variantOf": "row"` (`SeedMovement.VariantOf`). The name is not `family`, which a lift already has for its 1RM ratios (Overhead squat and Thruster are of the lift family `squat` and not variants of the squat here), nor `group`, which sorts the movement picker; and the families of skills become skillsets (#350). `variantOf` says what the field is: the gesture the movement is a variant of.
- A movement without `variantOf` is alone. The catalogue refuses a key that is not in kebab case or that a single movement carries. There is no list of gestures elsewhere, and the interface never shows the key.
- The families: `row` (Barbell row, Pendlay row, DB Row, KB Row), `horizontal-press` (Bench press, DB Bench press, Incline bench press), `overhead-press` (Strict press, DB Strict press, KB Strict press), `squat` (Back squat, Front squat, DB Goblet squat, KB Goblet squat, DB Cyclist goblet squat), `single-leg-squat` (DB Bulgarian split squat, Front rack lunge, DB Step-down). Pendlay row and DB Cyclist goblet squat come with #352.
- **Which variant.** Before movements are chosen, the list of each skill keeps one variant a family, at the place of the first of them in the list: for a skill in base, that first one; for a skill in strength or transfer, the first that can take the strength prescription, else the first.
- When two chosen skills keep different variants of one family, the proposal holds one: that of a skill in strength before that of a skill in base, else that of the first skill. The other skill counts as having that movement.
- `SkillCatalogue.MaxSupports` is removed: a skill lists as many movements as the owner signs off, in order of priority. Nothing else depends on it: a proposal still holds at most 6 movements, which bounds the search of the planner.
- The die first offers the other variants of the family of the movement it replaces, then draws as today, never a movement whose family is already in the session.

### Shared movements, order of parts, supersets

- A movement that supports two chosen skills of different types is proposed once, with the strength prescription (it works for strength, above).
- A proposal has a prescription on each part: `RenfoProposal.Blocks` holds the movements of a part and their `Prescription`. A superset pairs two movements of the same prescription, never a power movement; the rules of #321 on muscles apply within that.
- Order: the transfer part of each skill (below), then the strength parts, then the power parts, then the base parts; supersets before movements alone within each, as today.
- The rule of ADR 0034 on an area is checked with the load of the prescription the movement takes. A movement over the maximum of the area is left out, not brought back to base.

### How the types travel: in the address of the plan page

A proposal is never stored (ADR 0029), and the chosen skills already travel as `skill=<key>` in the address of the plan page, which the form posts back to. The types travel the same way.

- The plan page takes one more query parameter a skill: `type[<skill key>]=base|strength|transfer`, bound as a dictionary. For each chosen skill the type is the one asked when it is valid and can be chosen, else the proposed one. An address without types, such as the one the Renfo picker leads to, gives the proposed types: the picker does not change.
- "Changer le type de travail" leads to a page of its own, `/sessions/plan/types`, with the same query string. It is a GET form whose action is the plan page: the skills as hidden fields, one radio group a skill named `type[<key>]`. Sending it opens the plan page afresh, which makes the proposal again; nothing is saved, and no script is needed.
- The die, a movement picked by hand and saving are posts of the plan form to its own address, so each computes the types again from the query string and the athlete's progress. Nothing is kept in the form.
- A movement drawn or picked takes its prescription by the rules above. One that no chosen skill lists (the second tier of the die, a hand pick) works for the type of the movement it replaces. Alone in its part, the part takes its sets, rest and target; in a superset the die only offers movements of the prescription of the part, and a hand pick keeps the sets and rest of the part.
- **The edit of a plan knows no type.** A saved plan is an ordinary session: its parts hold the sets (`times`), the reps, the loads, the rest line and the target written in the description. The edit page has no die and proposes nothing, so it needs no type. To change a type, the athlete plans again.

### Nothing more is stored on the session

- `sessions.planned_skills` stays as it is. The types are not stored: only the plan page uses them.
- `planned_sets` keeps its columns: no migration. `LoadProgression` (#357) finds the prescription a movement was planned with from what the table already holds: power for a movement marked power; else strength when the reps planned for its working sets are 6 or fewer; else base. The targets do not overlap (3 to 6, 12 to 15), so the reps planned tell them apart, also for an athlete who changed them a little, and plans done before this ADR, all at 12 reps, read as base with no backfill.
- The step is judged against the target of that prescription: down when a set is short of the bottom, up when every planned set reached the top.
- `LoadProgression.Next` is asked for the prescription now proposed. The most recent done plan that holds the movement decides: when its prescription is another one, the load starts again from the 1RM.

### A skill can be marked as having no Renfo

A skill of `seed/skills.json` may carry `"noRenfo": true` (`Skill.NoRenfo`); Air squat does. `RenfoPlanner.Offered` leaves such a skill out and `RenfoPlanner.Choose` refuses a choice that holds it. Nothing else changes for it: it stays in the tree, is marked as achieved, and unlocks what requires it. Its skillset is offered as long as another of its skills is. It is a mark, not a rule on the movements left: Push-up, whose movements are all of one family, keeps a Renfo of one movement.

### Transfer (#359, #360, #361)

Built, with the figures and the lists of the research of #359 (signed off by the owner on 2026-12-14 and 2026-12-15).

- A skill in transfer opens the Renfo, right after the warm-up, with a part of its own: the skill itself when the athlete has done a rep of it, else its first regression. One or two movements of its `supportedBy` follow, chosen and prescribed as for a skill in strength.
- A skill of `seed/skills.json` lists its regressions in order (`regressions`), each a movement of `seed/movements.json`, checked at startup. They are apart from `supportedBy`: never drawn in place of a loaded movement, and the die on the transfer part offers the other regressions only.
- A part line holds a movement, so a skill that can have a Renfo has a movement of its name in the catalogue (`MovementCatalogue.OfSkill`, a hyphen reading as a space): 33 were added in #360.
- The practice has the prescription of its kind (`RenfoPlanner.PracticeOf`, `PracticeKind`; [Prescription of the skill practice](../../reference/skill-regressions.md#prescription-of-the-skill-practice)): half of the best amount for the skill itself, 5 sets; a negative, a short hold, an easier version or a drill otherwise. It is alone in its part, counts in the hour and in the 6 movements, and takes one of the 3 parts. The instruction of a regression is put in the note of the part (`Plan.Regression.<key>`).
- Transfer is proposed for a skill with a first rep or in progress, in place of the rule above; the athlete can choose it for any skill that has regressions. The `cardio` skillset has no transfer (owner, 2026-12-15): `transfer` in an address then gives the proposed type.
- A skill in transfer adds at most 2 loaded movements to its practice (`RenfoPlanner.MaxLoadedInTransfer`), and none without a 1RM: the practice is still proposed.
- The die on a practice offers the other regressions of its skill.

## Alternatives considered

- **Storing the types on the session** (a column beside `planned_skills`). Nothing reads them after the plan is saved, and a movement's prescription does not follow from them alone (isolation, a bell too light, a shared movement).
- **A column on `planned_sets` for the prescription or the top of the target.** Exact where the reps are inferred, but a migration for what the reps planned already tell. To add if a later type has a target that overlaps another.
- **Keeping the types in hidden fields of the plan form**, or in the server-side session. Two sources for one choice; the address already carries the skills and survives a reload.
- **One type for the whole Renfo.** Simpler, but two skills of one session are rarely at the same point; the owner chose a type a skill.
- **A list of families with their movements in one place.** Another file section to keep in step; a key on the movement is enough for five families.

## Consequences

- No migration for base and strength; transfer adds seed data only. Rolling back is deploying the previous image.
- Changing a type makes the proposal again, so what the athlete changed on it is lost; the page says so.
- A strength Renfo rests mostly on the barbell: dumbbells stop at 22.5 kg. Heavier loads also leave more movements out on the mezzanine (60 kg).
- An athlete who rewrites the reps of a plan across the limit of 6 changes how its loads are read next time. Accepted.
- With a target of exactly 3 reps, a power movement would step up each time every set is done, and its load is meant to stay light. Settled with the owner in #357: a power load does not step; it is always 65 % of the current 1RM, and without one the load lifted last, unchanged.
- Each rule is a pure function of the domain and is tested there; the plan page and the page of types get integration tests on the query string, including an invalid type and strength asked without a 1RM.
- ADR 0026 and ADR 0029 keep their text; their status line points here.
