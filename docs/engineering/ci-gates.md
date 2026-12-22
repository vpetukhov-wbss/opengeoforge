# Pull request verification gates

GitHub Actions runs the following checks on pushes to `main` and applicable pull requests:

| Workflow / job | Required evidence |
| --- | --- |
| Repository hygiene / `required-files` | Foundation files, SHA-verified actionlint workflow validation and shell syntax |
| Gateway foundation / `verify` | Pinned SDK restore, Release build, HTTP/OpenAPI/startup tests, full solution formatting, plus a generated strict TypeScript client executed against an independent Gateway |
| Development stack / `verify-stack` | Compose validation, real PostGIS/GeoServer/GWC/Redis lifecycle, spatial migration/role/index checks, repeatable reference rendering/cache recovery, plus secured non-root Gateway contracts, real JWT user/service and negative access/rate checks, and actual PostGIS metadata/queries, browser-map and administration acceptance |
| HomeLab staging / `verify-staging` | Private staging startup, generated web clients, signed identity checks, WMS, network isolation and restart |

Keep the workflow/job names stable when extending checks. This change defines failing or
passing check runs; it does not change repository branch-protection rules or grant itself
administration permissions. Select these checks in repository rulesets if they are to be
enforced by GitHub as merge requirements. Green CI alone is not production-readiness approval.

## Backend gate and diagnostics

Run the same backend entrypoint locally with the SDK pinned by `global.json`:

```bash
bash scripts/quality-gate.sh
```

The script stops at the first failed command; restore/build/test/format errors cannot be
silently treated as success. Tests write unique TRX reports under `artifacts/test-results`.
GitHub Actions uploads those reports even when tests fail and retains them for seven days.
Restore/build failures may produce no TRX: their diagnostic source is the failed step's log.
Generated reports are ignored by Git and excluded from Docker build context.

The same workflow then runs `bash scripts/ci/verify-openapi-client.sh` with pinned Node 24.
It generates declarations from the actual `/openapi/v1.json`, compiles a strict TypeScript
consumer and exercises catalogue/feature contracts plus the WMS binary-response option and
typed validation/unavailable errors against its own
loopback Gateway. The check fails if generation, negative compile checks, compilation or
HTTP consumption fails. OpenAPI JSON, generated declarations and bounded Gateway diagnostics
are retained with the TRX artifact for seven days. The API/container has no npm dependency;
see the [catalogue contract](../api/layer-catalogue.md) for reproduction and tool versions.

`actionlint` 1.7.12 checks workflow structure and expressions, including context availability.
Its archive checksum is verified before execution. ShellCheck integration is explicitly
disabled for that check; shell entrypoints receive `bash -n` / `sh -n` syntax checks instead.
No ShellCheck coverage is claimed. Existing checkout/setup and artifact actions use exact
commit SHAs, and workflows retain `contents: read` with persisted Git credentials disabled.

## Private PostGIS / Gateway deployment smoke check

The CI job uses a unique `opengeoforge-ci-<run>-<attempt>` Compose project, random ephemeral
secret files and new named volumes. It never uses an external/developer database address or
production credential. `scripts/ci/verify-private-stack.sh` refuses other project-name
prefixes before starting any containers; do not invoke it against a real environment.

The job first runs the development stack's PostGIS, GeoServer/embedded GWC, authentication,
private-port and persistence checks. Then the CI-only `compose.ci.yaml` overlay builds the
Gateway using digest-pinned .NET SDK/runtime images and starts it under the `app` user.
All four services remain on the internal network with **no host port mappings**.

The probe checks a PostGIS SRID query and sends real HTTP requests to the Gateway through
Compose DNS from the existing Redis/GeoServer containers. Bearer headers use stdin;
only public JWKS and the query secret are mounted in the Gateway. Startup polling has a bounded
deadline; a responding server with an unexpected JSON contract fails immediately. Gateway
host filtering is explicitly set to the private `gateway` hostname in this CI profile.
No Docker socket or credentials are mounted into the Gateway.

The [GeoServer reference checks](../development/geoserver-reference.md) also retain bounded
synthetic render PNGs and a sanitized catalog snapshot for seven days. They verify actual
read-only PostGIS rendering, WMS axis order and catalog drift/restart recovery on the private
network. The [tile-cache checks](../development/tile-cache.md) exercise bounded warming,
allowlist rejection, actual quota eviction, restart and tile-volume loss/rebuild. These
remain private infrastructure checks. Separate [Gateway WMS acceptance](../api/wms.md)
compares public-route PNG pixels with those private fixtures, both WMS versions, geographic
axis controls and projected rendering. Its synthetic PNGs and sanitized evidence are
retained for seven days as `wms-gateway-evidence`.

This verifies deployment connectivity and actual process/HTTP behavior. The administrative
audit gate stops its disposable PostgreSQL container, waits for readiness to return 503
while liveness remains 200, restarts PostgreSQL and requires readiness to recover before
reading committed audit records. A separate GeoServer gate stops the private renderer,
checks readiness 503 and liveness 200 from Redis, restarts the renderer and verifies readiness
recovers. The same check verifies the [private cache report](../operations/production-readiness.md#private-cache-status) during GeoServer and Redis outages, including recovery, actual quota and maxmemory settings, null metrics for unavailable services and Gateway readiness during Redis failure. The HomeLab staging gate runs the read-only operator command. Public health responses contain only the service name and status. Catalogue entries are
compared against PostGIS extents/geometry/provenance. [Feature acceptance](../api/feature-queries.md)
checks real geometry, publication filtering, pagination, vertex budgets, parallel reads and
database lock timeout/recovery. [Access acceptance](../api/access-control.md) exercises
real RS256 user/service tokens, wrong audience/expiration, tenant/layer/scope denial,
all feature route forms and exhausted caller rate budgets. The backend gate separately
checks the actual WMS route, bounded known/unknown-size renderer bodies, native HTTP
cookie/redirect behavior, concurrency and endpoint cancellation/recovery. Sanitized
evidence contains no keys or bearer tokens. Public WMTS/MVT remains #17. This overlay is not a production deployment architecture.

On failure the workflow records container state and bounded Gateway logs. It does not upload
secret files, database volumes or raw dependency logs. Cleanup always targets the uniquely
named CI project and includes `compose.ci.yaml`, so the Gateway is removed as well. CI alone
uses `down --volumes`; ordinary development shutdown remains data-preserving.

## Before moving a task to Done

1. Link the implementation PR to its issue and demonstrate all applicable acceptance criteria.
2. Verify all relevant checks on the latest head/merge candidate; investigate failures.
3. Review the diff, update affected documentation and state migration/rollback requirements.
4. Report the exact platform, checks not run and residual limitations. Native/mobile, security,
   performance, recovery and release gates are required separately when those risks apply.
5. Keep the issue In Review until the change is accepted/merged; opening a PR is not completion.

## Rollback

Revert the CI implementation commit(s). There is no application data/schema migration.
Retain the original check names or coordinate any required-check ruleset changes separately;
do not disable a failing gate merely to obtain a green status.
