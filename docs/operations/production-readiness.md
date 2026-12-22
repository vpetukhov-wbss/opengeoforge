# Production Readiness Checklist

A release is not production-ready if any required gate fails.

## Security
- [ ] GeoServer admin/REST is private.
- [ ] PostgreSQL and Redis are private.
- [ ] No default credentials.
- [ ] Secrets are not committed.
- [ ] Render DB user is read-only where possible.
- [ ] Public filters are validated/allowlisted.
- [ ] Rate/resource limits are configured and capacity-tested for the deployment.
- [ ] JWT issuer/audience/key rotation, exact layer grants and configured tenant are verified.
- [ ] Private data adapters enforce storage isolation; the reference schema alone is insufficient.

## Data
- [ ] Geometry type/SRID constraints exist.
- [ ] Required spatial indexes exist.
- [ ] Backups are current.
- [ ] Restore has been tested.
- [ ] Destructive migrations have rollback/approval.

## Rendering
- [ ] GeoServer and extensions use compatible versions.
- [ ] Representative WMS/WMTS/MVT tests pass.
- [ ] GeoWebCache quota is enabled.
- [ ] Cache invalidation behavior is tested.

## Application
- [ ] AuthN/AuthZ tests pass.
- [ ] GeoJSON contract tests pass.
- [ ] Optimistic concurrency is tested.
- [ ] Audit records are created for edits.
- [ ] Unbounded requests are rejected.

## Gateway health

`/health/live` reports process liveness. `/health/ready` requires completed startup and
successful probes of the configured feature-query, workspace-directory and optional audit
reader PostgreSQL roles. A disabled role is not a dependency. Each probe reuses its
existing Npgsql data source and executes a fixed, zero-row SELECT against a representative
relation. This checks connectivity, authentication and basic read access; it does not
validate every permission, table, write path or spatial result.

The Gateway probes at five-second intervals with a four-second cancellation budget,
without overlapping cycles. HTTP health requests only read the latest aggregate result;
no database work is triggered by traffic to the anonymous health endpoint. Readiness is
unhealthy until the first successful probe, after a failed cycle or after 20 seconds
without a fresh successful sample. Failures and recoveries log only a generic transition,
never connection details or exception messages. HTTP 503 is not a reason to restart a
live process during a database outage. Inspect protected service logs and the database
from the private network, then wait for the next successful probe.

CI and HomeLab staging enable `Wms:ReadinessEnabled` alongside `Wms:Enabled`.
The Gateway makes a fixed 1x1 PNG request for the synthetic reference-points layer using
its existing WMS renderer and bounded response validation. This tests the configured
GeoServer render path, not geometry correctness or every layer. The probe runs every
15 seconds with the configured render timeout (1–10 seconds). Missing, failed or
older-than-45-second samples make readiness unhealthy; HTTP health requests do not
trigger renderer calls. Other environments opt in explicitly.

The disposable CI stack tests actual PostgreSQL and GeoServer stops and recoveries.
The public health response remains unchanged. GeoWebCache/Redis health, capacity metrics,
tracing, alerts and durable job monitoring remain open under #26/#68. No production
readiness or recovery SLA is implied.

## Operations
- [ ] Health endpoints work.
- [ ] Metrics/logs/traces are available.
- [ ] Disk/DB/5xx/latency/backup alerts exist.
- [ ] Rollback procedure is documented.

The implemented [Gateway access-control contract](../api/access-control.md) supplies
per-process admission and identity/layer tests. These deployment checkboxes remain open
until the actual release environment supplies evidence; CI is not production approval.
