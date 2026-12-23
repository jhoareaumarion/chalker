# Chalker

Chalker is a private training log for a small group of friends who do CrossFit and open gym. An athlete logs sessions, keeps rep-max records per lift with their PR history, and marks gymnastics skills as achieved on a skill tree. It is a phone-first web application in French, self-hosted on a homelab, where nothing is visible without a Keycloak account in the Chalker organization.

It is built with .NET 11 (ASP.NET Core Razor Pages, EF Core) and PostgreSQL 18, and ships as one container image: `ghcr.io/jhoareaumarion/chalker`.

## Run it locally

You need the .NET SDK named in `global.json`. To run the application with a database and a local Keycloak, follow the tutorial [Run Chalker locally](docs/tutorials/run-locally.md). To build and test:

```sh
dotnet build
dotnet test
```

The integration tests need a PostgreSQL 18 server. They start one with Docker (Testcontainers), or use the server named by `CHALKER_TEST_POSTGRES`, for example `Host=localhost;Username=chalker;Password=chalker`; the user must be allowed to create databases.

The Android app that keeps its data on the phone is being built in `app/` ([ADR 0066](docs/explanation/adr/0066-local-first-app.md)); its commands are in `CLAUDE.md`. `comparison/` checks that its rules give the same results as the site.

## Documentation

Start with the [documentation index](docs/README.md): the architecture overview, the decision records, the configuration and data-model references, and the how-to guides.

## Releases

Every merge to `main` publishes an image tagged with the commit SHA. Pushing a tag `vX.Y.Z` publishes the image `X.Y.Z`, which Renovate proposes to the homelab's GitOps repository.
