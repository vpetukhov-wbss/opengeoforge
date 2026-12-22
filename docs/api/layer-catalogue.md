# Public reference-layer catalogue (v1)

This is the implemented #12 metadata contract, extended by [#14 access control](access-control.md). The Gateway runs without the reference
web/Expo application. See [ADR 003](../architecture/decisions/003_public-reference-catalogue.md)
for publication policy and the limits of the curated registry.

Source ownership is `Features/Catalog/{Endpoints,Rules,Filters,Errors}` and
`OpenGeoForge.Contracts/Catalog/{Models,Responses}`, with matching Catalog test folders.
The immutable models use named required initialization; `LayerBounds` is a readonly record
struct. This changes C# source namespaces/construction while preserving the HTTP payload
and generated client contract.

| Method/path | Success | Errors | Access |
| --- | --- | --- | --- |
| `GET /api/v1/layers` | `LayerListResponse`, granted layers in stable order | 400, 401, 403, 429, 500, 504 | Discovery scope and exact grants in secured mode; three CC0 layers in anonymous mode |
| `GET /api/v1/layers/{layerId}` | `LayerMetadata`, identical to its list entry | 400, 401, 403, 404, 429, 500, 504 | Discovery scope and exact layer grant in secured mode |
| `GET /openapi/v1.json` | Runtime-generated OpenAPI 3.1, API version `v1` | 500; unknown document names return 404 | Anonymous public contract |

Success is `application/json`; errors are `application/problem+json`. Responses use
`Cache-Control: no-store`; no ETag or conditional GET is implemented. Both catalogue
operations accept no query string. A present query string returns 400, including arbitrary
CQL, BBOX, pagination and tenant parameters. There is no unbounded spatial query here.
Unsupported catalogue methods return 405; unmapped application routes return 404.

## Metadata and coordinates

The list body is `{ "layers": [...] }`. Each entry has `id`, `title`, `description`,
`geometryType`, `crs`, `dimensions`, `bounds`, `delivery`, `permissions` and `attribution`.
The geometry-type enum contains `Point`, `LineString` and `Polygon`; numeric fields are
JSON numbers. Public IDs are lowercase ASCII slugs, 1–64 characters, start with a letter
and allow single hyphens between alphanumeric groups. They are case-sensitive.

| Public ID | Geometry | Bounds: west, south, east, north |
| --- | --- | --- |
| `reference-points` | Point | 23.3219, 42.6977, 23.3219, 42.6977 |
| `reference-lines` | LineString | 23.3209, 42.6972, 23.3229, 42.6982 |
| `reference-polygons` | Polygon | 23.3199, 42.6962, 23.3239, 42.6992 |

`crs` is `OGC:CRS84`: WGS 84 longitude then latitude in degrees; `dimensions` is 2.
`bounds` has named `west`, `south`, `east`, `north` fields in that CRS. A point envelope has
zero area. These are the reviewed extents of the hand-authored reference fixture, not
live extents, surveyed roads/parcels or service-availability claims. PostGIS remains the
canonical spatial source; its reference geometry is EPSG:4326, x=longitude/y=latitude.
No coordinates are transformed, repaired or rounded by this metadata slice.

Attribution contains the SPDX license `CC0-1.0` and the public fixture source URI. No SQL
table/view, workspace/store name, private host, credential or GeoServer admin URL is part
of the response.

`permissions` is `{ "discover": true, "query": false, "render": false, "edit": false }`.
`delivery` is `{ "geoJson": false, "wms": false, "wmts": false, "mvt": false }`.
These are the default flags when feature queries and WMS are disabled. The [bounded feature/identify
slice](feature-queries.md) enables GeoJSON publication with explicit `FeatureQueries:Enabled`
configuration. Effective `permissions.query` also requires the caller's query scope and layer
grant in secured mode. [WMS GetMap](wms.md) separately enables `delivery.wms` and the base
render capability through `Wms:Enabled`; effective `permissions.render` also needs the
render scope/exact grant in secured mode. WMTS/MVT remain false. These flags describe
configuration/access, not live availability. Private GeoServer/GeoWebCache alone does not enable public map delivery. Never add restricted
metadata to the anonymous reference profile. See [access control](access-control.md) for
caller filtering, deployment tenants, explicit CORS origins and bounded admission.

## Validation and errors

`LayerIdLengthRule`, `LayerIdFormatRule` and `NoCatalogQueryRule` use the shared
`IValidationRule<T>` / `ValidatingRule<T>` composition. The ID validator reports all failed
rules in registration order. After access checks, a valid but absent/unpublished ID receives the same safe 404.
In secured mode a missing exact layer grant returns 403 before ID lookup/validation.
Error `instance` contains the path only; query values and dependency exception details
are omitted. Errors include a `traceId` for diagnostics.

| Condition | Status/type | Extra contract |
| --- | --- | --- |
| Invalid ID or unsupported catalogue query | 400, `urn:opengeoforge:problem:invalid-request` | `errors.layerId` or `errors.query` contains rule messages |
| Unknown/unpublished valid ID | 404, `urn:opengeoforge:problem:layer-not-found` | Generic availability message |
| Unpublished OpenAPI document | 404, `urn:opengeoforge:problem:document-not-found` | Generic document message |
| Unmapped route/unsupported method | 404/405, standard HTTP problem type | `title`, `status`, `instance`, `traceId` |
| Unexpected application failure | 500, standard HTTP problem type | Generic title; no exception/connection detail |

These error contracts apply inside the application pipeline. Host filtering, malformed
HTTP and reverse-proxy/transport rejections are separate boundaries. Startup health
responses retain their dedicated existing contract.

## Run and generate a consumer

From the repository root, build/run with the pinned SDK:

```bash
dotnet run --project src/GeoGateway.Api --no-launch-profile --urls http://127.0.0.1:5080
```

In another terminal:

```bash
curl --fail http://127.0.0.1:5080/api/v1/layers
curl --fail http://127.0.0.1:5080/api/v1/layers/reference-points
curl --fail http://127.0.0.1:5080/openapi/v1.json
```

Run the C# quality gate and, separately, the generated-client check:

```bash
bash scripts/quality-gate.sh
bash scripts/ci/verify-openapi-client.sh
```

The second command requires Node 24/npm and a free loopback port 5089. It starts/stops its
own Production-mode Gateway, exports the actual OpenAPI document to `artifacts/openapi`,
installs the lockfile with scripts disabled, generates types, compiles strict TypeScript
and runs `openapi-fetch` against list/details and typed 400/404 errors. Compile-only
negative checks reject writes, missing path parameters and arbitrary query input.
Generated declarations/build output are ignored; no copied DTOs or Expo/web runtime are
required. The API build/container never invokes npm or depends on this consumer project.

The dev-only tools are pinned to openapi-typescript 7.13.0, openapi-fetch 0.17.0 and
TypeScript 5.9.3 (the generator's supported `^5.x` peer range). CI pins Node 24.23.0.
Microsoft.AspNetCore.OpenApi 10.0.16 matches the .NET 10 runtime and test packages.
References: [ASP.NET OpenAPI generation](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0),
[generator CLI](https://openapi-ts.dev/cli), [typed fetch](https://openapi-ts.dev/openapi-fetch/).

The private-stack CI also compares HTTP metadata against actual PostGIS `ST_Extent`,
geometry type, SRID, dimensions and source/license after the migration/GIS lifecycle checks.
The [feature-query acceptance](feature-queries.md) covers spatial reads, and the [reference map](../development/browser-map.md) exercises the Gateway in a browser.
