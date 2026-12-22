# Platform service status and admission limits

These read-only operations are the first slice of #68.

| Route | Response |
| --- | --- |
| `GET /api/v1/admin/services` | `PlatformServicesResponse` |
| `GET /api/v1/admin/limits` | `PlatformLimitsResponse` |

Both require a valid bearer token with the exact `ogf.admin.platform.read` scope and the
configured signed deployment tenant. Workspace administration, platform write or delegation
alone do not authorize either route. Success and errors use `Cache-Control: no-store`;
missing credentials receive 401 and insufficient rights receive 403. The OpenAPI document
defines the typed responses. Neither operation performs database or renderer I/O.

## Service observations

The fixed service list contains `gateway`, `postgres`, `geoserver`, `geowebcache` and `redis`.
`collectedAt` is the UTC response collection time. Each entry contains a service ID, state,
whether that dependency is required for Gateway readiness, the last real UTC
`observedAt` and `probeDurationMilliseconds` (when measured). Missing values are null.

| State | Meaning |
| --- | --- |
| `healthy` | A fresh successful probe, or the responding Gateway itself |
| `unhealthy` | A fresh failed probe |
| `stale` | A previous probe exists but exceeds its freshness window |
| `not-configured` | This instance does not have the applicable readiness probe enabled |
| `unknown` | No observation yet, or no Gateway collector |

PostgreSQL represents the aggregate of the configured feature-query, workspace-directory
and optional audit reader roles. Its freshness window is 20 seconds. GeoServer represents
the fixed WMS reference render probe (45 seconds). The Gateway entry means the current
process can respond, not that every dependency is ready. Timestamps are for observations,
not uptime, and probe durations are not user request latency.

Redis and GeoWebCache remain unknown in this API until an authenticated and freshness-aware
collector supplies their measurements. The private operator cache report is separate.
The anonymous aggregate health endpoints retain their existing contract and never expose
service detail.

## Limits

The limits response reflects the current instance's validated `AccessLimits` values:
caller/global requests per minute, request/query/caller-query concurrency and request
timeout. The configured WMS render timeout is returned only when WMS is enabled.
These are configured ceilings, not observed capacity or remaining quota. They are
not cluster-wide limits. There is no write operation; no runtime configuration mutation,
audit event, database migration or durable job action is introduced.

Deployment metrics, utilization, persistent operational history, alerts, durable jobs
and platform limit mutations remain separate pending work. Reverting the implementation
removes these two read-only routes without changing stored data.
