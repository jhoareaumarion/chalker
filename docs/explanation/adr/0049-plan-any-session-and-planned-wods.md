# 0049. « Planifier une séance » chooses the kind of session; a plan may hold a WOD, whose score is asked once its time has come

- Status: accepted by the owner on 2026-12-17, with #646 split in two: #646 (plan and validate through the form) and #650 (« Lancer »). The kind was renamed from « Renfo PR » to « Renfo haltéro » on 2026-12-18 (#680); amended by [0052](0052-one-new-session-button.md) on 2026-12-18 (« Nouvelle séance » replaces « Planifier une séance »; the date replaces the plan mode of the form)
- Date: 2026-12-17
- Issues: #643, for #644, #645, #646, #647 and #650 (epic #607)
- Amends: [0029](0029-planned-sessions-and-proposed-renfo.md) (a plan may hold a WOD), [0032](0032-run-a-planned-session.md) (a WOD step and its score at the end of the run), [0047](0047-benchmarks.md) (an attempt is a part of a done session) and [0048](0048-home-page-of-the-day.md) (the address of the retest suggestion)

## Context

An athlete plans a session from three places today: « Prévoir un renfo » of the skills, « Prévoir une séance PR » and « Prévoir un renfo » of the PR board. Each fills the session form as a plan (ADR 0029, 0045, 0046). Nothing plans a WOD: ADR 0029 forbids AMRAP, For Time and EMOM parts in a plan, because their score is required and a plan has none.

The owner decided on 2026-12-17 (#607, #643):

- « Planifier une séance » stands beside « Faire une séance » in the Aujourd'hui block of the home page (ADR 0048, amended). It opens a page to choose **WOD**, **Renfo haltéro**, **PR** or **Renfo Skill**; WOD then asks **Benchmark** or **Libre**. Both pages are laid out as the current preparation pages.
- **A WOD's score is required only for a session whose date and time have passed.** A WOD planned for later is saved without one.
- **« Lancer » on a plan holding a WOD runs it, and the end of the run asks the WOD's score.** No WOD timer in this milestone.
- It is built in M23, after M22 (benchmarks, ADR 0047).

The architect's review of #643 listed what the code makes this touch: the score checks of `session_parts` cannot see `sessions.is_planned`; `AmrapPart.Rounds`, `ExtraReps` and `ForTimePart.Outcome` are not nullable; `SessionRun` steps a WOD part with lines set by set and `SessionRun.Done` turns it into a Free-form part, losing its type; ADR 0029 switches a plan to done by its date; ADR 0047 counts every marked part as an attempt because none could be planned.

## Decision

### The two choice pages

- **`/sessions/plan/kind`**: « Quel type de séance ? », four rows in this order: WOD, Renfo haltéro, PR, Renfo Skill, each with its pictogram and one line saying what it plans. Renfo haltéro opens `/prs/renfo` (ADR 0046), PR opens `/prs/session` (ADR 0045), Renfo Skill opens `/skills/renfo` (ADR 0029). WOD opens the next page.
- **`/sessions/plan/wod`**: « Quel WOD ? », two rows: Benchmark and Libre.
- Both are pages of links, laid out as the first step of « Prévoir un renfo » (a title, an intro sentence, one tappable row per choice, a back link): they work without script and store nothing.
- « Planifier une séance » is the only way to them; the existing entries of the skills and of the PR board stay as they are.

### A plan may hold a WOD

**The score of a WOD part is required once the session's date and time are past, and not before.** "Past" compares the session's `performed_on` and `performed_at` with the current time in the athlete's zone (ADR 0043). A plan at `00:00`, the default, is past from the start of its day: as today, « Modifier » reads « Valider » on its date.

- **Saving a session dated later with a WOD part and no score makes it a plan** (`is_planned`), as a Renfo is today. `SessionError.PlanScoredType` goes; `canPlan` no longer looks at the part types.
- **A score typed for a session dated later is refused**, on the field: « Le score se saisit une fois la séance passée. » Silently dropping it would lose what the athlete typed; keeping it would make a plan with a result.
- **Saving a session whose date and time are past requires the score of every AMRAP and For Time part, and the result of an EMOM**, as the form does today. Validating a plan is such a save. A plan whose time has passed stays a plan, without a score, until it is validated or run, as a Renfo plan does (it is listed in En attente, ADR 0048).
- **The planned form hides the score fields**: the form opened in plan mode (`Planning`) offers the AMRAP, For Time and EMOM part types, with their duration, cap, intervals and movement lines, and no score.

**The database checks a score's shape, not its presence.** `ck_session_parts_amrap` and `ck_session_parts_for_time` become "every score column null, or a valid score" (`rounds` and `extra_reps` both null, or both set with `rounds + extra_reps > 0`; `outcome` and its columns null, or as today). That a past session has its score stays an application rule of `SessionInput`, because it depends on the clock, which no check can read. Copying `is_planned` onto the parts to keep a check was rejected: one more column to keep in step for a rule the clock would still break.

**In the domain the score becomes nullable on the type**: `AmrapPart.Rounds` and `ExtraReps` become `int?`, `ForTimePart.Outcome` nullable, as `EmomPart.TotalReps` already is. Every reader handles a part without a score: the score summary shows nothing (data-model "Score summary"), the score band already skips plans, the muscle load of a part without a score counts nothing (plans count nothing anyway), and the benchmark comparison reads only done sessions (below). A second constructor for planned parts was rejected: the type would still have two shapes, hidden.

### Libre

« Libre » opens **`/sessions/new?plan=1`**: the ordinary session form in plan mode, dated tomorrow at `00:00` and changeable, every part type offered, no score field. It skips the Benchmark / Personnalisée choice of #601: that choice is « Faire une séance », not planning. A date and time already past is refused in plan mode (« Une séance planifiée est à venir »): to log a done WOD, « Faire une séance ».

### Benchmark

« Benchmark » opens the benchmark catalogue of #601 with **`plan=1`**, which its pages carry along: catalogue, then version, then `/sessions/new?plan=1&benchmark=<key>&version=<version>`, the form filled with the version as ADR 0047 does, in plan mode. Saved, it is a plan whose part is marked with the benchmark version.

### Attempts are parts of done sessions

ADR 0047 said that "a part with a score is never planned, so every attempt is done". That no longer holds: **an attempt is a marked part of a done session**. The comparison, « Précédents résultats », the « modifié » mark and anything that counts attempts read done sessions only. A planned benchmark shows its benchmark and version on its card, and no comparison until it is done.

### Running a plan that holds a WOD

- **A WOD part is one step of the run**, whatever its movement lines: it shows the part's type, its duration, cap or intervals, and its lines as the session's page shows them. The athlete does the WOD with the box's clock, then taps « Terminé ». `SessionRun.Of` no longer steps a WOD part set by set.
- **The end of the run asks the score of each WOD part**, before the summary, with the fields of the form for its type: rounds and reps for an AMRAP; a time, or « Cap » and the reps done, for a For Time; the total reps for an EMOM, pre-filled as the form pre-fills it. The run's script requires them before it posts: the post is never sent without them.
- **The post carries the scores**, and `SessionRun.Finish` keeps the WOD part as it was planned, its type, prescription and lines, with the score set, in both of its paths ("done as written" and "as done"). `SessionRun.Done` no longer turns a WOD part into a Free-form part. A WOD part keeps no `planned_sets`: its prescription is the part itself.
- **The session is dated when the run started** (ADR 0032), so its time is past and its score required: the server checks the scores under the rules of the form.
- **Offline**, the post waits in the outbox (ADR 0025, 0032). Since the script checked the scores, the server refuses it only if the rules changed meanwhile; it then shows the outbox's « refusée » state, and the athlete corrects the session from there, as for any refused post.

### What else reads plans

Reminders (ADR 0031) remind a planned WOD as any plan. The muscle maps, the muscle review, the fatigue, the regularity of ADR 0048 and the PR offers skip `is_planned`, so a planned WOD counts nothing until done. The calendar shows a planned WOD by its part type, as it does a planned Renfo.

### The address of the retest suggestion (ADR 0048)

ADR 0048 wrote that the retest suggestion opens « Prévoir une séance PR » at `?lift=<id>:<reps>`. That is the address of the plan page (`/sessions/plan/pr`); the picker reads **`/prs/session?lift=<id>&reps-<id>=<reps>`**, which ticks the lift with its rep count. The suggestion (#614) uses that address.

## Alternatives considered

- **No WOD in a plan** (ADR 0029 as it was). The owner wants to plan a WOD, a benchmark first of all, the day before.
- **A planned WOD part stored as Free-form text**, turned into a typed part at validation. It would lose the benchmark mark and the lines, and make the run guess the type.
- **A WOD timer in the run.** Left out by the owner for this milestone: the box's clock times the WOD; a story of its own if wanted.
- **A required score from the plan's date only**, ignoring its time. The owner's rule is date and time; a plan at `00:00` behaves the same either way.

## Consequences

- A migration relaxes `ck_session_parts_amrap` and `ck_session_parts_for_time`. **A rollback past this release** cannot read a WOD part without a score: before rolling back, the operator deletes the plans that hold one (`delete from sessions where is_planned and id in (select session_id from session_parts where type in ('amrap','for_time') and …)`), which the how-to of the release names. No data of a done session is lost.
- `data-model.md` changes the two checks, the rule of `is_planned`, and the score summary of a part without a score.
- #646 holds the migration, the nullable scores, the rules of `SessionInput`, the plan mode of the form and its address; #650 the run: a WOD step, the scores at the end, `Finish` (split by the owner on 2026-12-17).
- #647 carries `plan=1` through the catalogue of #601 and makes the comparison read done sessions only. It needs #646 and #650.
- #645 builds the two choice pages and the button; it comes after #646, #650 and #647, so that every row leads somewhere that works.
- #644 draws the two choice pages, a WOD planned with « Libre » (form and card), a planned benchmark, validating a planned WOD, the WOD step of a run and its score at the end.
