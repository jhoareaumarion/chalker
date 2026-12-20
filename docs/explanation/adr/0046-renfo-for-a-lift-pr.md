# 0046. A Renfo for a lift PR holds the lift as a Force part, then the movements that support it

- Status: accepted by the owner on 2026-12-16; the rule « a lift needs a 1RM » is amended by the owner on 2026-12-18 (#681): a lift without one starts from an estimate or a beginner's base; amended by [0056](0056-proposed-sessions-on-the-summary.md) on 2026-12-20 (the Renfo opens on the summary of the steps, and the chart of a lift follows its sets)
- Date: 2026-12-16
- Issues: #526, for #527, #528, #529 and #530 (epic #524); research #525
- Extends: [0029](0029-planned-sessions-and-proposed-renfo.md) and [0035](0035-types-of-renfo.md); reuses `LiftInterference` and the Force parts of a plan from [0045](0045-pr-session-and-pr-offers.md)

## Context

An athlete wants Chalker to propose a Renfo to raise the PR of a lift, as it does for a skill (#524). The research of #525, [Movements that support each lift](../../reference/lift-supports.md), lists the supports of each lift, the lifts worth a Renfo of their own, and a dose. It is not signed off yet: this ADR rests on it as proposed, and follows it where the owner signs off something else.

What the research says, and what decides the design:

- **The lift must be trained.** Strength gains are specific to the task; single-joint work alone did not raise a bench 1RM, and added to multi-joint work it gave trained men no more 1RM ([R3] [R7] to [R10] of the research). So a Renfo of accessories alone would not do what the athlete asks.
- **A dose for the lift**, heavy and first: 80 % of the 1RM or more, 1 to 5 reps, short of failure, 3 minutes of rest, never in a superset ([R1] to [R3], [R5], [R6], [R11]).
- **Base and Strength fit the supports**: Strength for multi-joint ones, Base for single-joint and weak-point ones, Power for power movements. These are the rules of ADR 0035 for a movement that "works for strength".
- **A lift done later in a session does worse when it shares muscles** with the one before; not when it does not ([pr-attempts](../../reference/pr-attempts.md), sources 19 to 24). Those studies measured rep work to failure, which is the work of a Renfo, not of a PR attempt.
- **No variant beats the lift itself** for its 1RM; pause and tempo variants rest on coaching only ([R12] to [R17]).

ADR 0045 already makes a plan of Force parts from a picker of lifts on the PR board, and names the lifts that interfere.

## Decision

### The supports of a lift are in the seed, as for a skill

- A lift of `seed/movements.json` may carry `supportedBy`, the same list as a skill's in `seed/skills.json` (ADR 0026): movement, level (`principal`, `secondary`, `support`) and evidence, in order of priority. Read into `SeedMovement.SupportedBy` with the type `SkillSupport` already has (renamed `Support` if the code reads better).
- The catalogue refuses an unknown movement, the lift itself, a name twice, and `supportedBy` on a movement that is not a lift; such a seed stops the application and `migrate`.
- **A lift is offered for a Renfo when it has a `supportedBy`.** The lifts the research leaves out (Overhead squat, Thruster, Hip thrust, Romanian deadlift, Sots press, Muscle clean, the hang variants) get none and are not offered. They stay supports of other lifts.
- A lift that gains less because technique limits it more than strength (Clean, Squat clean, Snatch, Clean and jerk, Push jerk, Split jerk) carries `"techniqueLimited": true`. The picker and the plan page say so in one sentence: the Renfo builds strength; the lift is practised in barbell sessions. Nothing else changes for it.
- The research's `variantOf` keys are adopted: `clean` on the lifts of the clean family and `snatch` on those of the snatch family, `clean-pull` and `snatch-pull` on the pulls, one key for Overhead squat and Snatch balance (`overhead-squat`), `hinge` for Romanian deadlift and DB Single-leg Romanian deadlift, `hip-thrust` for Hip thrust and Glute bridge. #527 writes them with the lists.

### One or two lifts, with a warning when they interfere

- From the PR board, "Prévoir un renfo" opens a picker of the athlete's lifts that are offered. The athlete chooses **one or two lifts**. Two lifts are best an upper-body one and a lower-body one.
- **Two lifts that interfere** by `LiftInterference` (ADR 0045) are warned about on the plan page, naming both, and the athlete is **advised to remove the second**: the measures of interference are of rep work to failure, which a Renfo is, so the second lift is done tired. Nothing is refused or reordered, as in ADR 0045 (owner, 2026-12-16). The plan page offers a link that opens the proposal again with the first lift only.
- **A lift needs a 1RM** for its loads, and every lift offered has one (amended on 2026-12-18, below). Until then, a lift with none recorded or estimated by `OneRepMaxes.Of` could not be chosen.
- **Skills and lifts are not chosen together**, in this milestone. "Prévoir un renfo" of the skills does not change. A skill Renfo does **not** train the PR of the lifts it lists: Strict press, a support of the handstand push-ups, gets 4 × 12 at 65 % for a skill in base, which is no dose for a 1RM; 5 × 5 at 85 % for a skill in strength or transfer, which is heavy but comes after the skill practice, may be supersetted, and may be replaced by DB Strict press, of its family. Mixing is useful when a skill and a lift share supports (Strict press and the handstand push-ups, Bench press and the dips, Back squat and the pistol): one session would hold the lift with its own dose and the skill's practice. It needs one picker and a share of the six movements and the hour between the two; it is left for a later issue.

### The 1RM of a lift without a record (amended on 2026-12-18, #681)

The 1RM of a chosen lift is the first of:

1. the athlete's own record, at 1, 3 or 5 reps;
2. the estimate from another lift that the PR session uses (`LiftEstimates`, ADR 0045, [lift-links](../../reference/lift-links.md)), which also links families;
3. a **starting base**, easy for a beginner:

| Lift | Base, Homme | Base, Femme |
| --- | --- | --- |
| Deadlift, Sumo deadlift | 50 kg | 35 kg |
| Back squat | 40 kg | 25 kg |
| Front squat, Bench press | 35 kg | 20 kg |
| Push press, Push jerk, Split jerk, Clean, Squat clean, Power clean, Clean and jerk | 30 kg | 20 kg |
| Strict press, Snatch, Power snatch | 25 kg | 17.5 kg |

- The bases are a convention approved by the owner, not research. The deadlift and Clean and jerk were only compared with the Beginner loads of Diane and Grace (ADR 0047).
- The column follows the « Homme » / « Femme » choice of the profile (#624); without a choice, the lighter one.
- The share of the 1RM is the same for all three. An estimate from another lift can be about 12 % off; its ratios are cautious and it is rounded down.
- **Only the chosen lift** uses 2 and 3. The supports keep their rule, which the skill Renfo shares: without a 1RM of their reference lift, they have no load.
- A base is never stored, shown as a PR or used elsewhere. The first record of the lift replaces it. Three reps at the planned load may convert to a 1RM under the base, so the plan invites the athlete to add weight when the sets are easy.

### The proposal

**The lift is a Force part, first.** A plan can already hold a Force part (ADR 0045): its sets are lift, reps and load, its warm-up sets are flagged (ADR 0028), its cap is required (ADR 0017). Making the lift a line of a Renfo part would need a fourth `Prescription` in a part type made for supports.

- Working sets of the **lift prescription**: 4 sets of 3 at 85 % of the 1RM, rounded to 2.5 kg and never under the athlete's bar. The target, 3 to 5 reps, and the rest, 3 minutes, are shown on the plan page beside the part, as ADR 0045 shows its rests: a Force set stores neither.
- For a lift marked `drop` (the Olympic lifts and the jerks): 5 sets of 2 at 80 %, 2 minutes of rest. The research found nothing on them; this is the coaching range of 1 to 3 reps, to be corrected with use.
- Two warm-up sets before them, flagged: 5 at 50 % and 3 at 70 %. They are proposed even when `Chalker__Features__Warmup` is off, without the flag then, as in ADR 0045.
- Cap: 20 minutes.
- **The load follows the 1RM.** It is 85 % of the 1RM on the plan's date, so it goes up when a record does, typed in or offered from a Force set (ADR 0045). `LoadProgression` does not apply to a Force part.

**The supports fill Renfo parts after it**, by the planner of ADR 0029 and 0035:

- Every chosen lift works for strength: each support takes its prescription by the rules of ADR 0035 (power, held or isolation, strength when it can take it, else base). There is **no type to choose** and no "Changer le type de travail" page.
- **The limits count the Force parts**: at most 3 parts and 6 movements, the lifts included, and an hour with the general warm-up. With one lift: one Force part and up to two Renfo parts, up to 4 supports. With two: two Force parts and one Renfo part, a superset of one support of each lift. A Force part counts its sets with 30 s each and its rest.
- **A support of the lift's `variantOf` family is never proposed with it**: the lift is the one variant of its family in the session (ADR 0035, #351). So Front squat is not proposed for Back squat, nor DB Bench press for Bench press; the next support of the list is.
- The other rules hold: one movement of a family of variants, the area of the place (ADR 0034), the die (it draws from the supports of the chosen lifts first), the progression of supports by `LoadProgression`.

### The address and what the session keeps

- The picker leads to the plan page of a Renfo, `/sessions/plan`, with one `lift=<movement id>` a chosen lift. ADR 0045 sends `lift=<id>:<reps>` to its own page; the two pages read their own parameter. An address with both `skill=` and `lift=` is refused.
- The die, a hand pick and saving post the form to its own address, as for skills: the proposal is computed again from the query string; nothing is stored until saved.
- **`sessions.planned_lifts`**, `uuid[]` not null, empty by default: the movement ids of the lifts a Renfo was proposed for, as `planned_skills` holds skill keys. It names the plan and its run ("Renfo Back squat") and gives the run its colour; the mockup of #528 chooses the colour. `planned_skills` stays empty for such a plan. Neither is shown elsewhere.

## Alternatives considered

- **Supports only, no lift**: what the issue first had in mind. The research says it would barely move the PR.
- **The lift as a line of a Renfo part**, with a fourth `Prescription`: one more case in the planner, the run and `LoadProgression`, for what a Force part already is.
- **A list of supports in a separate file**, or lifts as pseudo-skills in `skills.json`: the lift is already a movement; a skill has a goal, levels and a place in the tree that a lift has not.
- **Up to three lifts, as the PR session**: three Force parts fill the three parts and leave no support.
- **Refusing a second lift that interferes**: the research measures that it suffers, but the athlete may have reasons; a warning with the advice to remove it, as ADR 0045 warns, leaves the choice to them.
- **A type to choose per lift**: the research gives each movement its dose from what it is, not from the athlete's progress. A lift has no goal or state to propose a type from.

## Consequences

- #527 adds `supportedBy`, `techniqueLimited` and the `variantOf` keys to the seed, with the movements to add, and the catalogue rules. Pause back squat, Pause front squat and Pause overhead squat would share their lift's `variantOf`, so the planner never proposes them with it; #527 adds them only if the owner wants them for other sessions.
- #529 builds the planner and the migration of `planned_lifts`; #530 the picker, the plan page, the name and colour of the run. `data-model.md` gains the column and the two seed fields.
- A lift Renfo on the same day as a PR session of a lift that interferes is not warned about.
- The doses of the lift and of the Olympic lifts are proposals; changing them is a change of constants, with no migration.
- Nothing remembers which Force part was the lift of a Renfo: once saved, it is a Force part like any other, and can raise a PR by ADR 0045.
