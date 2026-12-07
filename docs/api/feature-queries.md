# Bounded reference GeoJSON queries (v1)

Issue #13 adds real PostGIS-backed reads under `Features/FeatureQueries` with matching
Contracts and test folders. Only the three explicitly published synthetic CC0 layers are
eligible. The default profile is anonymous reference data; [access control](access-control.md)
adds signed user/service identity, operation scopes, exact layer grants and an optional
deployment tenant. The reference schema is not a private multi-tenant store.
See [ADR 004](../architecture/decisions/004_bounded-reference-queries.md).

| Method/path | Result | Parameters |
| --- | --- | --- |
| `GET /api/v1/features/{layerId}` | GeoJSON FeatureCollection | Required `bbox`; optional `limit`, `name`, `cursor` |
| `GET /api/v1/features/{layerId}/{featureId}` | GeoJSON Feature with a stable UUID ID | No query parameters |
| `GET /api/v1/identify/{layerId}` | GeoJSON FeatureCollection | Required `bbox`, `longitude`, `latitude`, `radiusMeters`; optional `limit`, `name`, `cursor` |

Success uses `application/geo+json`. Every response uses `Cache-Control: no-store`; errors
use correlated `application/problem+json`. There are no writes, ETags, conditional reads,
CQL/ECQL, SQL expressions or client-selected fields/CRS. Cross-origin access requires
explicit configured origins and never supplies an authorization grant.

## Query contract and limits

| Input/budget | Policy |
| --- | --- |
| `layerId` | Existing case-sensitive lowercase ASCII slug, 1–64 characters; explicit three-layer registry |
| `featureId` | Canonical hyphenated UUID; unknown and unpublished features return the same 404 |
| `bbox` | `west,south,east,north`, four finite invariant-culture numbers; longitude/latitude degrees; at most 160 characters |
| Bounds | Longitude within ±180, latitude within ±90; west < east, south < north; each span at most 1 degree; split antimeridian queries |
| `limit` | Integer 1–100, default 20; no offsets or unbounded totals |
| `name` | Optional exact case-sensitive value, 1–200 characters, non-whitespace, no control characters; quotes/SQL-looking text remain literal bound values |
| Identify | Finite longitude/latitude inside bbox; required geodesic radius 1–500 metres; PostGIS geography, not degree distance |
| Cursor | At most 104 characters; returned by the exact normalized layer/operation/bbox/limit/name/location query |
| Query keys | Case-sensitive allowlist, one value each; unknown/repeated keys rejected; any single value at most 512 characters |
| Result geometry | At most 10,000 vertices across the entire returned page, including polygon closures and holes; detail uses the same budget |
| Work | At most `limit + 1` candidate rows; no count query; 2-second SQL statement, 500-ms lock, 3-second driver command, 5-second linked query-I/O deadline; at most 8 pooled connections |

List/identify select features intersecting bbox (including its boundary), then return their
whole geometry. They do not clip geometry. Identify additionally requires `ST_DWithin`
on WGS 84 geography; bbox restricts the search even if the radius extends beyond it.
Both use ascending UUID order, **not nearest-first**. Reduce the limit or narrow the
query after a vertex-budget error; the service never simplifies, silently omits or emits a
partial page as success. The lookahead row is not serialized or charged to the returned
page's vertex budget. Client cancellation propagates through database and secret-file I/O;
deadline cancellation has a bounded driver cancellation/cleanup allowance (up to 1 second).
There are no automatic retries.

`nextCursor` is a nullable RFC 7946 foreign member on FeatureCollection. A non-null value
continues strictly after the last returned UUID. Its version, SHA-256 query fingerprint and
UUID are a continuation hint, not a signature, credential, row permission or stable snapshot.
Callers can construct a hint to skip ahead within the same bounded query. Changes between
pages are visible under ordinary PostgreSQL statement snapshots; future mutable/private
publication requires a separate consistency and authorization decision.

All runtime predicates are named `IValidationRule<T>` implementations composed through
`ValidatingRule<T>`. Schema annotations describe the generated contract. Framework scalar
binding failures also return HTTP 400 Problem Details, without requiring the same validation
message/type as successfully bound values rejected by the composed rules.

## Geometry and source policy

Native PostGIS `geometry(Point|LineString|Polygon,4326)` is canonical, strictly 2D and
nonempty. Output uses `ST_Transform(geom,4326)`, `ST_ForcePolygonCCW`, then
`ST_AsGeoJSON(...,17,0)`: longitude first, no legacy `crs`, counterclockwise shells and
clockwise holes. Seventeen decimal places avoid deliberate display rounding. Coordinates
are not simplified, snapped or repaired. `ST_SetSRID` appears only when constructing a
known-CRS identify point; it never replaces reprojection of source data.

These reference tables intentionally reject multipart, GeometryCollection, empty, Z/M,
invalid and mismatched-SRID inputs. The general GeoJSON standard allows more geometry
types, but this publication profile does not invent or silently flatten them. CI proves the
storage rejection policy and real HTTP hole preservation/winding. Supporting a multipart
layer requires an explicit canonical schema, publication mapping and contract extension.

The `api_reference.reference_*` security-barrier views expose only source
`opengeoforge.synthetic.v1` with CC0-1.0, known SRID/dimensions/axis metadata. Other sources
in the same base table are hidden from list, detail and identify. Public IDs map to three
constant view names after registry lookup; all data values use Npgsql parameters. This
boundary is a source publication decision, not row-level tenant authorization. Keep the
reserved synthetic source dedicated to reviewed fixtures.

The API returns only `id`, `geometry`, and `properties.name`/`properties.version`, plus
mandatory GeoJSON `type`. UUID versions describe the observed data; edit/concurrency/audit
APIs remain #21. Provenance is available through the existing layer metadata contract.

## Configuration and availability

Feature queries default to disabled. The Gateway still serves metadata/OpenAPI without
PostGIS, and valid reference feature requests return 503. Configure the following inside
a deployment that can reach its private database:

| Setting | Meaning/default |
| --- | --- |
| `FeatureQueries__Enabled` | Explicit opt-in; default `false` |
| `FeatureQueries__Host` | Required single private database host when enabled |
| `FeatureQueries__Port` | 1–65535; default 5432 |
| `FeatureQueries__PasswordFile` | Absolute existing secret-file path, 1–256 bytes; readable by the API account |
| `FeatureQueries__UseTls` | Default `true`: Npgsql VerifyFull; `false` only for an explicitly trusted development transport |

Database and login are fixed to `opengeoforge` / `opengeoforge_query_reader`. The login is
separate from writer/render/admin accounts, with only explicit SELECT on publication views,
read-only defaults and server time budgets. Bootstrap/migration 003 provisions this for
**development/CI**; it is not an automatic production migration or password rotation.
The password-based profile explicitly disables GSSAPI negotiation; TLS VerifyFull remains
the default, without an optional Kerberos native-library dependency. See the [driver security
guidance](https://www.npgsql.org/doc/security.html).
Npgsql is pinned to 10.0.4, matching the .NET 10 dependency line; 11.0.0 would introduce
Microsoft.Extensions 11 dependencies. [Package metadata](https://www.nuget.org/packages/Npgsql/10.0.4)
and [driver guidance](https://www.npgsql.org/doc/basic-usage.html) were reviewed on 2026-12-07.

When enabled, catalog `delivery.geoJson` becomes true; `permissions.query` also requires
the caller's query scope and layer grant in secured mode. They describe
configured publication, not a live availability guarantee. Render/edit flags remain false.
Existing health endpoints still report the startup gate; they do not prove DB readiness.
The CI overlay explicitly opts in on the private network, exposes no host ports, and mounts
the query secret and public authentication JWKS into the non-root API. Its 0700 host secret directory protects a
0444 file-backed query secret needed by the container UID; production must provision
readable mounts with its own secret manager/ownership policy.

## Errors and verification

| Condition | Status/type suffix (`urn:opengeoforge:problem:`) |
| --- | --- |
| Named input/cursor rule fails | 400 `invalid-feature-query`, rule messages in `errors.query` |
| Unknown/unpublished layer | 404 `layer-not-found` |
| Unknown/unpublished feature | 404 `feature-not-found` |
| Whole-page vertex budget exceeded | 422 `feature-vertex-limit` |
| Disabled/unavailable database | 503 `feature-query-unavailable` |
| SQL/lock/command/query-I/O time budget exceeded | 504 `feature-query-timeout` |
| Unexpected failure | Safe generic 500 |

No dependency error, SQL, connection string, host or secret is included in public errors.
[Access control](access-control.md) applies before queries: 401 for missing/invalid identity,
403 for insufficient scope/layer/tenant, 429 for rate/concurrency exhaustion and
`request-timeout` 504 for observed endpoint deadlines. Private storage isolation still
requires a separate implementation before private data is published.
Source-filter security barriers may restrict predicate pushdown; this CI does not claim a
public-query index plan or production load SLO. SQL deadlines bound work; representative
capacity testing remains #34.

`bash scripts/quality-gate.sh` covers input/failure rules, HTTP disabled/publication behavior,
SQL parameter boundaries, real startup failure, and typed OpenAPI. The separate
`bash scripts/ci/verify-openapi-client.sh` compiles the generated client and exercises typed
400/503 responses without a frontend. Required bbox/location and geometry coordinate depth
have negative compilation checks. A direct generated query type rejects extra keys;
TypeScript structural subtyping in generic client calls is not a security boundary.

The existing disposable **Development stack** job runs `verify-feature-queries.py` after
migrations/GIS verification. It checks actual seeded geometry, detail/identify, exact filters,
publication exclusion, holes/winding, known CRS transformations, multipart/empty storage
rejections, 100+1 pagination, the exact 10,000-vertex boundary, parallel reads, real lock
timeout/recovery and cleanup back to the original three features. Synthetic evidence is
retained in `artifacts/feature-queries/evidence.json`; PR checks report actual execution.

Disable the feature flag to roll back API availability. Preserve applied migration 003 and
matching history; a source revert that removes it cannot downgrade a retained database.
Use a reviewed forward migration or separate validated restore for schema changes. No
production deploy, data migration, destructive rollback or HA claim is made by this slice.
