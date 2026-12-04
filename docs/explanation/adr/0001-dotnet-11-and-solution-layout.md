# 0001. .NET 11 and a two-project solution

- Status: accepted by the owner on 2026-12-04, with the runtime changed from the proposed .NET 10 to .NET 11
- Date: 2026-12-04
- Issues: #1, #6

## Context

The owner imposed .NET as the stack and left everything inside it open. Chalker has one maintainer and a handful of users, so the cost that matters is upkeep, not throughput.

Support status on 2026-12-04, from Microsoft's release index (`releases-index.json`) and the .NET 11 release notes:

| Version | Type | Latest patch | End of support |
| --- | --- | --- | --- |
| .NET 11 | STS (two years) | 11.0.0, SDK 11.0.100 (released 2026-11-10) | 2028-11-14 |
| .NET 10 | LTS | 10.0.15 | 2028-11-14 |
| .NET 9, .NET 8 | | | ended 2026-11-10 |

.NET 10 and .NET 11 end support on the same day. .NET 12, the next LTS, is expected in November 2027.

The architect proposed .NET 10. The owner reviewed the proposal and decided: "go for dotnet11".

## Decision

**Runtime.** Target .NET 11, with ASP.NET Core 11 and EF Core 11. The SDK version is pinned in `global.json`; package versions are managed centrally in `Directory.Packages.props`. Chalker must be on .NET 12 or later before 2028-11-14.

**Layout.** One solution, two source projects, three test projects:

```
Chalker.slnx
global.json  Directory.Build.props  Directory.Packages.props  Dockerfile
seed/                      lifts.json, skills.json (see ADR 0007)
src/
  Chalker.Domain/          no dependency on ASP.NET Core, EF Core or Npgsql
  Chalker.Web/             the only deployable; references Chalker.Domain
tests/
  Chalker.Domain.Tests/    unit tests
  Chalker.Web.Tests/       integration and security tests
  Chalker.E2E.Tests/       browser tests
docs/
```

`Chalker.Domain` holds what can be reasoned about without a database or HTTP: the entities and value types (load, duration, rep count), validation rules, score formatting, PR derivation, and the skill tree with its states and layout. It produces values and codes, never French sentences (ADR 0009). The workout text parser will live here too when it is picked up; it is deferred (ADR 0008).

`Chalker.Web` holds everything else, in folders by concern: `Pages/` by feature area (Sessions, Prs, Lifts, Skills, Profile), `Resources/` (the French text, ADR 0009), `Auth/`, `Data/` (DbContext, mappings, migrations, seeding), `Security/` (headers, rate limiting), `Operations/` (health, the `migrate` command, logging).

The domain classes are the classes EF Core maps. There is no separate persistence model and no mapping layer between the two.

## Alternatives considered

- **.NET 10 (LTS), the architect's proposal.** Proposed because it was at its fifteenth patch, with a year of use behind the framework and the libraries built on it, while .NET 11 was three weeks old at patch level 0; and because both end support on the same day, so the older one cost nothing in support time. The owner preferred to start on the current release.
- **A single project.** Fewer files, but nothing stops a page from doing domain arithmetic or a derivation from touching the database. The project boundary is the cheapest enforcement there is, and it keeps the validation and derivation tests free of infrastructure.
- **Four or more projects (Domain, Application, Infrastructure, Web).** The layering exists to swap infrastructure or host several front ends. Chalker has one database and one front end; the extra projects would be ceremony.

## Consequences

Of choosing .NET 11:

- **Support window: unchanged.** Both versions are supported until 2028-11-14. Nothing is lost.
- **Upgrade cadence: unchanged in practice.** Either way the next move is to .NET 12, between its release (expected November 2027) and November 2028. What differs is the label: .NET 11 is a standard-term release, so there is no long-term release underneath Chalker until that move.
- **Maturity.** Chalker starts on patch 0 of the framework, of EF Core 11 and of the Npgsql provider (all 11.0.0). Early patches of a new major version fix more defects than later ones, so the first months need prompt patch updates, and a framework defect is a more plausible cause of a strange failure than it would be on 10.0.15.
- **Libraries.** The first-party packages and the Npgsql provider have 11.0.0 releases. The test libraries do not yet target .NET 11 specifically (`xunit.v3` 4.0.4 targets .NET 8, `Testcontainers.PostgreSql` 4.17.0 up to .NET 10); they are expected to run on it unchanged, as libraries built for an older version normally do.
- **Base image.** The .NET 11 chiseled images are built on Ubuntu 26.04, not 24.04 (ADR 0011).
- **Cross-site request forgery.** ASP.NET Core 11 adds a protection based on browser request headers, on by default, next to the token-based one. ADR 0004 says how Chalker uses both.
- **EF Core 11.** Its list of breaking changes was read; none touches PostgreSQL or the features this design uses. Two are welcome: applying migrations now fails when no migration is found, and nothing changes for named query filters (ADR 0005).

Of the layout:

- A rule that needs neither the database nor HTTP goes in `Chalker.Domain`, and its tests run in milliseconds.
- `Chalker.Domain` must stay free of infrastructure packages. A test in `Chalker.Domain.Tests` asserts the assembly's references.
- Because EF Core maps the domain classes, they carry some persistence concerns (constructors EF can use, navigation properties). This is accepted.
- The SDK and the base image must be on the same major version; Renovate or Dependabot on this repository should keep patches current. Choosing and configuring that tool is part of #6.

## Not verified

- No .NET SDK was available where this was written, so nothing here was compiled on .NET 11 or any other version.
- That the test libraries run on .NET 11 is an expectation, not an observation. #6 will show it on its first run.
- `.slnx` as the solution format is assumed from the SDK defaults; the classic `.sln` is an acceptable fallback.
- The date and support length of .NET 12 are Microsoft's stated pattern, not an announcement checked here.
