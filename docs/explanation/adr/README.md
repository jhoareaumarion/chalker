# Architecture decision records

An ADR records one decision that is hard to reverse or that shapes the work that follows. Routine design does not get one.

## Rules

- One file per decision: `NNNN-title.md`, numbered in sequence.
- Sections: Status, Context, Decision, Alternatives considered, Consequences.
- Status `deferred` marks a direction that is written down but not to be built until its feature is scheduled.
- Status is `proposed` until the pull request that adds the ADR merges, then `accepted`. An accepted ADR is not rewritten; a new ADR supersedes it and the old one is marked `superseded by NNNN`.
- Version numbers quoted in an ADR were checked on the date in its header. They show what was current when the decision was made; the build files are the source of truth afterwards.

## Index

| No. | Decision | Status |
| --- | --- | --- |
| [0001](0001-dotnet-10-and-solution-layout.md) | .NET 10 LTS, two source projects | proposed |
| [0002](0002-server-rendered-razor-pages-with-htmx.md) | Server-rendered Razor Pages, htmx as enhancement, no JavaScript build | proposed |
| [0003](0003-postgresql-ef-core-and-migrations.md) | PostgreSQL 18 with EF Core; migrations and seeding run in an init container | proposed |
| [0004](0004-oidc-server-side-session-and-group-gate.md) | OIDC against Keycloak, server-side sessions in the database, group gate, CSRF | proposed |
| [0005](0005-per-athlete-isolation.md) | Per-athlete isolation by an ownership query filter, checked by tests | proposed |
| [0006](0006-session-parts-in-one-table.md) | Session parts in one table with typed columns | proposed |
| [0007](0007-catalogues-and-derived-state.md) | Lifts seeded into the database, skill tree loaded from a file, PR status and skill states derived | proposed |
| [0008](0008-workout-text-parsing.md) | Rule-based workout text parser behind a part-proposal seam (not built in v1) | deferred |
| [0009](0009-french-only-ui-and-fixed-locale.md) | French-only UI without a localisation framework; fixed culture and time zone | proposed |
| [0010](0010-testing-strategy.md) | Three test layers; real PostgreSQL and a stub identity provider in tests | proposed |
| [0011](0011-runtime-shape.md) | Container image, configuration, management port, logs | proposed |
| [0012](0012-daily-database-dump.md) | Daily database dump to a separate volume on the same NFS server, 14 days kept | proposed |
