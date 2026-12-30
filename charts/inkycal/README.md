# InkyCal Helm chart

Deploys the InkyCal server, and optionally:

| Part | Value | Default |
| --- | --- | --- |
| Redis cache (one master, replicas) | `cache.type: Redis` | Memory |
| Redis Insight, behind a Tailscale ingress | `redisInsight.enabled` (with the chart's Redis) | off |
| SQL Server for InkyCal's database | `mssql.enabled` | off |
| Nightly backups of that database | `mssql.backup.enabled` | off |
| Ingress for the web app | `web.ingress.enabled` | off |

## Installing

The chart is published as a Helm repository at `https://atrejoe.github.io/Inky-Calendar-Server`:

```bash
helm repo add inkycal https://atrejoe.github.io/Inky-Calendar-Server
helm upgrade --install inkycal inkycal/inkycal --namespace inkycal --create-namespace -f my-values.yaml
```

From a checkout, use the chart directory instead: `helm upgrade --install inkycal charts/inkycal …`.

### Argo CD

Use the Helm repository rather than the Git repository: Argo CD then lists the chart's versions in
the *Revision* dropdown (for a Git repository it lists branches and tags). In the UI, add the
repository under Settings, Repositories with type **Helm**, or as an Application:

```yaml
apiVersion: argoproj.io/v1alpha1
kind: Application
metadata:
  name: inkycal
  namespace: argocd
spec:
  project: default
  source:
    repoURL: https://atrejoe.github.io/Inky-Calendar-Server
    chart: inkycal
    targetRevision: 0.1.0 # or a range, e.g. 0.1.* to follow its patches
    helm:
      values: |
        mssql:
          enabled: true
  destination:
    server: https://kubernetes.default.svc
    namespace: inkycal
```

### Versions

Each `version` in `Chart.yaml` is released once, as the GitHub release `inkycal-<version>`, when
it reaches `develop` (`.github/workflows/helm-release.yml`). A pull request that changes the chart
must therefore move it to a version that isn't released yet; CI checks this. Bump the minor for
new options or behaviour, the patch for fixes. `appVersion` is the web image's tag, `1`: Keel
follows InkyCal's 1.x releases, independent of the chart's version.

## Cache

`cache.type` is the one choice:

- **Memory** (default): each web pod caches in its own memory. No Redis is deployed.
- **Redis**: the web pods share a Redis cache. The chart deploys Redis (`redis`, one master and
  replicas) and connects to it in the release's namespace: writes to `redis-master`, reads from any
  pod through `redis-headless`.
- **Redis, external**: give `cache.redis.external.connectionString`, or
  `cache.redis.external.existingSecret` (key `redis-connection-string`) when it holds a password.
  The chart then deploys no Redis and connects to that one.

## Settings and secrets

Non-sensitive settings are values under `config`, rendered into the `inkycal-config` ConfigMap
(formerly `k8s/config.env`). Set `config.create: false` to keep using a ConfigMap made by
`k8s/apply-config.ps1`.

Sensitive settings stay out of the chart: they come from the existing Secret `inkycal-secrets`
(`secrets.existingSecret`), with the keys from `k8s/secrets.env.template`, made with
`k8s/apply-secrets.ps1` or as a SealedSecret.

## SQL Server

With `mssql.enabled`, a SQL Server StatefulSet (`mssql`, port 1433) holds InkyCal's database on a
persistent volume, and InkyCal connects to it as `sa`; `config.database.server` and `.user` are
then ignored. InkyCal creates the database and applies its migrations on start.

The `sa` password comes from `mssql.existingSecret` (preferred, e.g. a SealedSecret) or
`mssql.saPassword`. The chart doesn't generate one: Argo CD renders charts without the cluster, so a
generated password would change on every sync.

SQL Server requires a password of 8 to 128 characters, from at least three of uppercase letters,
lowercase letters, digits and symbols; otherwise it doesn't start ("Password validation failed").
The chart checks `mssql.saPassword` against that, but can't check a password in `mssql.existingSecret`.
SQL Server takes the password only on its first start, when it sets up its data volume: to change it
later, also change it in SQL Server (`ALTER LOGIN sa WITH PASSWORD = ...`).

SQL Server images are built for amd64 only; `mssql.nodeSelector` keeps it on amd64 nodes. It needs
at least 2 GB of memory. The default image is SQL Server 2025 (`mssql.image.tag: 2025-latest`) and
the default edition Express, which is free for production use (its databases are limited to 50 GB).

A backup restores only on the SQL Server version that made it or a newer one ("The database was backed
up on a server running database version …"), so run a version at least as new as the server you move
from. A newer version upgrades an existing data volume on its first start; that can't be undone.

SQL Server sizes its memory from the node's, not from the container's limit, and could grow past
`mssql.resources.limits.memory` and be killed. `mssql.memoryLimitMB` (3200, for the 4 Gi limit) caps
it at about 80% of that limit: change the two together.

The data volume uses `mssql.persistence.storageClassName` (`nfs-readwriteonce` by default; empty for
the cluster's default class). SQL Server on Linux supports its data files on NFS only from NFS 4.2:
check the storage class's NFS version, or use local or block storage. Backups can go to NFS of any
version.

A first start may log `pod has unbound immediate PersistentVolumeClaims` while the provisioner creates
the volume; if the pod stays Pending, check the claim with `kubectl describe pvc mssql-data-mssql-0`.
The claim template of a StatefulSet can't be changed in place: to switch storage class, delete the
StatefulSet (`--cascade=orphan`) and the claim first.

### Backups

With `mssql.backup.enabled`, the `mssql-backup` CronJob backs up the database
(`config.database.database`) every night (`mssql.backup.schedule`, in `mssql.backup.timeZone`) with
`BACKUP DATABASE … WITH CHECKSUM`, checks the file with `RESTORE VERIFYONLY`, and keeps the newest
`mssql.backup.keep` backups (14). Express has no SQL Agent to schedule backups, and no backup
compression: each backup is about the size of the database.

The backups go to the `mssql-backup` claim (`mssql.backup.persistence`, e.g. a storage class on a
NAS) or to `mssql.backup.persistence.existingClaim`. SQL Server writes them itself, so its pod mounts
that volume at `/var/opt/mssql/backup`; the job runs on SQL Server's node, so a ReadWriteOnce volume
works. Neither Helm nor Argo CD deletes the claim, so the backups outlive the release.

The files are named `<database>-<UTC time>.bak`, e.g. `InkyCal-20261212T023000Z.bak`. The job only
deletes files named like that, so a backup copied in by hand stays. SQL Server runs as user 10001: on
an NFS volume the share must let that user write (the pod's `fsGroup` doesn't apply to NFS).

Back up now, and see the result:

```bash
kubectl -n inkycal create job --from=cronjob/mssql-backup mssql-backup-now
kubectl -n inkycal logs -f job/mssql-backup-now
```

Restore a backup (InkyCal stopped, so nothing writes meanwhile):

```bash
kubectl -n inkycal scale deployment web --replicas=0   # or web.replicas: 0 with Argo CD
kubectl -n inkycal exec -it mssql-0 -- /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C \
  -Q "RESTORE DATABASE [InkyCal] FROM DISK = N'/var/opt/mssql/backup/InkyCal-20261212T023000Z.bak' WITH REPLACE, CHECKSUM"
```

### Moving the database from another SQL Server

To move an existing InkyCal database, e.g. from SQL Server in Docker on a NAS, restore a backup of it
before InkyCal starts on the new server, otherwise it creates an empty database:

1. On the old server, back up the database. In Docker:

   ```bash
   docker exec -it <container> /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C \
     -Q "BACKUP DATABASE [InkyCal] TO DISK = N'/var/opt/mssql/data/InkyCal-move.bak' WITH CHECKSUM"
   docker cp <container>:/var/opt/mssql/data/InkyCal-move.bak .
   ```

   Older images have `sqlcmd` in `/opt/mssql-tools/bin`. The new server must run the same SQL
   Server version or a newer one (the chart's default is 2025).
2. Set `mssql.enabled`, `mssql.backup.enabled` and `web.replicas: 0`, and sync. SQL Server starts,
   InkyCal doesn't.
3. Copy the backup in and restore it. `RESTORE FILELISTONLY` lists the logical file names for `MOVE`:

   ```bash
   kubectl -n inkycal cp InkyCal-move.bak mssql-0:/var/opt/mssql/backup/InkyCal-move.bak
   kubectl -n inkycal exec -it mssql-0 -- /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C \
     -Q "RESTORE FILELISTONLY FROM DISK = N'/var/opt/mssql/backup/InkyCal-move.bak'"
   kubectl -n inkycal exec -it mssql-0 -- /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C \
     -Q "RESTORE DATABASE [InkyCal] FROM DISK = N'/var/opt/mssql/backup/InkyCal-move.bak'
         WITH MOVE N'<data name>' TO N'/var/opt/mssql/data/InkyCal.mdf',
              MOVE N'<log name>' TO N'/var/opt/mssql/data/InkyCal_log.ldf', CHECKSUM"
   ```

   InkyCal connects as `sa`, so the database's own users and logins don't need moving.
4. Set `web.replicas` back and sync. InkyCal applies any newer migrations on start.
5. Run a backup now (above) and check it, then stop the old server. Keep its last backup a while.

## Taking over from the plain manifests in `k8s/`

Names, labels and selectors are the same as in `k8s/`, so the chart can take over the running
objects in place: the `web` Deployment and Service, the `dataprotection-keys-pvc` claim (sign-ins
survive) and the `redis` StatefulSet with its volumes.

1. Put the current settings in the values: copy `config.env` into `config`, and set
   `cache.type: Redis` and `redisInsight.enabled` to match the cluster.
2. Point the Argo CD application at `charts/inkycal` instead of `k8s/`, with those values.
3. Compare the diff in Argo CD before syncing. The web and Redis pods restart once, for their new
   pod annotations.
4. Remove the manifests from `k8s/` once Argo CD deploys the chart. Removing them earlier makes an
   application that still points at `k8s/` prune the running deployment.
