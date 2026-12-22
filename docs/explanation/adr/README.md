# Architecture decision records

An ADR records one decision that is hard to reverse or that shapes the work that follows. Routine design does not get one.

## Rules

- One file per decision: `NNNN-title.md`, numbered in sequence.
- Sections: Status, Context, Decision, Alternatives considered, Consequences.
- Status `deferred` marks a direction that is written down but not to be built until its feature is scheduled.
- A header of list items: Status, Date, Issues, then Supersedes, Amends, Extends or Builds on when they apply.
- Status is `proposed` until the owner accepts the ADR, then `accepted`, with the date and any change the owner made recorded in the status line. Where the owner accepted an ADR with a change, or a change to another ADR carried into it (the move to .NET 11), the text was brought into line at acceptance and the status line says so.
- An accepted ADR is not rewritten. A later change is recorded in one of two ways (owner's decision, 2026-12-15):
  - a new ADR, when the change replaces the decision or one of its rules: it says what it supersedes or amends, and the old ADR's status line points to it (`superseded by NNNN`, or "… superseded by NNNN" for a part);
  - a dated amendment in the status line, when the change adjusts a detail and the decision stands: what changed, when, and who decided it.
  Either way, the ADR that is changed points to what changed it, and the index says so.
- Version numbers quoted in an ADR were checked on the date in its header. They show what was current when the decision was made; the build files are the source of truth afterwards.

## Index

0001 to 0012 were reviewed by the owner on 2026-12-04; 0008 was not ruled on and stays deferred. The ADRs still proposed on 2026-12-15 were accepted by the owner that day, after a review of the ADRs against each other and the code.

| No. | Decision | Status |
| --- | --- | --- |
| [0001](0001-dotnet-11-and-solution-layout.md) | .NET 11, two source projects (the owner chose .NET 11 over the proposed .NET 10 LTS) | accepted |
| [0002](0002-server-rendered-razor-pages-with-htmx.md) | Server-rendered Razor Pages, htmx as enhancement, no JavaScript build | accepted; partly superseded by 0025; scripts amended by 0027, 0032 |
| [0003](0003-postgresql-ef-core-and-migrations.md) | PostgreSQL 18 with EF Core; migrations and seeding run in an init container | accepted |
| [0004](0004-oidc-server-side-session-and-group-gate.md) | OIDC against Keycloak, server-side sessions in the database, group gate, CSRF | accepted; lifetime superseded by 0042; group superseded by 0051; scopes amended by 0024; completed by 0025 |
| [0005](0005-per-athlete-isolation.md) | Per-athlete isolation by an ownership query filter, checked by tests | accepted; amended by 0031 |
| [0006](0006-session-parts-in-one-table.md) | Session parts in one table with typed columns | accepted; "last save wins" superseded by 0025; Rx and Scaled back for benchmarks by 0047; amended by 0053 |
| [0007](0007-catalogues-and-derived-state.md) | Lifts seeded into the database, skill tree loaded from a file, PR status and skill states derived | accepted; "never updates" amended by 0040 |
| [0008](0008-workout-text-parsing.md) | Rule-based workout text parser behind a part-proposal seam (not built in v1) | deferred |
| [0009](0009-french-only-ui-and-fixed-locale.md) | French-only UI through `IStringLocalizer` and resource files (the owner's choice of mechanism); fixed culture and time zone | accepted; session date rule superseded by 0018, one zone for everyone by 0043; Rx and Scaled back for benchmarks by 0047 |
| [0010](0010-testing-strategy.md) | Three test layers; real PostgreSQL and a stub identity provider in tests | accepted |
| [0011](0011-runtime-shape.md) | Container image, configuration, management port, logs | accepted |
| [0012](0012-daily-database-dump.md) | Daily database dump to a separate volume on the same NFS server, 14 days kept | accepted |
| [0013](0013-one-movement-catalogue.md) | One movement catalogue for lifts and workout movements, with muscle levels; session muscle map derived | accepted; parts superseded by 0014, 0015, 0017 |
| [0014](0014-session-muscle-load-by-part.md) | Session muscle load: each part counts once, levels relative to the session | superseded by 0020 |
| [0015](0015-structured-movement-lines.md) | Structured movement lines on WOD parts: repeated movements, reps, quantities, rest | accepted; one row per line superseded by 0019; amended by 0053 |
| [0016](0016-movement-implements-and-standard-values.md) | Movement implements and default units from the seed, standard values in the domain, athlete defaults on `athletes` | accepted; single implement superseded by 0034 |
| [0017](0017-force-part-several-lifts-and-a-cap.md) | A Force part holds several lifts and a required cap; score derived per lift | accepted; amended by 0053 |
| [0018](0018-session-time-of-day.md) | A session has a time of day: a `time` column beside the date, wall-clock time in the configured zone | accepted; amended by 0029 (plans), zone superseded by 0043 |
| [0019](0019-sets-on-movement-lines.md) | A movement line holds several sets: one `part_movements` row per set; seconds and minutes as units | accepted; amended by 0053 |
| [0020](0020-muscle-load-by-hard-sets-and-one-rep-max.md) | Session muscle load counts hard sets against fixed thresholds; one shared 1RM estimate in the domain | accepted; warm-up amended by 0022, 0028; rule 2 amended (Epley, 2026-12-15) |
| [0021](0021-effort-zones-of-a-set.md) | A set is green, yellow or red by its margin against the reps its 1RM predicts; shown as a filled pill on Force sets | accepted |
| [0022](0022-warm-up-behind-a-switch.md) | The warm-up flag is behind `Chalker__Features__Warmup`, off by default; saved flags are kept but ignored | superseded by 0028 |
| [0023](0023-skill-tree-one-family-at-a-time.md) | Skills are shown as a tree only, one family at a time on a phone; the whole tree on wide screens | accepted |
| [0024](0024-bug-reports-as-github-issues.md) | Bug reports become issues in a private GitHub repository | accepted; amended (data requests, #418) |
| [0025](0025-offline-mode.md) | Offline mode: cached server pages, a session form edited in the browser, and an outbox sent once | accepted; amended by 0032; amended by 0054 |
| [0026](0026-movements-that-support-a-skill.md) | Each skill lists the movements that build towards it, with a level and its evidence; the page shows the names only | accepted; limit of four movements superseded by 0035 |
| [0027](0027-push-notifications.md) | Standard Web Push sent by the application, one service worker, subscriptions per athlete and device | accepted; amended by 0031 |
| [0028](0028-warm-up-for-strength-and-renfo.md) | Warm-up is on by default, for Strength and Renfo parts only; a flag on a WOD is ignored | accepted |
| [0029](0029-planned-sessions-and-proposed-renfo.md) | A planned session is a session with `is_planned`; a Renfo session is proposed by rules and edited in the ordinary form | accepted; single prescription superseded by 0035; amended by 0049 (a plan may hold a WOD); amended by 0056 |
| [0030](0030-sessions-calendar-and-edit-page.md) | A week and month calendar over the sessions list, rendered by the server; a session is edited on its own page | accepted; amended by 0054 |
| [0031](0031-planned-session-reminders.md) | Planned sessions are reminded by a task inside the application, one athlete at a time | accepted |
| [0032](0032-run-a-planned-session.md) | A planned session is run on its own page by a script that keeps its progress on the phone, and saved once at the end | accepted; amended by 0049 (a WOD step); amended by 0053 |
| [0033](0033-changelog-from-pull-requests.md) | The changelog is a file in the image; CI appends the new versions from the pull request descriptions | accepted; amended by 0050 |
| [0034](0034-training-places.md) | Training places and their areas are seed data; a Renfo is proposed for what the area allows, with bodyweight fallbacks | accepted |
| [0035](0035-types-of-renfo.md) | Each skill of a proposed Renfo has a type (base, strength, transfer) carried in the address of the plan page; a movement is prescribed by that type and its marks, one variant a family | accepted |
| [0036](0036-estimated-muscle-fatigue.md) | The home page estimates muscle fatigue from the session scores of 7 days, halved every 1.5 days; the values are conventions to tune | accepted; amended by 0039 |
| [0037](0037-session-rpe.md) | A done session holds one optional rating of effort from 1 to 10, with the words of the OMNI scale; it counts in no other figure | accepted; amended by 0061 (session load) |
| [0038](0038-skill-tree-covers-rx.md) | The skill tree covers what CrossFit prescribes as Rx, with a cardio family; kipping stays before strict | accepted |
| [0039](0039-muscle-review.md) | The muscle review: a priority from the weekly volume (21 days) and the fatigue of each muscle, on the home page and a detail view; the values are conventions | accepted |
| [0040](0040-seed-completes-movements-athletes-added.md) | `migrate` marks as completed a movement an athlete added once the seed holds its name with the same lift flag; it then takes the seed's data and keeps its author | accepted |
| [0041](0041-whiteboard-photo-reading.md) | A photo of the whiteboard is read by a vision model (Gemini Flash through LiteLLM) and shown as a pre-filled session to review; the photo is never kept | accepted; amended (`source_kind = image`, 2026-12-15); amended by 0052 (where the photo is chosen) |
| [0042](0042-sign-in-lasts-30-days.md) | A sign-in lasts 30 days as deployed (24 hours by default); removal from the group takes effect at the next sign-in | accepted; removal superseded by 0051 |
| [0043](0043-time-zone-per-athlete.md) | Each athlete may choose a time zone in their profile; the configured one is the default | accepted |
| [0044](0044-skill-tree-declaration-mode.md) | The first arrival declares skills by tapping the tree: a node is a button in a `foreignObject`, the cascade is a domain rule, nothing is stored for the flow | accepted; amended by 0047 (a first step, « Sexe »); amended by 0057 (height and weight in that step) |
| [0045](0045-pr-session-and-pr-offers.md) | A PR session is a plan of Force parts with a suggested ramp, estimates from other lifts or a first-PR search; interference by movement, shown on selection; a heavier Force set becomes a record by itself, celebrated at 19:00; a Force set can fail in a run | accepted; amended by 0056; amended by 0060 |
| [0046](0046-renfo-for-a-lift-pr.md) | A Renfo for a lift PR: the lift as a Force part first, then its supports from the seed; one or two lifts, warned when they interfere; `planned_lifts` names the plan; a lift without a PR starts from an estimate or a beginner's base | accepted; amended by 0056 |
| [0047](0047-benchmarks.md) | A benchmark is a seeded WOD in Rx, Scaled and Beginner versions (Rx/Scaled back for benchmarks only); an attempt is a part marked with a version; « modifié » and the comparison within a version are derived; normal variation under 6 % | accepted; amended by 0049 (attempts of done sessions only); amended by 0052 (the first choice); « Sexe » is a profile field asked first in the onboarding (#707); amended by 0053 |
| [0048](0048-home-page-of-the-day.md) | The home page starts with today's plans, what waits, a regularity over 8 weeks and the latest PRs; a lift whose PR is 12 weeks old and trained since is offered for a retest, there and in the PR session picker | accepted; amended (list cards on the home page, #609); amended (one session in Aujourd'hui, #693); amended by 0049 (retest address); amended by 0052 (one button); amended by 0060; amended by 0061 (session load) |
| [0049](0049-plan-any-session-and-planned-wods.md) | « Planifier une séance » chooses WOD (Benchmark or Libre), Renfo Haltéro, PR or Renfo Skill; a plan may hold a WOD, its score asked once its date and time are past, at the end of its run or when it is validated | accepted; amended by 0052 (one button, no plan mode) |
| [0050](0050-milestone-versions.md) | Every merge to `main` is a patch, a breaking change a major; a completed milestone (closed by hand or when its last issue closes) is the next minor, tagged, built and deployed by a dispatched CI run; the changelog is grouped by minor version under a French title | accepted |
| [0051](0051-access-by-keycloak-organization.md) | Access is membership of the Keycloak organization `chalker`, joined by an invitation, instead of a group; configuration only | accepted |
| [0052](0052-one-new-session-button.md) | One button, « Nouvelle séance », asks the kind of session first (WOD, Renfo Haltéro, PR, Renfo Skill, Renfo libre), the photo of the whiteboard beside Benchmark and Libre; for a WOD the date decides: past, the score is asked; to come, it is a plan | accepted; amended by 0053 |
| [0053](0053-wod-libre-step-by-step.md) | « Libre » is the session form shown one step at a time, in one page that works offline; a part gains blocks of rounds, a buy-in, durations in an EMOM, a % of 1RM and a rest between parts; a capped For Time counts the reps missing | accepted; amended by 0054; amended by 0056 |
| [0054](0054-correct-a-session-step-by-step.md) | Every saved session is corrected in the steps at the same address, and a plan is validated there; parts not touched are sent back as they were read; one save, with a draft per session; the long form stays without script | accepted; amended (a data migration, one row per set in a Renfo, #791); amended by 0056 |
| [0055](0055-wod-muscle-load-by-reps.md) | In the muscle load, a movement of an AMRAP, For Time or EMOM counts the work done divided by that of one hard set, in place of a share of the duration; the values are conventions in the seed | proposed |
| [0056](0056-proposed-sessions-on-the-summary.md) | A proposed session (PR, Renfo Haltéro, Renfo Skill) opens on the summary of the steps at the same address; the server still draws another movement and the chart of a lift, which follows the sets as they stand; the long form stays without script | accepted |
| [0057](0057-body-measurements.md) | Height is one value, weight a dated history; typed by hand or received from an application, the latest shown whatever its source; both optional in the onboarding | accepted; amended (chosen on the wheel, #827; body composition, received weights, no received height, 0058); amended by 0059 (the weight used beside the PRs) |
| [0058](0058-withings-through-open-wearables.md) | Withings is connected through Open Wearables, whose users Chalker manages; Withings returns to Chalker, which always ends on Profil; weigh-ins with fat and muscle mass are read every 15 minutes and recognised by their instant; one deleted at Withings is deleted by hand in Chalker | accepted; amended (return through Chalker, no height, #831); amended by 0059 (older weigh-ins brought in once) |
| [0059](0059-weight-beside-the-prs.md) | Only the weight is used outside Profil: the mean of the 7 days ending on a date, as a ratio beside each record on the lift page, after a PR, in a PR session line when it changed by 2 %, and on « Progrès »; older weigh-ins brought in once; a setting hides it; no points score, no composition | accepted |
| [0060](0060-prs-from-wod-and-renfo-lines.md) | A Renfo set of a lift at 1, 3 or 5 reps becomes a record as a Force set does; a WOD line never does and counts as 5 reps at most; sets of the last 12 weeks give an Epley estimate, shown beside the PR and listed in a home page block « PR à tenter », to plan or ignore | accepted |
| [0061](0061-polar-data-in-chalker.md) | Watch data come from Open Wearables' common model, with their provider; Polar's graph, zones, Edwards' TRIMP and sensor apart; a session has a duration and a load (rating × duration); a workout is proposed and confirmed; personal bands of nocturnal RMSSD and heart rate help prepare a session; trends describe the load without risk; Polar's scores are not read | accepted; section 5 amended by #920 (suggestion on « Ta séance », which adjusts the session; RMSSD in ms on a gauge) |
| [0062](0062-garmin-through-open-wearables.md) | Garmin is one more watch, pushed to Open Wearables and read from its common model: the same values as Polar, no graph, no Garmin score; no 6-hour limit on its nights; with two watches, the longer baseline leads; one screen for every watch, which names its source beside the titles; one switch opens it, after a release with the webhook's secret token | accepted |
| [0063](0063-tabs-for-the-pr-section.md) | « PRs » becomes « Haltéro »; tabs « PR \| Progrès \| Lifts » at the top, in the look of a session's bar, as links to other pages, shown in place by the script; « Progrès » always a tab unless the weight is hidden, with an empty state; at the bottom « Enregistrer un max » and « Prévoir », which opens the action sheet (D53) brought back | accepted |
