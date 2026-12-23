# 0003. PostgreSQL with EF Core; migrations and seeding in an init container

- Status: accepted by the owner on 2026-12-04; superseded for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-04
- Issues: #21, #18, #24, #25

## Context

#21 leaves the database engine to the design, within the convention of `homelab-kubernetes-apps`: an app that needs a database runs its own Deployment with a PVC and a sealed secret under `apps/<name>/db/`. That repository runs PostgreSQL for every app with a database; most recent ones use `postgres:18`, and database volumes are usually on the `nfs-client` storage class.

**Owner constraint:** the owner has confirmed that Chalker's PostgreSQL volume is on the homelab's NFS storage, like the other apps. This is not a choice of this ADR. The known risk: PostgreSQL relies on the file system honouring `fsync` and file locking, and NFS can weaken both, so a NAS or network failure during a write can corrupt the database, and a second server started on the same directory may not be stopped by the lock.

#21 also requires that a schema change is applied automatically before the new version serves traffic, and that a failed migration leaves the previous version serving.

Versions on 2026-12-04: PostgreSQL 18.7 (supported until November 2030); PostgreSQL 19.0 was released this autumn. On NuGet: `Microsoft.EntityFrameworkCore` 11.0.0, `Npgsql.EntityFrameworkCore.PostgreSQL` 11.0.0 (it targets .NET 11 and EF Core 11), `Npgsql` 11.0.0. These follow the owner's choice of .NET 11 (ADR 0001); the proposal named the 10.x versions.

## Decision

**Engine.** PostgreSQL 18, one instance for Chalker, deployed as the convention prescribes. All persistent state lives in it: domain data, sign-in sessions and the ASP.NET Core data-protection keys. The application pod has no volume of its own.

**Data access.** EF Core 11 with the Npgsql provider. One `DbContext`. Schema changes are EF Core migrations, committed with the code that needs them.

**Migrations at deploy time.** The image has two modes: the web server (default) and `migrate`, which applies pending migrations, applies the lift seed (ADR 0007), and exits. The Deployment runs `migrate` as an init container from the same image before the web container starts.

- The web process never changes the schema.
- `/readyz` reports ready only when the database is reachable and has no migration pending for this build.
- The Deployment uses a rolling update with `maxUnavailable: 0`, so the old pod serves until the new one is ready. A failed migration leaves the new pod in `Init:Error` and the old pod serving.

**Migration policy: expand, then contract.** While a rollout is in progress, and after a rollback, the previous version runs against the new schema. Every migration must therefore leave the previous release working. Dropping or renaming a column or table takes two releases: stop using it, then remove it.

**Deployment constraints for #18 and #21**, stated here because the design depends on them:

- The PostgreSQL Deployment uses the `Recreate` strategy, so two servers never open the same data directory.
- From version 18 the `postgres` image keeps its data in `/var/lib/postgresql/18/docker` and expects the volume mounted at `/var/lib/postgresql`.
- The migrate init container gets the same database configuration as the web container.

## Alternatives considered

- **SQLite on a PVC.** One pod fewer, but it departs from the homelab convention, puts the data file on NFS (where SQLite's locking is unreliable), prevents a rolling update (two pods cannot share the file safely) and makes backup a file-copy problem. PostgreSQL gets `pg_dump` and the owner's existing habits.
- **PostgreSQL 19.** At 19.0 on the decision date. Version 18 is what the homelab already runs and has four years of support left.
- **Dapper or raw ADO.NET with SQL migration scripts.** Less machinery, but the ownership filter of ADR 0005 would have to be rewritten by hand in every query, which is the convention-based isolation #22 asks us to avoid.
- **Migrating in the web process at startup.** One manifest entry fewer. Rejected because a slow migration would run under the liveness probe, and because a separate step shows a failure as `Init:Error` with its own logs. The `migrate` mode is also what a developer or a restore procedure runs by hand.
- **An Argo CD PreSync hook Job.** Runs once per sync, not once per pod start, and adds a hook resource to maintain. The init container needs nothing from Argo CD.
- **EF Core `HasData` for seed rows.** Ties every seed change to a migration and cannot express "insert if absent, never delete".

## Consequences

- A schema change that is not backward compatible needs two releases. The how-to for writing a migration must say so.
- Rolling back the image does not roll back the schema. The expand-then-contract rule is what makes an image rollback safe.
- One logical dump of the Chalker database is a complete backup: there are no files elsewhere, and no extra secret is needed to use a restored database. How and when it is taken is ADR 0012; it leaves out the sign-in sessions, so a restore signs everyone out.
- Data-protection keys are stored unencrypted in the database. Anyone who can read the database can already read every athlete's data; encrypting the keys would add a certificate to manage for no real gain here.
- No separate "session key" secret is needed (#18 lists one among the possible secrets): the only secrets are the OIDC client secret and the database password.
- Tests need a real PostgreSQL (ADR 0010).
- PostgreSQL on NFS (owner constraint, see Context) is mitigated, not removed: the `Recreate` strategy keeps a second server off the data directory, and the daily dump of ADR 0012 is the recovery path if the volume is corrupted, at the cost of up to a day of entries. The dumps are on the same NFS server, so losing that server loses the database and its backups together. The owner accepts this residual risk for now.
