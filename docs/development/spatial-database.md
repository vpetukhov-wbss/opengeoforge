# Versioned spatial reference database

This increment implements #9 for the private **development/CI** Compose stack. It creates
three native spatial tables, approved rendering views and a tiny synthetic fixture. It
can be published using the [GeoServer reference procedure](geoserver-reference.md) from #10.
The [#13 feature-query slice](../api/feature-queries.md) connects an explicitly configured Gateway through separate publication views. Public edits remain #21.
Authenticated application edit slices must still enforce
expected version, domain validation, audit and cache invalidation before production use.

## First use and upgrade from the #6/#8 development stack

Preserve the existing PostgreSQL volume and credential files. From the repository root:

```bash
python3 scripts/dev/init.py
docker compose --file compose.yaml up --detach --wait --wait-timeout 300
bash scripts/db/bootstrap.sh
python3 scripts/db/migrate.py
```

`init.py` adds missing role secrets without changing any existing password.
Recreating the PostgreSQL container mounts these additional files and retains its volume.
`bootstrap.sh` provisions dedicated roles/schemas with the existing bootstrap administrator;
it is an explicit step, not an `initdb` hook that silently fails to run on existing volumes.
Repeated bootstrap preserves role passwords. Do not edit/regenerate a password file to
rotate an existing role. Use a separately authorized rotation procedure.

All commands target the fixed `opengeoforge` database inside this checkout's Compose
project; they take no external database address. The scripts do not start services or
delete volumes. Do not reuse this development bootstrap against a production cluster.

## Role and schema boundaries

| Login / secret file | Allowed | Denied |
| --- | --- | --- |
| `opengeoforge_bootstrap` / `postgres_password` | Initial extension, role and schema administration | Never used by app/render processes or normal migrations |
| `opengeoforge_migrator` / `migration_password` | Owns `migrations`, `features`, `rendering`, `api_reference`, `administrative_audit` and `workspace_directory`. Applies DDL and migrations within these schemas. | Superuser, create roles/databases, replication, bypass RLS, `CREATE` in `public` |
| `opengeoforge_app_writer` / `app_writer_password` | Select reference features/provenance; insert feature input columns, update name/geometry, delete features | DDL, provenance mutation, version assignment, migration history, privilege escalation |
| `opengeoforge_render_reader` / `render_reader_password` | Select exactly the three `rendering.reference_*` views and PostGIS public metadata | Base feature tables, migration history, all writes including updatable views, DDL, temporary tables, escalation |
| `opengeoforge_query_reader` / `query_reader_password` | Select exactly the three synthetic-source `api_reference.reference_*` views; read-only default, 2-second statements and 500-ms locks | Base/render tables, writes, DDL/temp, history and escalation |
| `opengeoforge_audit_api` / `audit_api_password` | Read audit events and the limited workspace/member authorization columns | Audit or workspace mutations, feature reads, DDL, escalation |
| `opengeoforge_workspace_directory` / `workspace_directory_password` | Read workspace records, insert metadata, update metadata and state, maintain members and layer grants, register layer ownership, configure catalogue settings and state, append audit events | Assign workspace IDs or versions, delete workspaces, reassign layer ownership, alter a registered layer profile, read audit history, access layer data, DDL or grant database privileges |

The application and migration logins are non-superusers. The workspace directory login
inherits append access through `opengeoforge_audit_writer`. `PUBLIC` loses
database connect/temp privileges and `public` schema creation. Application/render accounts
receive explicit connect and schema usage only. Table, view and function grants are explicit;
future layers do not become visible automatically. Views use their owner's base-table read
privileges; no `SECURITY DEFINER` function or arbitrary SQL endpoint is introduced.

PostgreSQL mounts role secrets. The #10 provisioner supplies the render credential to
GeoServer. The disposable Gateway mounts dedicated credentials for queries and the workspace directory.
All traffic uses the private network. File-backed secrets are development mounts, not a production vault.
The roles apply to this database; PostgreSQL system catalogs remain subject to normal
PostgreSQL visibility. This model is not tenant/row-level isolation.

## Migration contract

`database/migrations/001_reference_schema.sql` creates the schema objects/grants.
`002_reference_fixture.sql` adds the licensed fixture once. `003_public_reference_queries.sql`
adds source-filtered public query views and explicit read grants. `004_administrative_audit.sql`
adds the [administrative audit storage and role grants](administrative-audit.md).
`005_workspace_directory.sql` creates the [platform directory](../api/workspace-directory.md).
`006_workspace_membership.sql` adds [workspace membership and layer grants](../api/workspace-membership.md).
`007_workspace_layer_catalog.sql` adds the [workspace layer catalogue](../api/workspace-layer-catalog.md).
`008_audit_read_authority.sql` grants narrow live authorization reads to the dedicated [audit API reader](../api/administrative-audit.md).
`scripts/db/migrate.py` uses
the migration login via authenticated loopback TCP, with `psql -X` and `ON_ERROR_STOP`.
It needs Python 3.10+ and Docker Compose; PostgreSQL's own client runs inside its pinned image.

The runner holds a transaction-scoped advisory lock and checks a contiguous, SHA-256
history in `migrations.history`. All pending DDL, seed data and history changes commit
together. Lock/statement/process timeouts bound waits; failures roll back. Unknown versions,
edited applied files, history gaps and downgrade requests fail. Add new numbered SQL files
instead of changing an applied file. Git attributes keep SQL line endings at LF so checksums
are stable across operating systems. Files contain SQL without transaction control; the
runner owns the transaction. Git/PR review is the trust boundary for executable migrations.

The incremental path is schema `001`, fixture `002`, query publication `003`, audit storage `004`,
workspace directory `005`, workspace membership `006` workspace layer catalogue `007` and audit API authority `008`.

```bash
python3 scripts/db/migrate.py --target 1
python3 scripts/db/migrate.py
```

Use `--target 1` only before `002` has been applied. Rerunning the current target verifies
checksums and preserves existing features/version tokens; it does not reseed or reset edits.
Migration history is not a schema-drift detector: manual DDL is unsupported. Bootstrap's
security settings are repeatable provisioning, separate from the versioned schema history.

## Spatial and concurrency semantics

The tables are `features.reference_points`, `reference_lines` and `reference_polygons`.
Each has a UUID ID, bounded name, provenance FK, UUID version and non-null
`geometry(Point|LineString|Polygon,4326)` column. Constraints reject empty/invalid geometries,
out-of-world coordinates and more than 10,000 line/polygon vertices. Typmods reject wrong
geometry types, known mismatched SRIDs, Z and M. No automatic repair or reprojection runs.

PostGIS typmods can assign the target SRID to **SRID 0** inputs. The database guarantees the
stored CRS, not truth about an input's source CRS. Import/API boundaries must reject unknown
source CRS before constructing typed geometry; they must never relabel coordinates as a
transformation. The provided fixture always constructs geometry with explicit SRID 4326.

Each table has a native GiST index on `geom`. Approved views project the geometry unchanged,
so selective `ST_Intersects` BBOX queries can use these indexes. A three-row demonstration
is too small to demand an index scan; CI inspects the natural planner using distributed,
transaction-only scale fixtures. No production performance claim is made from this check.

Version defaults are random UUIDs; a trigger refreshes the token on each update. Writers
cannot supply/overwrite it. An edit slice must atomically match `WHERE id = ... AND version =
<expected>` and treat zero affected rows as a missing/stale record. The token alone does not
force a caller to include that predicate, supply HTTP 409, audit the edit or invalidate tiles.
Those application obligations remain #21. These fixtures have no published/cache state yet.

See [fixture provenance, coordinates and CC0 dedication](../../database/fixtures/README.md).
Sofia's verification point is `[23.3219, 42.6977]`, in 2D longitude/latitude.

## Acceptance verification

The existing **Development stack / `verify-stack`** job now runs
`python3 scripts/ci/verify-spatial.py` after the stack's restart check. It requires a unique
`opengeoforge-ci-*` project **and a fresh migration history**; it never resets an existing
schema. CI checks:

- fresh schema, `001` → `002` → `003` → `004` → `005` → `006` → `007` → `008`, parallel reruns and preserved feature/version snapshots
- checksum/downgrade rejection and transactional rollback after deliberately failed DDL;
- actual password-authenticated role connections, allowed DML/reads and denied writes,
  internal reads, DDL, temp tables and role escalation;
- GeoServer-readable geometry metadata for all three approved views;
- rejected type/SRID/Z/M/empty/invalid/out-of-bounds/oversized input, version predicates,
  known coordinates, topology, winding, provenance and a CRS round trip;
- natural GiST plans through each render view with 20,000 temporary rows per shape,
  without disabling sequential scans. The CI bootstrap administrator creates scale rows
  in a transaction, then uses `SET LOCAL ROLE` to inspect plans as the render role in that
  same transaction. Migration/application logins gain no role-switching privilege.
  All scale/write fixtures roll back.

Only the three reference features and migration history remain. CI removes its uniquely
named disposable volumes at the end. Local syntax/Compose parsing cannot replace these
real PostgreSQL/PostGIS checks; the implementation PR records the actual CI evidence.

## Recovery and rollback

Before a future stateful/production upgrade, take a database/role backup and prove restore
on a separate environment (#27). Never drop these schemas or run `down --volumes` to fix
an upgrade against retained user data. A failed migration rolls back atomically; correct
the **unapplied** migration and rerun. Applied sources must match history exactly.

There are no automatic down migrations. Prefer a reviewed forward migration. A source-only
revert does not undo database roles or schema and cannot downgrade history. Keep matching
SQL sources for the retained database; if an older schema is essential, restore its backup
to a separate database and deliberately switch after validation. Fresh disposable CI
environments can be discarded. Production rollback/backup readiness is not claimed here.

## Primary references

- [PostgreSQL privileges](https://www.postgresql.org/docs/18/ddl-priv.html)
- [PostgreSQL view privileges](https://www.postgresql.org/docs/18/sql-createview.html)
- [psql transaction/error behavior](https://www.postgresql.org/docs/18/app-psql.html)
- [PostGIS geometry validation](https://postgis.net/docs/ST_IsValid.html)
- [PostGIS geometry columns](https://postgis.net/docs/using_postgis_dbmanagement.html)
- [PostGIS spatial indexes/queries](https://postgis.net/docs/using_postgis_query.html)
