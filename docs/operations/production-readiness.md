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
The public health response remains unchanged. Broader capacity metrics, tracing, alerts
and durable job monitoring remain open under #26/#68. No production readiness or recovery
SLA is implied.

## Private cache status

From an existing, dedicated staging checkout run:

```bash
bash scripts/staging/cache-status.sh
```

This operator-only command returns a JSON report, with separate UTC observation times,
probe durations and status for Redis and GeoWebCache. It uses the existing internal
Compose clients; the Gateway receives neither Docker access nor Redis/GeoServer
administrator credentials. The command performs no cache writes or provisioning.

- Redis: authenticated PING, used memory and configured maxmemory in bytes. A zero
  maxmemory reports degraded because no explicit limit is configured.
- GeoWebCache: authenticated private reference-workspace WMTS capabilities with at least one tile layer, effective quota enabled
  and global quota bytes, and available/total bytes on the tile-store filesystem. A disabled
  or missing quota, or zero filesystem free space, reports degraded. Filesystem capacity
  includes other files on the same filesystem and is **not** GWC's accounted tile usage.
  The probe does not request or seed tiles and does not prove cache hit rates or eviction.

A failed probe reports unavailable with null metrics, without raw response text or
dependency diagnostics. The failed stage is a fixed name, not upstream error text.
Exit status is zero only when both services are healthy. During startup/recovery, use
`bash scripts/staging/cache-status.sh --wait-timeout 75` to wait for an actual healthy
observation; on timeout the last observation is returned unchanged. Gateway and GeoServer
startup may precede the embedded GWC catalog being available. The operation has bounded
per-probe timeouts but a final probe may finish after the polling deadline.
The report is an on-demand observation, not a periodic collector or an alert.
Monitor trends and investigate degraded/unavailable components through the private
operator tools; do not infer availability from an old report. Redis is not currently
a Gateway runtime dependency and public WMTS delivery is not implemented, so these checks
do not modify Gateway liveness or readiness.

The disposable development-stack gate observes both healthy services, GeoServer stopped
with Redis still reachable, and Redis stopped with GeoWebCache and Gateway still ready;
it checks recovery and missing metrics. The dedicated staging CI also exercises the
operator command. No external service endpoints or public status API are added.

## Operations
- [ ] Health endpoints work.
- [ ] Metrics/logs/traces are available.
- [ ] Disk/DB/5xx/latency/backup alerts exist.
- [ ] Rollback procedure is documented.

The implemented [Gateway access-control contract](../api/access-control.md) supplies
per-process admission and identity/layer tests. These deployment checkboxes remain open
until the actual release environment supplies evidence; CI is not production approval.
