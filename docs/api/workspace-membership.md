# Workspace membership and layer grants

The Gateway binds each workspace member to the exact issuer and subject of a verified
access token. Use the issuer URL and opaque subject from the configured identity provider
when assigning access. The same subject from another issuer is a different identity.
Requests require the configured deployment tenant when the deployment sets one.

## Permission matrix

| Action | Required authority |
| --- | --- |
| List members and stored layer grants | `ogf.admin.platform.read`, `ogf.admin.platform.delegate`, or current Workspace Administrator membership with `ogf.admin.workspace.read` in the active workspace |
| Add or revoke a Workspace Administrator | `ogf.admin.platform.delegate` in an active workspace |
| Add or revoke an ordinary member | `ogf.admin.platform.delegate`, or current Workspace Administrator membership with `ogf.admin.workspace.write` in the active workspace |
| Grant or revoke one layer operation | Platform delegation and the matching signed operation scope, or active Workspace Administrator membership, workspace write scope, that operation scope, and the same current grant on the exact layer. Workspace Administrators manage the layer grants of ordinary members. |
| Discover, query, render or edit a workspace layer | Active membership in the owning workspace, the exact grant for that layer and operation, and its matching signed scope |

| Layer operation | Signed scope |
| --- | --- |
| `discover` | `ogf.layers.read` |
| `query` | `ogf.features.read` |
| `render` | `ogf.maps.read` |
| `edit` | `ogf.features.write` |

Platform and Workspace Administrator roles confer authority to manage access within
their scopes. Feature access requires its own grants. A platform delegate can seed a
Workspace Administrator's layer grants, and can assign a replacement administrator
after a workspace has none. Adding an ordinary member starts with zero layer grants.
Revoking membership also removes that member's grants. Adding the same identity again
creates a fresh member ID with an empty set of grants.

## Gateway API

All responses use `Cache-Control: no-store`. Successful responses with a body use
`application/json`. The two management lists take `limit` from 1 to 100 (default 50)
and `after` from the preceding response's `nextCursor`. Pages order by member ID.

| Method and path | Success |
| --- | --- |
| `GET /api/v1/admin/workspaces/{workspaceId}/members` | 200 with a page of members and their roles |
| `POST /api/v1/admin/workspaces/{workspaceId}/members` | 201 with the member ID and role. Body contains `issuer`, `subject` and `role` (`member` or `administrator`) |
| `DELETE /api/v1/admin/workspaces/{workspaceId}/members/{memberId}` | 204 after revoking membership |
| `GET /api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/grants` | 200 with a page of saved permissions grouped by member |
| `PUT /api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/grants/{memberId}/{operation}` | 204 after granting one operation |
| `DELETE /api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/grants/{memberId}/{operation}` | 204 after removing one operation |
| `GET /api/v1/workspace-layers/{layerId}/permissions` | 200 with the server-resolved workspace ID and the caller's effective permissions. Requires discover authority. |

Membership creation is replayable for an existing identity and role. To change the
role, revoke and add the membership with the new role. Grant and revoke requests
affect one operation at a time. Repeating an already applied grant or revocation returns 204
without another audit event when the member and layer still exist.

The Gateway returns 401 for missing or untrusted credentials and 403 for denied access.
Mutations can return a generic 404 for an unavailable member or layer within the
authorized workspace, and 409 for conflicting membership or a paused workspace. Storage
problems return bounded errors without connection or identity-provider diagnostics.

## Active directory and reference profile

Apply migration `006` before using the membership API with the directory enabled. The
directory role can maintain members and grants and read the private layer ownership
registry. The migration owner owns layer registration until the publication work in
[#66](https://github.com/vpetukhov-wbss/opengeoforge/issues/66). The registry records a
layer's stable ID and owning workspace. It does not publish private geometry, tiles or edits.

The current [administrative context](access-control.md#administrative-access-context)
includes platform delegation and up to 64 current active Workspace Administrator
assignments. The Gateway resolves workspace layer access on each request. When access
changes or a workspace pauses, subsequent checks use the new committed state even with
the same token. An operation that already passed authorization may finish in flight.
Anonymous and secured access to the three curated reference layers use their existing policy.

Membership and grant writes share the workspace lock with pause and resume. Each
successful change and its audit event commit together. The journal stores the verified
actor, opaque member or layer/member resource identifier, workspace ID, action and
correlation. Target issuer and subject stay in membership storage.
