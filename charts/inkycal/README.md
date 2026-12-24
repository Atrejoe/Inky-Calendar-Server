# InkyCal Helm chart

Deploys the InkyCal server, and optionally:

| Part | Value | Default |
| --- | --- | --- |
| Redis cache (one master, replicas) | `cache.type: Redis` | Memory |
| Redis Insight, behind a Tailscale ingress | `redisInsight.enabled` (with the chart's Redis) | off |
| SQL Server for InkyCal's database | `mssql.enabled` | off |
| Ingress for the web app | `web.ingress.enabled` | off |

```bash
helm upgrade --install inkycal charts/inkycal --namespace inkycal --create-namespace -f my-values.yaml
```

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

The data volume uses `mssql.persistence.storageClassName` (`nfs-readwriteonce` by default; empty for
the cluster's default class). A first start may log `pod has unbound immediate PersistentVolumeClaims`
while the provisioner creates the volume; if the pod stays Pending, check the claim with
`kubectl describe pvc mssql-data-mssql-0`. The claim template of a StatefulSet can't be changed in
place: to switch storage class, delete the StatefulSet (`--cascade=orphan`) and the claim first.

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
