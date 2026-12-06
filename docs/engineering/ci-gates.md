# Pull request verification gates

Every pull request and push to `main` runs these existing, deliberately stable checks:

| Workflow / job | Required evidence |
| --- | --- |
| Repository hygiene / `required-files` | Foundation files, SHA-verified actionlint workflow validation and shell syntax |
| Gateway foundation / `verify` | Pinned SDK restore, Release build, HTTP contract/startup tests, full solution formatting and whitespace |
| Development stack / `verify-stack` | Compose validation, real PostGIS/GeoServer/GWC/Redis startup/recreation, spatial migration/role/index checks, repeatable reference publication/rendering/drift recovery, plus a non-root Gateway in the private network |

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
Compose DNS from the existing Alpine Redis container. Startup polling has a bounded
deadline; a responding server with an unexpected JSON contract fails immediately. Gateway
host filtering is explicitly set to the private `gateway` hostname in this CI profile.
No Docker socket or credentials are mounted into the Gateway.

The [GeoServer reference checks](../development/geoserver-reference.md) also retain bounded
synthetic render PNGs and a sanitized catalog snapshot for seven days. They verify actual
read-only PostGIS rendering, WMS axis order and catalog drift/restart recovery on the private
network. They do not expose a public map route or verify GeoWebCache grid/quotas/invalidation.

This verifies deployment connectivity and actual process/HTTP behavior. **The Gateway's
readiness remains a startup check, not a PostGIS dependency check.** It does not yet execute
feature queries against PostGIS; [schema/role acceptance](../development/spatial-database.md)
is checked separately, and public feature slices remain #12–#16. This smoke check must not be presented as the completed spatial-query acceptance
scenario. The CI Dockerfile/overlay are not a production deployment architecture.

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

The #8 implementation PR records both a deliberately failing HTTP-contract run on its
isolated feature branch and a passing run after the original test expectation is restored.
The negative proof changes no production code or `main` and must never be merged in that
temporary state. No failing expectation, bypass flag or skipped test belongs in the final diff.

## Rollback

Revert the CI implementation commit(s). There is no application data/schema migration.
Retain the original check names or coordinate any required-check ruleset changes separately;
do not disable a failing gate merely to obtain a green status.
