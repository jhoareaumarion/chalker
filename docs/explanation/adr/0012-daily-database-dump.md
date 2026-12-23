# 0012. Daily database dump to a separate volume in the cluster

- Status: accepted by the owner on 2026-12-04; amended for the Android app by [0066](0066-local-first-app.md) on 2026-12-23, unchanged for the site
- Date: 2026-12-04
- Issues: #24, #21

## Context

All of Chalker's state is in one PostgreSQL database (ADR 0003), whose volume is on the homelab's NFS storage by the owner's decision. That ADR names the risk: a storage or network failure during a write can corrupt the database. Other ways to lose data are a migration that goes wrong and a mistake made by hand.

`homelab-kubernetes-apps` has no cluster-wide backup tool. The owner chose among the options put to them:

- a daily dump of the database to a dedicated volume on the same NFS server, separate from the database's volume, in the same cluster;
- 14 days of dumps kept;
- a copy off-site or on different storage, and point-in-time recovery, are out of scope for v1.

## Decision

**A scheduled job in the Chalker namespace dumps the database once a day** to a dedicated volume and keeps 14 days of dumps. Its manifests live with the database's, under `apps/chalker/db/`.

**The dump is a logical dump made with PostgreSQL's own tools** (`pg_dump`, custom format, restored with `pg_restore`).

- It is taken from the running database and is consistent: `pg_dump` reads from a single snapshot, so the application keeps serving and a session saved during the dump is either wholly in it or wholly absent.
- The rows of `auth_sessions` are left out. They hold sign-in tickets that expire within 24 hours; a dump has no use for them and is less sensitive without them. Everything else is included, the data-protection keys too.

**The job runs the PostgreSQL image, not the Chalker image.** The Chalker image is minimal and contains no PostgreSQL client (ADR 0011). The job uses the same PostgreSQL image and major version as the database Deployment, and the two are bumped together: `pg_dump` must not be older than the server.

**The job is independent of the application and of `migrate`.** `migrate` does not take a dump and does not wait for one. A release that contains a risky migration is preceded by a run of the same job started by hand; the how-to says how.

**A dump counts only when it is complete.** The job writes to a temporary name and renames the file when `pg_dump` has succeeded. Old dumps are removed only after a new one has succeeded, so a run of failures never erases the last good dump.

**Credentials.** The job reads the database password from the database's existing Sealed Secret. No new secret is introduced.

**Failure is visible as a failed Job** in the cluster, which is what #24 requires. kube-state-metrics, already scraped by Prometheus, exposes the state of jobs and the time of the last successful run, so an alert can be added in Grafana without changing this design.

**Restore** is: create an empty database, `pg_restore` the chosen dump into it, start Chalker. The `migrate` init container then applies any migration newer than the dump, because the dump carries the migration history. Everyone signs in again. The procedure is written as a how-to and performed once into an empty environment before #24 is closed.

## What this protects against, and what it does not

| Event | Protected |
| --- | --- |
| Corruption of the database volume | yes, to the last dump |
| A migration that damages data | yes; take a dump by hand just before a risky release |
| Accidental deletion, by an athlete or the operator | yes, within 14 days |
| Loss of the NFS server, its disks or its pool | **no** |
| Loss of the cluster with the NFS server intact | yes: the dumps are plain files on the server |

The owner accepts the unprotected case for now. At most 24 hours of entries are lost in the protected ones.

## Alternatives considered

- **A copy on other storage or off-site.** The only protection against losing the NFS server. Put out of scope for v1 by the owner. This design does not hinder it: the dumps are files in one directory, which any later tool can copy.
- **Point-in-time recovery (WAL archiving).** Loses minutes, not a day, but needs archive management and a much more involved restore. Out of scope by the owner's decision and by #24.
- **Copying or snapshotting the database's files.** A file copy of a running PostgreSQL is not a valid backup without extra steps, and a storage snapshot ties the restore to the storage system.
- **A dump taken by `migrate` before each schema change.** Would put PostgreSQL client tools in the application image and couple deployment to backup. A manual run of the job before a risky release gives the same protection.
- **A cluster-wide backup tool (Velero or similar).** A platform decision for the homelab, not for one app.

## Consequences

- The dumps are as sensitive as the database: every athlete's data and the data-protection keys. The backup volume must be mounted by this job only.
- The backup volume and the database volume are on the same server and may well be on the same export and file system. Deleting or rolling back that file system takes both. This is inside the residual risk the owner accepted, and worth knowing when administering the NAS.
- A job that never starts (suspended, unschedulable, volume full before it runs) leaves no failed Job to see. Until an alert on "last successful run" exists, the operator finds out only by looking.
- The job's image must follow the database's major version. If they drift apart, the dump fails loudly, not silently.
- The job needs write permission on its NFS volume as the user the PostgreSQL image runs as; to be checked when the manifests are written.
- Restoring signs everyone out, and loses lifts, sessions, records and achievements entered since the dump.
- Retention of 14 days at a few megabytes per dump is negligible storage.

## Not verified

- Nothing was run. The restore into an empty environment required by #24 is the test of this ADR.
