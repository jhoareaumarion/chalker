# 0001. .NET 10 LTS and a two-project solution

- Status: proposed
- Date: 2026-12-04
- Issues: #1, #6

## Context

The owner imposed .NET as the stack and left everything inside it open. Chalker has one maintainer and a handful of users, so the cost that matters is upkeep, not throughput.

Support status on 2026-12-04, from Microsoft's release index (`releases-index.json`):

| Version | Type | Latest patch | End of support |
| --- | --- | --- | --- |
| .NET 11 | STS | 11.0.0 (released 2026-11-10) | 2028-11-14 |
| .NET 10 | LTS | 10.0.15 | 2028-11-14 |
| .NET 9, .NET 8 | | | ended 2026-11-10 |

.NET 10 and .NET 11 end support on the same day. .NET 12, the next LTS, is expected in November 2027.

## Decision

**Runtime.** Target .NET 10 (LTS), with ASP.NET Core 10 and EF Core 10. The SDK version is pinned in `global.json`; package versions are managed centrally in `Directory.Packages.props`. Plan the move to .NET 12 between its release and November 2028.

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

`Chalker.Domain` holds what can be reasoned about without a database or HTTP: the entities and value types (load, duration, rep count), validation rules, score formatting, PR derivation, and the skill tree with its states and layout. The workout text parser will live here too when it is picked up; it is deferred (ADR 0008).

`Chalker.Web` holds everything else, in folders by concern: `Pages/` by feature area (Sessions, Prs, Lifts, Skills, Profile), `Auth/`, `Data/` (DbContext, mappings, migrations, seeding), `Security/` (headers, rate limiting), `Operations/` (health, the `migrate` command, logging).

The domain classes are the classes EF Core maps. There is no separate persistence model and no mapping layer between the two.

## Alternatives considered

- **.NET 11.** Three weeks old on the decision date, at patch level 0, and it ends support on the same day as .NET 10. It buys no extra time and gives up a year of patches and library maturity.
- **A single project.** Fewer files, but nothing stops a page from doing domain arithmetic or a derivation from touching the database. The project boundary is the cheapest enforcement there is, and it keeps the validation and derivation tests free of infrastructure.
- **Four or more projects (Domain, Application, Infrastructure, Web).** The layering exists to swap infrastructure or host several front ends. Chalker has one database and one front end; the extra projects would be ceremony.

## Consequences

- A rule that needs neither the database nor HTTP goes in `Chalker.Domain`, and its tests run in milliseconds.
- `Chalker.Domain` must stay free of infrastructure packages. A test in `Chalker.Domain.Tests` asserts the assembly's references.
- Because EF Core maps the domain classes, they carry some persistence concerns (constructors EF can use, navigation properties). This is accepted.
- The SDK and the base image must be on the same major version; Renovate or Dependabot on this repository should keep patches current. Choosing and configuring that tool is part of #6.

## Not verified

- No .NET SDK was available where this was written, so nothing here was compiled. `.slnx` as the solution format is assumed from the .NET 10 SDK defaults; the classic `.sln` is an acceptable fallback.
