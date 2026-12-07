# ADR 004: Bounded public reference queries over PostGIS

Subsequent decision: [ADR 005](005_layer-access-control.md) adds the shared caller/layer policy
and request admission; the original publication/storage boundaries below remain in force.

Status: implementation decision for #13; extends ADR 003 for synthetic feature reads.

## Problem and decision

The catalogue exposes reviewed CC0 metadata but clients need actual feature and identify
reads. Keep PostGIS canonical and the Gateway independent of frontend/GeoServer. Read
only the three approved synthetic-source publication views using a dedicated query login.
Do not share writer or rendering credentials. Unknown layers are rejected before data access.

Use feature folders, immutable request/transport records, named composed validation rules
and a narrow Npgsql read implementation. Each owned method/constructor obeys the project's
three-scalar limit. No generic repository or additional service is needed for three explicit
parameterized SELECT shapes. Native SQL keeps geometry predicates, vertex accounting and
RFC 7946 serialization at the authoritative spatial engine.

Security-barrier owner views filter the reserved synthetic source and its license/CRS
metadata before public predicates. Client data never forms SQL identifiers or unrestricted
CQL. Bounded bbox, UUID keyset pages, exact allowlisted name, page-wide vertex budget,
SQL/lock/driver/query-I/O deadlines and an eight-connection pool constrain work. The
lookahead establishes continuation without unbounded totals. Insufficient vertex budget
rejects the whole page. Public output uses known-SRID transformation and winding only;
it does not silently repair, reduce precision or flatten unsupported geometry types.

## Alternatives and tradeoffs

| Choice | Reason |
| --- | --- |
| Gateway → GeoServer WFS | Adds a private protocol/filter boundary; application reads need their own publication, budget and error policy |
| Writer/render credentials | Broader data/permission surface than required by public reference reads |
| Offset pages / totals | Increasing skipped work and unbounded count cost; UUID keyset order has an explicit non-snapshot contract |
| Signed/encrypted cursor | No private authority is carried; a bound continuation hint is sufficient and does not replace future authz |
| Security-barrier views | Keeps source filtering ahead of unsafe predicates; may restrict predicate pushdown; no production index/SLO claim |
| EF/repository hierarchy | No domain persistence abstraction is required for these bounded spatial reads |

Queries are opt-in. Metadata/OpenAPI run without a DB; enabled configuration advertises
GeoJSON/query capability, not live dependency availability. TLS VerifyFull is the default;
only the disposable private CI overlay opts out. Existing pins stay unchanged; the newly
introduced Npgsql 10.0.4 uses the current .NET 10 dependency family.

## Publication, operations and rollback

The reserved synthetic source is the publication boundary. Other sources in the same
base tables are not public. This does not implement tenant isolation, AuthN/AuthZ, rate
admission, writes or dynamic catalogue extents. #14 must precede restricted publication;
#21 owns editing/concurrency/audit/invalidation. The metadata extents remain the reviewed
fixture coverage, not live aggregate extents for arbitrary inserts.

Migration 003 only creates explicitly granted views. Bootstrap adds a non-superuser,
non-inheriting query login and private schema; normal API processes run neither procedure.
Real disposable PostGIS + HTTP checks cover publication, topology, paging, limits and
lock-timeout recovery; local host/contract tests cannot replace those checks.

Disable the feature flag for application rollback. Keep the applied migration sources and
history together; use a forward migration or separate restore for schema rollback. These
procedures are development/CI scope, with no authorized production deployment.

The [API contract](../../api/feature-queries.md) defines exact routes, geometry profile,
limits, error/caching semantics, configuration and verification.
