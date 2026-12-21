# Local private development stack

This is a single-node development stack, not a production or HA deployment. It starts
PostGIS, GeoServer with its embedded GeoWebCache, and Redis. The [spatial database procedure](spatial-database.md)
adds versioned migrations, application/render roles and reference fixtures. The
[GeoServer reference procedure](geoserver-reference.md) publishes those views with versioned
SLD styles. The [tile cache procedure](tile-cache.md) provisions GeoWebCache grids and quotas.
No public edge or Gateway is included in the base Compose profile.

## Prerequisites and version pins

Use Docker Engine/Desktop with Docker Compose and Python 3.10+. Configuration was verified
with Compose **5.8.1**; CI installs that exact release with SHA-256 verification. Allow roughly
4 GB free memory for the stack plus Docker overhead. These images explicitly target
`linux/amd64`, matching the PostGIS image's supported architecture. ARM hosts need Docker's
amd64 emulation; native ARM support and its performance have not been verified.

Verified against the upstream release pages/registries on **2026-12-05**:

| Component | Selected release | Pin and source |
| --- | --- | --- |
| PostgreSQL / PostGIS | `postgis/postgis:18-3.7` | SHA-256 in `compose.yaml`; [upstream recommendation](https://github.com/postgis/docker-postgis#versions-2026-12-04) |
| GeoServer / embedded GeoWebCache | GeoServer **3.0.2** | SHA-256 in `compose.yaml`; [stable downloads](https://geoserver.org/download/), [official image](https://github.com/geoserver/docker) |
| Redis | **8.12.1-alpine** | SHA-256 in `compose.yaml`; [upstream release](https://github.com/redis/redis/releases/tag/8.12.1) |
| Docker Compose | **5.8.1** | [release and checksums](https://github.com/docker/compose/releases/tag/v5.8.1) |

Tags document the release; digests make the actual image immutable. Update them deliberately
after compatibility/security review and rerun the stack checks. GeoServer installs no
extensions or plugins over the network during startup. Future extensions must match the
selected GeoServer release. PostgreSQL 18+ mounts **`/var/lib/postgresql`**, not the older
`/var/lib/postgresql/data` path.

## First startup

From the repository root:

```bash
cp .env.example .env
python3 scripts/dev/init.py
docker compose --file compose.yaml config --quiet
docker compose --file compose.yaml up --detach --wait --wait-timeout 300
docker compose --file compose.yaml ps
```

`init.py` creates random credentials under `.local/development/secrets`, using private
directory/file permissions. It never prints or overwrites existing credentials. Both this
directory and `.env` are ignored by Git. Keep these files when stopping/recreating containers.
File-backed Compose secrets are local mounts, not a production secret manager or encrypted
backup. Docker/host administrators can access them.

Default configuration publishes **no host ports** and uses an internal Docker network.
PostgreSQL and Redis are never published, including in the optional admin overlay. Run
management commands through `docker compose exec`; the CI and staging profiles run the Gateway on the private network. This stack alone does not make the separately
developed Gateway readiness endpoint dependency-aware.

The initial PostgreSQL user is `opengeoforge_bootstrap`, a bootstrap administrator, not an
application account. Do not reuse it for the Gateway or GeoServer stores. Run the explicit
[role/bootstrap and migration steps](spatial-database.md) after startup or when upgrading a
retained volume. The development GeoServer admin identity is `opengeoforge_admin`; the image loads its
random password from the secret file before dropping to its unprivileged runtime user.
Credentials are file-managed in this development profile; upstream startup can reapply that
admin identity, so additional production users/security policy must be managed separately.

## Explicit local GeoServer administration

Only when the local UI is needed:

```bash
docker compose --file compose.yaml --file compose.admin.yaml up --detach --wait --wait-timeout 300
```

Open `http://127.0.0.1:8081/geoserver/web/`. Read the password locally from the
`geoserver_password` secret file and use `opengeoforge_admin`; do not paste it into issues,
logs or committed files. `GEOSERVER_ADMIN_PORT` in `.env` can change the local port. The
overlay binds to **127.0.0.1 only**. Never include it in a public deployment. To remove the
temporary host mapping, recreate using the base configuration:

```bash
docker compose --file compose.yaml up --detach --force-recreate --wait --wait-timeout 300
```

## Health and persistence

- PostgreSQL uses `pg_isready`; the verification script also checks `postgis_full_version()`.
- GeoServer uses a bounded WMS GetCapabilities request; verification also calls embedded
  GeoWebCache WMTS and the authenticated GeoServer version resource.
- Redis uses authenticated PING, bounded memory and an eviction policy. It runs under the
  official image's `redis` user; its generated password config lives in tmpfs rather than
  command-line arguments. Redis is intentionally **volatile** (no RDB/AOF).
- Container memory/CPU/process limits and bounded Docker log rotation are configured.

| State | Location | Semantics |
| --- | --- | --- |
| PostgreSQL/PostGIS | `postgres_data` named volume | Authoritative; preserve and back up |
| GeoServer settings/data | `geoserver_data` named volume | Durable configuration; preserve and back up |
| GeoWebCache tiles | `geowebcache_tiles` named volume | Rebuildable tiles; bounded quota; see the tile cache guide |
| Redis | tmpfs / memory | Rebuildable application cache; never a tile store |
| Development credentials | `.local/development/secrets` | Preserve alongside this local environment |

Run the end-to-end verification against this isolated development stack:

```bash
bash scripts/dev/verify-stack.sh
```

It checks private port bindings, PostGIS, GeoServer/GWC, file-based admin authentication,
and container recreation. It leaves a single `public.opengeoforge_dev_smoke` marker row and
a GeoServer marker file to prove persistence; Redis's temporary marker must disappear.
It stops/recreates this development project's containers and leaves them running. Do not run
it against a production installation. CI uses a unique disposable Compose project and
removes only its own containers/volumes afterward.

## Stop, reset and recovery

```bash
docker compose --file compose.yaml down
```

This **preserves named volumes and local credentials**. Running `up` again resumes the same
database/configuration. By contrast, **`down --volumes` destroys the database, GeoServer
configuration and cached tiles**; use it only to deliberately discard an isolated development
environment. Never make it the default shutdown command. Do not delete/regenerate credential
files while retaining a PostgreSQL volume: initial database passwords are not rotated merely
by changing a file. Real credential rotation and migration/recovery require an explicit plan.

For startup failures, inspect `docker compose ps --all` and then the affected container's
logs locally. Check secret-file permissions, available memory/disk, image access and
platform support. Do not publish unredacted logs. Off-host backup/restore and production security readiness require separate verification (#27 and #28).
