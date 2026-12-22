# Private HomeLab staging

This opt-in single-host profile prepares a **private staging installation**, not production,
HA, an internet deployment, or a replacement for the existing HomeLab PostgreSQL/Redis.
It uses the same pinned PostGIS 18/3.7, GeoServer, Redis and .NET images as CI, and the
Caddy 2.11.9 runtime digest from HomeLab's reviewed `inventory/group_vars/all/images.yml`.
Only its own Caddy edge has a host port, bound to loopback. Gateway, database, cache and
GeoServer administration have no port mappings. The two web clients use same-origin API
requests; the existing HomeLab public edge and WireGuard firewall are not modified.

## Host choice and preflight

The [HomeLab inventory](https://github.com/vpetukhov-wbss/homelab-infrastructure) reports
node4 (ThinkPad L470, 7.3 GiB RAM/256 GB SSD) already hosting several applications, with the
other three machines having roughly 3.7 GiB each. Do **not** assume any node has spare RAM.
Prefer a new SSD-backed amd64 laptop with 16 GiB RAM, or node4 only after a live capacity
check. `up.sh` refuses an initial launch below 4 GiB available memory, or a rebuild below
2 GiB available, or less than 10 GiB free disk in the checkout. Also inspect Docker's data
filesystem and real CPU/disk load in HomeLab Pulse. These floors are not capacity evidence.
The configured container ceilings total approximately 3.7 GiB; build processes need extra
headroom. The default 18095 port must be free. No existing project is stopped to make room.

## Install on the selected Ubuntu host

Requires Docker Engine with Compose 5.8.1 (as checked by CI), Python 3.10+, OpenSSL,
Git, pinned Node **24.23.0**, and an SSH account with Docker access. Use a dedicated checkout
on the data disk, not a developer checkout or a checkout shared with the disposable CI
scripts. Select a reviewed, CI-green commit from `main`; no automated pull or deploy.

```bash
# Run in the owner's terminal on the selected host, as its deployment user.
git clone https://github.com/vpetukhov-wbss/opengeoforge.git opengeoforge-staging
cd opengeoforge-staging
git checkout --detach <reviewed-main-commit>
export COMPOSE_PROJECT_NAME=opengeoforge-staging
bash scripts/staging/up.sh
```

The script records an isolated project marker, refuses a reused development checkout and
checks ownership of existing containers before acting. Database bootstrap, migrations and
reference publication are reconciled before the edge starts. The migration runner refuses
edited or downgraded history. The clients are built from the live OpenAPI document, with
pinned package locks; only exported static assets reach Caddy. On failure the edge stays
stopped until the operator diagnoses the failure and reruns the same command. Caddy binds
only to `127.0.0.1:18095` by default (override `OGF_STAGING_PORT` if needed).

On the owner's workstation, over WireGuard or authenticated SSH:

```bash
ssh -N -L 18095:127.0.0.1:18095 <deployment-user>@<selected-host>
```

Open <http://127.0.0.1:18095/admin> for administration and
<http://127.0.0.1:18095/map/> for the synthetic reference map. HTTP exists only within the
SSH tunnel/loopback. A later private DNS route may terminate HTTPS at node1's **private**
Caddy listener and use an explicitly reviewed WireGuard-only binding and overlay guard.
Do not add this route to the public listener, public DDNS, Cloudflare tunnel or router.
No external TLS certificate, DNS name or private inventory is assumed. The first release
keeps the existing edge unchanged intentionally.

## Local operator sign-in (temporary staging identity)

Staging generates its own RSA key once under `.local/staging/auth`; only the public JWKS
is mounted. No CI issuer or fixtures are used. A host operator can issue an access token
for a stable account subject, valid for at most 60 minutes:

```bash
python3 scripts/staging/auth.py issue platform staging-owner --minutes 30
python3 scripts/staging/auth.py issue workspace workspace-demo --minutes 30
```

Read the named `.jwt` file privately and paste the token into the admin form; never paste
it into logs, Git, chat or shell arguments. The issuer is `https://opengeoforge-staging.invalid`.
Use that exact issuer and subject `workspace-demo` when delegating the workspace. A token
with workspace scopes alone confers no workspace membership. `reader` and `member` roles
are available for staging acceptance, and the token may read/render the three synthetic
reference layers. Local issuer claims are not a real identity provider, MFA or user login;
keeping this environment private is mandatory. Revoking a workspace assignment is enforced
by the Gateway on subsequent resource operations. Platform tokens expire, so protect the
signing key and keep lifetimes short. Integrating the owner's Keycloak is a future task.

## Operations, persistence and recovery

```bash
export OGF_RELEASE=$(git rev-parse HEAD)
docker compose -f compose.yaml -f compose.staging.yaml ps
python3 scripts/staging/check.py
bash scripts/staging/cache-status.sh # Redis and GeoWebCache capacity and availability
bash scripts/staging/down.sh # retains all volumes and all credentials
```

Use the same project/checkout on the same host. Before changing the reviewed SHA or
rebuilding, stop traffic and make an encrypted off-host copy of PostGIS (custom-format
`pg_dump` plus applicable roles/bootstrap), GeoServer configuration/data, the exact source
SHA and both private credential directories under `.local/`. Use the existing HomeLab
backup destination on another node and its restricted backup/restore procedure; this new
stack is not automatically included in that schedule yet. Redis and tiles are rebuildable.
`down.sh` never removes volumes. Do not run `down --volumes`, regenerate keys or use the
CI reset procedures on this retained environment. Keep copies encrypted and verify a
restore into a different isolated Compose project before trusting recovery. For rollback,
stop traffic and return to the last reviewed SHA only if the schema is unchanged; otherwise
restore into a new isolated project using matching sources. There are no inverse migrations.

The smoke check verifies the HTML clients, protected administration, catalogue and hidden
infrastructure routes. Gateway readiness also requires successful probes of the enabled
PostgreSQL roles and the configured GeoServer WMS renderer; see [Gateway health](../operations/production-readiness.md#gateway-health).
CI additionally uses real signed staging tokens, WMS and checks
container port mappings. CI exercises only its disposable Ubuntu stack, not the actual
HomeLab. No remote login, live capacity check, TLS edge change or off-host restore drill
is claimed. #26/#27 remain prerequisites for full production readiness under #28.
