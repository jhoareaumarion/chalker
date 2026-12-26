# Restore the database from a dump

The `db-backup` CronJob in the `chalker` namespace dumps the database every night at 03:15 (Europe/Paris) to the `db-backups-pvc` volume and keeps 14 days of dumps ([ADR 0012](../explanation/adr/0012-daily-database-dump.md)). This guide replaces the database with one of those dumps.

What a restore does:

- Everything entered after the dump is lost.
- A logbook [deleted after a switch to the app](switch-an-athlete-to-the-app.md#delete-what-the-site-has) since the dump comes back: delete it again.
- Every athlete is signed out: the dumps leave out the sign-in data (`auth_sessions`).
- Chalker is down from step 3 to step 6, usually a few minutes.

This is an operator task: you need `kubectl` access to the cluster. Run every command from a shell where `kubectl` points at the homelab.

## Take a dump by hand

Before a release with a risky migration, or before a restore, so that the current state can be restored too:

```sh
kubectl -n chalker create job db-backup-manual-$(date +%Y%m%d%H%M) --from=cronjob/db-backup
kubectl -n chalker logs -f job/db-backup-manual-<the name above>
```

The log ends with `Wrote /backups/chalker-<UTC timestamp>.dump`.

## 1. Start the restore pod

A pod with the PostgreSQL client tools, the dumps (read-only) and the database credentials:

```sh
kubectl apply -f - <<'EOF'
apiVersion: v1
kind: Pod
metadata:
  name: db-restore
  namespace: chalker
spec:
  restartPolicy: Never
  nodeSelector: {affected_vlan: "50"}
  securityContext: {runAsNonRoot: true, runAsUser: 999, runAsGroup: 999}
  containers:
    - name: restore
      # Use the image of the database Deployment (apps/chalker/db/deployment.yaml).
      image: docker.io/library/postgres:18
      command: ["sleep", "3600"]
      env:
        - {name: PGHOST, value: postgres}
        - {name: PGUSER, valueFrom: {secretKeyRef: {name: db-secrets, key: POSTGRES_USER}}}
        - {name: PGPASSWORD, valueFrom: {secretKeyRef: {name: db-secrets, key: POSTGRES_PASSWORD}}}
        - {name: PGDATABASE, valueFrom: {secretKeyRef: {name: db-secrets, key: POSTGRES_DB}}}
      volumeMounts: [{name: backups, mountPath: /backups, readOnly: true}]
  volumes:
    - name: backups
      persistentVolumeClaim: {claimName: db-backups-pvc}
EOF
kubectl -n chalker wait --for=condition=Ready pod/db-restore
```

## 2. Choose the dump

```sh
kubectl -n chalker exec db-restore -- ls -l /backups
```

The file name is the time of the dump in UTC. Check that the one you choose is readable:

```sh
kubectl -n chalker exec db-restore -- pg_restore --list /backups/chalker-<timestamp>.dump
```

## 3. Stop Chalker

Turn off Argo CD's automatic sync for Chalker, otherwise it scales the app straight back up, then stop the app:

```sh
kubectl -n argocd patch application chalker --type merge -p '{"spec":{"syncPolicy":{"automated":{"enabled":false}}}}'
kubectl -n chalker scale deployment chalker --replicas=0
kubectl -n chalker wait --for=delete pod -l app=chalker --timeout=120s
```

## 4. Replace the database with an empty one

```sh
kubectl -n chalker exec db-restore -- sh -c 'dropdb --maintenance-db=postgres --force "$PGDATABASE" && createdb --maintenance-db=postgres "$PGDATABASE"'
```

## 5. Restore the dump

```sh
kubectl -n chalker exec db-restore -- sh -c 'pg_restore --dbname="$PGDATABASE" --exit-on-error --single-transaction /backups/chalker-<timestamp>.dump'
```

`--single-transaction` restores everything or nothing. If it fails, fix the cause and run steps 4 and 5 again.

## 6. Start Chalker again

Turn Argo CD's automatic sync back on. It restores the Deployment as it is in git, one replica:

```sh
kubectl -n argocd patch application chalker --type merge -p '{"spec":{"syncPolicy":{"automated":{"enabled":true}}}}'
kubectl -n chalker rollout status deployment chalker --timeout=300s
```

The `migrate` init container applies any migration newer than the dump: the dump carries the migration history.

## 7. Check and clean up

1. Sign in at `https://chalker.hoareau-marion.eu`. Your profile, sessions, records and achieved skills are those of the dump.
2. Check that Argo CD shows `chalker` as Synced and Healthy.
3. Delete the restore pod:

   ```sh
   kubectl -n chalker delete pod db-restore
   ```
