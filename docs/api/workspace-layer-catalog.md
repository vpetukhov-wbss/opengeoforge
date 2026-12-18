# Workspace layer catalogue

The Gateway registers a layer's immutable workspace ownership and source profile,
stores editable display settings, and controls when the metadata appears in the
workspace catalogue. Apply migration `007` and use the secured
[`WorkspaceDirectory` configuration](workspace-directory.md#storage-and-deployment).

## Routes and authorization

| Method and path | Authority | Success |
| --- | --- | --- |
| `POST /api/v1/admin/workspaces/{workspaceId}/layers` | `ogf.admin.platform.write` and `ogf.admin.platform.delegate` | 201 with a draft entry and version |
| `GET /api/v1/admin/workspaces/{workspaceId}/layers` | Active Workspace Administrator, `ogf.admin.workspace.read` and exact Discover authority for each returned layer | 200 with a bounded page |
| `GET /api/v1/admin/workspaces/{workspaceId}/layers/{layerId}` | The same read authority on the selected layer | 200 with its profile, settings, state and version |
| `PUT /api/v1/admin/workspaces/{workspaceId}/layers/{layerId}` | Active Workspace Administrator, `ogf.admin.workspace.write` and exact Edit authority | 200 with new settings and version |
| `POST /api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/publish` | The same write authority | 200 with published state and version |
| `POST /api/v1/admin/workspaces/{workspaceId}/layers/{layerId}/withdraw` | The same write authority | 200 with draft state and version |
| `GET /api/v1/workspaces/{workspaceId}/layers` | Active membership, signed `ogf.layers.read`, exact Discover grant per layer | 200 with a bounded page of published `LayerMetadata` entries |
| `GET /api/v1/layers/{layerId}` | For a workspace layer, the same discovery authority | 200 with its published `LayerMetadata` |

Discover authority requires a signed `ogf.layers.read` scope and the layer's Discover
grant. Edit authority requires `ogf.features.write` and that layer's Edit grant. See the
[membership and grant API](workspace-membership.md). Registration assigns ownership
and starts the catalogue entry in draft. A platform delegate grants the new layer's
Discover and Edit permissions to the selected administrator through the membership
API. Registration itself confers no membership or data grants.

Lists accept `limit` from 1 to 100 (default 50). Use the preceding `nextCursor`
as `after`. The cursor is an exclusive layer ID and the response reflects current
committed entries in layer ID order. Responses use `Cache-Control: no-store`.
The original `GET /api/v1/layers` continues to list the curated reference layers.

## Profile, settings and version

Registration takes `layerId`, `profile` and `settings`. The globally unique layer ID
uses the standard lowercase catalogue format. The three reference IDs are reserved.
On upgrade, an existing ownership record can receive its initial profile within the
same workspace. Its existing grants are retained, and its catalogue entry starts as draft.

- `profile.geometryType` accepts `Point`, `LineString` or `Polygon` in the 2D profile.
- `profile.sourceCrs` is the declared source CRS, `EPSG:4326` or `EPSG:3857`.
  `profile.bounds` always uses CRS84 longitude and latitude. Supply ordered coverage
  inside world bounds. Line coverage needs a positive span and polygon coverage needs
  a positive span in both directions. No coordinates are transformed at registration.
- `profile.attribution` carries a bounded license label and an HTTPS citation URL.
  Supply a source safe to disclose to discover-authorized readers. The Gateway stores
  the citation as metadata.
- `settings` contains `title`, `description`, `color` and `opacity`. Title has 1–120
  characters and description has at most 1000. Color uses six hexadecimal digits
  after `#`, and opacity ranges from 0 to 1.

An update replaces `settings` with the supplied object and requires the current
`version`. Publish and withdraw take the current `version` only. PostgreSQL generates a
new opaque UUID for each accepted change. Reload after a stale version, which returns
409. A duplicate registration or repeat state transition with the current version also
returns 409. A wrong-workspace or unauthorized request is denied without providing
the other workspace's layer metadata. A paused workspace prevents discovery and writes.

## Publication boundary

Publication controls catalogue metadata for active, discover-authorized workspace
members. Withdrawal removes it from their list and detail. The Gateway uses the same
typed `LayerMetadata` contract as the curated reference catalogue, with Discover enabled
and each private delivery flag disabled. The effective permissions endpoint describes
the caller's grants. The catalogue's delivery flags describe the operations available
through the Gateway. Settings persist for the administration UI.
Private map and feature delivery require an implemented source adapter and depend on
the rendering, edit and staged data work in [#15](https://github.com/vpetukhov-wbss/opengeoforge/issues/15),
[#21](https://github.com/vpetukhov-wbss/opengeoforge/issues/21) and
[#67](https://github.com/vpetukhov-wbss/opengeoforge/issues/67).

The database serializes layer writes with membership changes and workspace pause on
the workspace row. The same transaction records the catalogue mutation and its
administrative audit event using the stable layer ID. Profile and ownership are immutable
through the runtime role once created.
