# Architecture decision records

An ADR records one decision that is hard to reverse or that shapes the work that follows. Routine design does not get one.

## Rules

- One file per decision: `NNNN-title.md`, numbered in sequence.
- Sections: Status, Context, Decision, Alternatives considered, Consequences.
- Status `deferred` marks a direction that is written down but not to be built until its feature is scheduled.
- Status is `proposed` until the owner accepts the ADR, then `accepted`, with the date and any change the owner made recorded in the status line. An accepted ADR is not rewritten; a new ADR supersedes it and the old one is marked `superseded by NNNN`. The one exception is the acceptance itself: where the owner accepted an ADR with a change, or a change to another ADR carried into it (the move to .NET 11), the text was brought into line on 2026-12-04 and says so.
- Version numbers quoted in an ADR were checked on the date in its header. They show what was current when the decision was made; the build files are the source of truth afterwards.

## Index

All ADRs were reviewed by the owner on 2026-12-04. 0008 was not ruled on and stays deferred.

| No. | Decision | Status |
| --- | --- | --- |
| [0001](0001-dotnet-11-and-solution-layout.md) | .NET 11, two source projects (the owner chose .NET 11 over the proposed .NET 10 LTS) | accepted |
| [0002](0002-server-rendered-razor-pages-with-htmx.md) | Server-rendered Razor Pages, htmx as enhancement, no JavaScript build | accepted |
| [0003](0003-postgresql-ef-core-and-migrations.md) | PostgreSQL 18 with EF Core; migrations and seeding run in an init container | accepted |
| [0004](0004-oidc-server-side-session-and-group-gate.md) | OIDC against Keycloak, server-side sessions in the database, group gate, CSRF | accepted |
| [0005](0005-per-athlete-isolation.md) | Per-athlete isolation by an ownership query filter, checked by tests | accepted |
| [0006](0006-session-parts-in-one-table.md) | Session parts in one table with typed columns | accepted |
| [0007](0007-catalogues-and-derived-state.md) | Lifts seeded into the database, skill tree loaded from a file, PR status and skill states derived | accepted |
| [0008](0008-workout-text-parsing.md) | Rule-based workout text parser behind a part-proposal seam (not built in v1) | deferred |
| [0009](0009-french-only-ui-and-fixed-locale.md) | French-only UI through `IStringLocalizer` and resource files (the owner's choice of mechanism); fixed culture and time zone | accepted; stored session date rule superseded by 0018 |
| [0010](0010-testing-strategy.md) | Three test layers; real PostgreSQL and a stub identity provider in tests | accepted |
| [0011](0011-runtime-shape.md) | Container image, configuration, management port, logs | accepted |
| [0012](0012-daily-database-dump.md) | Daily database dump to a separate volume on the same NFS server, 14 days kept | accepted |
| [0013](0013-one-movement-catalogue.md) | One movement catalogue for lifts and workout movements, with muscle levels; session muscle map derived | accepted; session rule superseded by 0014 |
| [0014](0014-session-muscle-load-by-part.md) | Session muscle load: each part counts once, levels relative to the session | superseded by 0020 |
| [0015](0015-structured-movement-lines.md) | Structured movement lines on WOD parts: repeated movements, reps, quantities, rest | accepted |
| [0016](0016-movement-implements-and-standard-values.md) | Movement implements and default units from the seed, standard values in the domain, athlete defaults on `athletes` | accepted |
| [0017](0017-force-part-several-lifts-and-a-cap.md) | A Force part holds several lifts and a required cap; score derived per lift | accepted |
| [0018](0018-session-time-of-day.md) | A session has a time of day: a `time` column beside the date, wall-clock time in the configured zone | accepted |
| [0019](0019-sets-on-movement-lines.md) | A movement line holds several sets: one `part_movements` row per set; seconds and minutes as units | proposed |
| [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md) | Session muscle load counts hard sets against fixed thresholds; one shared 1RM estimate in the domain | accepted |
| [0021](0021-effort-zones-of-a-set.md) | A set is green, yellow or red by its margin against the reps its 1RM predicts; shown as a filled pill on Force sets | proposed |
| [0022](0022-warm-up-behind-a-switch.md) | The warm-up flag is behind `Chalker__Features__Warmup`, off by default; saved flags are kept but ignored | superseded by 0028 |
| [0023](0023-skill-tree-one-family-at-a-time.md) | Skills are shown as a tree only, one family at a time on a phone; the whole tree on wide screens | proposed |
| [0024](0024-bug-reports-as-github-issues.md) | Bug reports become issues in a private GitHub repository | proposed |
| [0025](0025-offline-mode.md) | Offline mode: cached server pages, a session form edited in the browser, and an outbox sent once | accepted |
| [0026](0026-movements-that-support-a-skill.md) | Each skill lists the movements that build towards it, with a level and its evidence; the page shows the names only | proposed; limit of four movements superseded by 0035 |
| [0027](0027-push-notifications.md) | Standard Web Push sent by the application, one service worker, subscriptions per athlete and device | accepted |
| [0028](0028-warm-up-for-strength-and-renfo.md) | Warm-up is on by default, for Strength and Renfo parts only; a flag on a WOD is ignored | proposed |
| [0029](0029-planned-sessions-and-proposed-renfo.md) | A planned session is a session with `is_planned`; a Renfo session is proposed by rules and edited in the ordinary form | proposed; single prescription superseded by 0035 |
| [0030](0030-sessions-calendar-and-edit-page.md) | A week and month calendar over the sessions list, rendered by the server; a session is edited on its own page | proposed |
| [0031](0031-planned-session-reminders.md) | Planned sessions are reminded by a task inside the application, one athlete at a time | proposed |
| [0032](0032-run-a-planned-session.md) | A planned session is run on its own page by a script that keeps its progress on the phone, and saved once at the end | proposed |
| [0033](0033-changelog-from-pull-requests.md) | The changelog is a file in the image; CI appends the new versions from the pull request descriptions | accepted |
| [0034](0034-training-places.md) | Training places and their areas are seed data; a Renfo is proposed for what the area allows, with bodyweight fallbacks | proposed |
| [0035](0035-types-of-renfo.md) | Each skill of a proposed Renfo has a type (base, strength, transfer) carried in the address of the plan page; a movement is prescribed by that type and its marks, one variant a family | proposed |
| [0036](0036-estimated-muscle-fatigue.md) | The home page estimates muscle fatigue from the session scores of 7 days, halved every 1.5 days; the values are conventions to tune | accepted |
| [0037](0037-session-rpe.md) | A done session holds one optional rating of effort from 1 to 10, with the words of the OMNI scale; it counts in no other figure | accepted |
| [0038](0038-skill-tree-covers-rx.md) | The skill tree covers what CrossFit prescribes as Rx, with a cardio family; kipping stays before strict | proposed |
| [0039](0039-muscle-review.md) | The muscle review: a priority from the weekly volume (21 days) and the fatigue of each muscle, on the home page and a detail view; the values are conventions | accepted |
| [0040](0040-seed-completes-movements-athletes-added.md) | `migrate` marks as completed a movement an athlete added once the seed holds its name with the same lift flag; it then takes the seed's data and keeps its author | accepted |
| [0041](0041-whiteboard-photo-reading.md) | A photo of the whiteboard is read by a vision model (Gemini Flash through LiteLLM) and shown as a pre-filled session to review; the photo is never kept | accepted |
