# ADR 003: Explicit publication of reference-layer metadata

Subsequent decision: [ADR 005](005_layer-access-control.md) adds the shared caller/layer policy
and request admission; the original publication/storage boundaries below remain in force.

Status: implementation decision for the #12 reference catalogue; [ADR 004](004_bounded-reference-queries.md) extends capabilities with opt-in synthetic feature queries.

## Decision

Publish only the three hand-authored CC0 reference layers through a curated, immutable
Gateway registry. Public IDs are `reference-points`, `reference-lines` and
`reference-polygons`, independent of database, rendering-view, workspace and store names.
The list/detail slices share typed transport contracts. They require neither a frontend
nor a database/GeoServer call to answer a metadata request.

The registry describes publication intent and reviewed reference coverage. It is not a
live data inventory, availability probe or dynamically calculated extent. CI compares its
geometry types, dimensions, coverage and attribution with the actual migrated PostGIS
fixtures. A change to those fixtures must update and verify the publication contract.

Public metadata envelopes use OGC:CRS84: WGS 84 longitude/latitude degrees. The stored
reference geometry remains 2D EPSG:4326 with x=longitude/y=latitude. This mapping changes
no coordinates and performs no geometry transformation or repair.

## Reason and alternatives

A GeoServer or database catalog scan would conflate private infrastructure with public
publication policy. It could also expose new tables/layers without a deliberate decision.
A mutable catalog database/admin API would introduce persistence, writes and permissions
before they are required. The explicit three-layer registry meets this slice's scope and
fails its acceptance check if it drifts from the fixture.

## Permissions and limits

Only anonymous synthetic metadata discovery is enabled. Query, rendering and edit
permissions are false, as are all public delivery capabilities. Existing private WMS/WMTS
support does not imply a public Gateway route. There is no tenant/private catalog or
authentication implementation in this decision; #14 must enforce caller/layer policy
before any restricted metadata or spatial data is published. Future data/map slices must
enforce their own permissions; reading catalog flags is not authorization.

This registry must be revisited before mutable datasets, dynamic extents, restricted
layers or tenant publication are introduced. Such requirements cannot be satisfied by
adding private data to this anonymous list.

The list is bounded to three records. IDs contain at most 64 ASCII characters. Query
strings are rejected by a named validation rule. API and OpenAPI responses use `no-store`;
tenant-aware caches/conditional responses remain #18. Browser cross-origin access requires
a separate explicit origin policy; no credentialed wildcard CORS is installed.

## Contract and rollback

Publish a runtime-generated OpenAPI 3.1 document named `v1`, with only the implemented
application operations. The document uses a relative root server URL, never a request
host or private service address. A separate generated TypeScript client compiles and
executes against a loopback Gateway; it is not a backend runtime dependency.

See the [catalogue contract](../../api/layer-catalogue.md). Rollback is a source revert;
there is no schema/data migration, production deployment or private infrastructure change.
