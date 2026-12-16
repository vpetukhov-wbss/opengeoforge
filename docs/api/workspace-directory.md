# Platform workspace directory

The Gateway manages workspace metadata and lifecycle for one deployment. Administrative
requests require a verified bearer access token. When `AccessControl__TenantId` is set,
the token must carry the matching signed tenant. Use a separate `opengeoforge` database
per installation. The deployment operator owns its workspace data and database credentials.
Clients cannot choose a database or deployment through request fields or headers.

| Method and path | Scope | Success |
| --- | --- | --- |
| `GET /api/v1/admin/workspaces` | `ogf.admin.platform.read` | 200 with a bounded page |
| `GET /api/v1/admin/workspaces/{workspaceId}` | `ogf.admin.platform.read` | 200 with the workspace |
| `POST /api/v1/admin/workspaces` | `ogf.admin.platform.write` | 201 with the active workspace and its `Location` |
| `PUT /api/v1/admin/workspaces/{workspaceId}` | `ogf.admin.platform.write` | 200 with updated metadata and version |
| `POST /api/v1/admin/workspaces/{workspaceId}/pause` | `ogf.admin.platform.write` | 200 with the paused workspace and version |
| `POST /api/v1/admin/workspaces/{workspaceId}/resume` | `ogf.admin.platform.write` | 200 with the active workspace and version |

Grant both scopes to operators who need both capabilities. A Workspace Admin grant applies
to the specified workspace and provides no platform directory authority. The
[administrative context](access-control.md#administrative-access-context) reports the two
capabilities separately. The anonymous profile continues to serve the curated reference
catalogue and requires a secured deployment for administrative operations.

## Metadata, lifecycle and concurrency

Successful requests and responses with a body use `application/json`. Creation takes
`slug`, `displayName` and an optional `description`. The slug contains 1–64 lowercase
ASCII letters/digits with single separating hyphens and is unique across this directory,
including paused workspaces. Display names contain 1–120 characters and at least one
non-whitespace character. Descriptions allow up to 1000 characters, with tabs and line
breaks. Write bodies are limited to 16 KiB.

Each workspace has a database-assigned UUID `id`, a `metadata` object, an `active` or
`paused` state, a UUID `version` and UTC timestamps `createdAt` and `updatedAt`. Update
accepts the complete `metadata` object and current `version`. It can change the slug,
with the same permanent ID. Pause takes `version` for an active workspace, and resume
takes `version` for a paused workspace. Each accepted update or state change returns a
fresh version. Treat it as opaque and pass it back unchanged.

A list page has `workspaces` and a nullable `nextCursor`. Choose `limit` from 1 to 100
(default 50). Pass the previous `nextCursor` as `after` to continue by ascending workspace
ID. The cursor is exclusive and reflects live data. All responses are marked
`Cache-Control: no-store`. The [v1 OpenAPI document](headless-backend-service.md#openapi)
describes the request and response types.

| HTTP status | Problem code or meaning |
| --- | --- |
| 400 | Malformed request or `invalid-workspace-request` for validation failures |
| 401 / 403 | `authentication-required` / `access-denied` |
| 404 | `workspace-not-found` |
| 409 | `workspace-slug-conflict`, `workspace-version-conflict` or `workspace-state-conflict` |
| 413 / 415 | Body too large or unsupported media type |
| 429 | `request-budget-exceeded` |
| 503 / 504 | Directory unavailable / time budget exceeded |

After a version conflict, reload the workspace before deciding whether to retry. A repeated
create with the same slug returns 409. A second pause or resume with an old version
returns a version conflict. Repeating the operation with the current version after the
requested state has already been reached returns a state conflict. Rejected operations
leave the workspace and its audit history unchanged.

## Storage and deployment

Run the [database upgrade procedure](../development/spatial-database.md) before enabling
the directory. Migration `005` creates the directory in its own schema. Enable the
`WorkspaceDirectory` configuration alongside secured
[`AccessControl`](access-control.md).

| Setting | Meaning |
| --- | --- |
| `WorkspaceDirectory__Enabled` | Enables the directory database connection. Defaults to false. |
| `WorkspaceDirectory__Host` / `WorkspaceDirectory__Port` | Private PostgreSQL host and port. The port defaults to 5432. |
| `WorkspaceDirectory__PasswordFile` | Absolute path to the `opengeoforge_workspace_directory` credential file. |
| `WorkspaceDirectory__UseTls` | Defaults to true and verifies the server name and certificate. The disposable CI overlay uses its private network with TLS disabled. |

The directory role reads and changes workspace metadata and appends audit events.
The migration owner owns the schema, and PostgreSQL generates and protects the ID,
timestamps and version. The same transaction records the workspace change and the
`workspace.created`, `workspace.updated`, `workspace.paused` or `workspace.resumed` event
through [administrative audit](../development/administrative-audit.md). The resource and
workspace fields in each event use the permanent workspace ID. The actor comes from the
verified issuer and subject. Slugs and descriptive text stay in the directory.

Lifecycle changes apply to the directory record. Workspace membership and layer access
are specified in [#65](https://github.com/vpetukhov-wbss/opengeoforge/issues/65), and layer
administration and publication in [#66](https://github.com/vpetukhov-wbss/opengeoforge/issues/66).
This directory shares no storage or cache ownership with the curated reference layers.
