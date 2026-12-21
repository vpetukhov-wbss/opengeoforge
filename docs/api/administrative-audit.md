# Administrative audit read API

This read-only slice of #68 and #67 exposes the durable administrative journal from #63.
It does not invent service health, telemetry, data-job progress or failed-operation events
that have not been recorded by a workflow.

| GET route | Required signed scope and authority |
| --- | --- |
| `/api/v1/admin/audit` | `ogf.admin.platform.read` for the configured deployment. Includes all platform and workspace events. |
| `/api/v1/admin/workspaces/{workspaceId}/audit` | `ogf.admin.workspace.read` and an exact live administrator assignment for the selected active workspace. |

Both routes accept `limit=1..100` (default 50) and optional `before` (exclusive positive
64-bit decimal event ID). Return `entries` newest ID first and nullable `nextBefore`.
The event ID and cursor are JSON **strings** so JavaScript does not lose bigint precision.
The returned fields are recorded UTC time, event ID, verified issuer and subject, action,
resource ID, optional workspace ID, outcome and correlation ID. No payloads, settings,
credentials or free-form messages are queried. All responses are no-store.

Unauthenticated/wrong token → 401; missing scope, wrong tenant, unknown workspace or
missing/revoked/paused workspace assignment → 403. Invalid page → 400. Unconfigured
reader or unavailable storage → 503; storage timeout → 504. Platform write/delegation alone
does not confer journal read. Workspace authorization and journal read share one
repeatable-read snapshot so another scope's records cannot appear. A new request after
committed revocation or pause is denied. Pagination reads current committed state per request.

## Deployment

Run `scripts/dev/init.py`, recreate PostgreSQL with the additional `audit_api_password`
secret, then run `scripts/db/bootstrap.sh` and `scripts/db/migrate.py` as usual. Migration
008 grants the separate read-only `opengeoforge_audit_api` login only the workspace/member
columns required to verify authorization, and it inherits audit read, never audit write.
The existing directory login remains append-only for audit. Configure
`WorkspaceDirectory__AuditReaderPasswordFile` with the distinct credential file; absent
configuration returns 503 for authorized callers. The connection uses the same configured
PostGIS host, port and TLS policy as the directory. Both CI and private staging mount it.
Existing migration checksums 001–007 are unchanged.

The Expo web client renders real pages in both administration scopes, with search and
outcome filters over **loaded pages**, a load-more action, refresh and event details.
No fake counts, job activity or example identities are injected. If access is denied,
previously cached rows are not rendered. The full import/export, telemetry, service limits
and durable job features remain open until their dependencies are implemented.
