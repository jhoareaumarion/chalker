# 0029. A planned session is a session with a flag; a Renfo is proposed by rules

- Status: accepted by the owner on 2026-12-15; the decisions were confirmed on 2026-12-13 (#204); at acceptance, "nothing remembers that a session came from a proposal" was brought into line with `planned_skills` and `planned_sets`; the single prescription of a proposed Renfo (4 times, 12 reps, 65 %, 1:30) is superseded by [0035](0035-types-of-renfo.md); amended by [0056](0056-proposed-sessions-on-the-summary.md) on 2026-12-20 (a proposal opens on the summary of the steps, not in the ordinary form); the choice and the dose of the warm-up are amended by [0074](0074-warm-up-of-unlocked-movements.md) for the app
- Date: 2026-12-13
- Issues: #204, #220
- Amends: in [0018](0018-session-time-of-day.md), "not in the future": a plan is dated now or later
- Amended on 2026-12-13 by the owner (#257): a plan can also come from the ordinary form, and be moved on its day.

## Context

An athlete plans a Renfo session for skills they want to improve, on today or a later date, and says afterwards what they did. Until then it has no result and must count nowhere. The proposal is built from the movements of [0026](0026-movements-that-support-a-skill.md) and the warm-up of [0028](0028-warm-up-for-strength-and-renfo.md).

## Decision

**A plan is a row of `sessions` with `is_planned` set.** It has the same parts, lines and sets as a done session. Nothing else tells them apart: a date alone cannot, since a plan of yesterday is still a plan until validated, and a session logged for today is done.

- A plan is dated today or later when saved, and has no AMRAP, For Time or EMOM part, the types that have a score.
- "Nouvelle séance", and validating a plan, make or keep a plan when the date and time are to come and no part has a score. A done session never becomes a plan.
- Saving an edit before its date keeps it a plan. Saving it on its date or after, where "Modifier" reads "Valider", makes it done, under the rules of any session.
- A plan has no muscle map and shows no score. Records are entered by hand (#28), so no plan can create one. Anything that later counts sessions filters on `is_planned`.

**The proposal is computed by rules in the domain (`RenfoPlanner`) and never stored.** It fills the ordinary session form, which the athlete changes freely before saving; the session keeps only the skills it was planned for (`sessions.planned_skills`) and, once done from a run, the sets as planned (`planned_sets`, #322).

- At most 6 movements of the chosen skills' `supportedBy`, at least one per skill, a shared one once.
- A movement done from a plan before is proposed from the load really lifted, one step up or down by the reps reached (#323, `LoadProgression`; the plan is kept in `planned_sets`, #322).
- At most 3 parts, and a muscle principal in at most 2 of them (#321, owner, 2026-12-14). Each skill keeps at least one movement even when that breaks the second limit; a superset shares a principal muscle only when nothing else fits in 3 parts.
- Supersets of two movements sharing no principal muscle, one Renfo part each, done 4 times with a 1:30 rest; a movement left alone has its own part.
- 12 reps (target 12 to 15); 30 s (target 30 to 45) for a movement whose unit is seconds, and for Farmer carry. A line takes one quantity: a carry with a load gets the load, its time being told by its part and timed by the run.
- A lift with a 1RM starts at 65 % of it, to the nearest 5 kg: lifts are done with a barbell, loaded with at least 2.5 kg more on each side.
- A barbell movement that is not a lift (Barbell row) takes a share of the 1RM of a lift too (`RenfoPlanner.BarbellReferences`, #318).
- A dumbbell or kettlebell movement has no 1RM of its own. It takes that of a barbell lift, times a share for one bell (`RenfoPlanner.BellReferences`), and starts at the standard dumbbell or kettlebell closest to 65 % of it, or with no load when that is more than 2 kg under the lightest. The shares are estimates, to correct with use; their sources are in [Loads of a proposed Renfo](../../reference/renfo-loads.md).
- At most one hour with the warm-up, estimated at 45 s a set, the rest, the athlete's rest between parts before each (2 minutes by default, #332) and 10 minutes of warm-up. Movements no skill depends on are dropped until it fits.
- A movement can be drawn again at random (#252): from the chosen skills' `supportedBy` not yet in the session, else from any skill's that share a principal muscle, so that cardio and warm-up movements are never drawn. A movement changed on the proposal, drawn or picked, gets the reps and load proposed for it.
- The warm-up is one Renfo part flagged as warm-up: a general movement for 4 minutes, then about a minute a set of the movements `WarmupMovements` chooses. It is not proposed when the warm-up feature is off.

## Alternatives considered

- **A separate table of plans.** It would duplicate the parts, lines and their pages, and validating would copy rows.
- **A plan is a session dated after today.** It would be done by itself on its date, whether or not the athlete trained.
- **A plan with score fields left empty.** The scored types require their score in the database; a planned Renfo has none.

## Consequences

- A WOD cannot be planned. Planning one would need its score columns to be optional.
- A plan whose date has passed stays one until validated or deleted.
