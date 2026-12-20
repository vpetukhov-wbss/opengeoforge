#!/usr/bin/env python3
"""Behavioral PostGIS checks against this run's disposable Compose database."""

from concurrent.futures import ThreadPoolExecutor
import json
import os
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
ACTORS = {
    "bootstrap": "postgres_password",
    "migrator": "migration_password",
    "app_writer": "app_writer_password",
    "render_reader": "render_reader_password",
    "query_reader": "query_reader_password",
    "audit_api": "audit_api_password",
}
TABLES = ("reference_points", "reference_lines", "reference_polygons")


def query_as(actor: str, sql: str, expected_state: str | None = None) -> str:
    password_file = ACTORS[actor]
    command = (
        f'export PGPASSWORD="$(cat /run/secrets/{password_file})"; '
        f'exec psql -X -qAt -h 127.0.0.1 -U opengeoforge_{actor} -d opengeoforge '
        '-v ON_ERROR_STOP=1 -v VERBOSITY=verbose'
    )
    result = subprocess.run(
        ["docker", "compose", "--file", "compose.yaml", "exec", "-T", "postgres", "sh", "-ec", command],
        cwd=ROOT, input=sql, text=True, capture_output=True, timeout=120,
    )
    if expected_state is not None:
        if result.returncode == 0 or f"ERROR:  {expected_state}" not in result.stderr:
            raise RuntimeError(f"Expected SQLSTATE {expected_state} as {actor}: {result.stderr}")
    elif result.returncode != 0:
        raise RuntimeError(f"PostGIS check failed as {actor}: {result.stderr}")
    return result.stdout.strip()


def migrate(*args: str, expected_error: str | None = None) -> None:
    result = subprocess.run(
        [sys.executable, "scripts/db/migrate.py", *args], cwd=ROOT,
        text=True, capture_output=True, timeout=180,
    )
    if expected_error is not None:
        if result.returncode == 0 or expected_error not in result.stderr:
            raise RuntimeError(f"Expected migration rejection: {expected_error}; {result.stderr}")
    elif result.returncode != 0:
        raise RuntimeError(result.stderr)


def verify_migrations() -> None:
    # This script requires a fresh CI volume: no developer schema is reset/dropped.
    if query_as("migrator", "SELECT to_regclass('migrations.history') IS NULL") != "t":
        raise RuntimeError("Spatial verification needs a fresh disposable CI database.")
    migrate("--target", "1")
    if query_as("app_writer", "SELECT count(*) FROM features.reference_points") != "0":
        raise RuntimeError("Schema-only migration unexpectedly seeded data.")
    migrate("--target", "2")
    migrate("--target", "3")
    if query_as("migrator", "SELECT to_regclass('administrative_audit.events') IS NULL") != "t":
        raise RuntimeError("The audit table must be created by migration 004.")
    migrate("--target", "4")
    if query_as("migrator", "SELECT to_regclass('workspace_directory.workspaces') IS NULL") != "t":
        raise RuntimeError("The workspace directory must be created by migration 005.")
    migrate("--target", "5")
    if query_as("migrator", """
SELECT to_regclass('workspace_directory.members') IS NULL
    AND to_regclass('workspace_directory.workspace_layers') IS NULL
    AND to_regclass('workspace_directory.layer_grants') IS NULL;
""") != "t":
        raise RuntimeError("Workspace membership and layer grants must be created by migration 006.")
    migrate("--target", "6")
    if query_as("migrator", "SELECT to_regclass('workspace_directory.layer_catalog') IS NULL") != "t":
        raise RuntimeError("The workspace layer catalogue must be created by migration 007.")
    query_as("migrator", """
BEGIN;
INSERT INTO workspace_directory.workspaces (workspace_id, slug, display_name)
VALUES ('00000000-0000-4000-8000-000000000066', 'ci-catalogue-upgrade', 'CI catalogue upgrade');
INSERT INTO workspace_directory.workspace_layers (layer_id, workspace_id)
VALUES ('ci-catalogue-upgrade', '00000000-0000-4000-8000-000000000066');
COMMIT;
""")
    migrate()
    if query_as("migrator", """
SELECT to_regclass('workspace_directory.layer_catalog') IS NOT NULL
    AND EXISTS (
        SELECT FROM workspace_directory.workspace_layers
        WHERE layer_id = 'ci-catalogue-upgrade'
          AND workspace_id = '00000000-0000-4000-8000-000000000066'
    )
    AND NOT EXISTS (SELECT FROM workspace_directory.layer_catalog WHERE layer_id = 'ci-catalogue-upgrade');
""") != "t":
        raise RuntimeError("The catalogue upgrade did not preserve the unconfigured layer and its owner.")
    query_as("migrator", """
BEGIN;
DELETE FROM workspace_directory.workspace_layers WHERE layer_id = 'ci-catalogue-upgrade';
DELETE FROM workspace_directory.workspaces WHERE workspace_id = '00000000-0000-4000-8000-000000000066';
COMMIT;
""")
    snapshot_sql = " UNION ALL ".join(
        f"SELECT id::text || name || source_id || version::text || public.ST_AsEWKT(geom) AS value FROM features.{table}"
        for table in TABLES
    ) + " ORDER BY value"
    before = query_as("app_writer", snapshot_sql)
    with ThreadPoolExecutor(max_workers=2) as pool:
        list(pool.map(lambda _: migrate(), range(2)))
    if query_as("app_writer", snapshot_sql) != before:
        raise RuntimeError("Rerunning migrations changed fixture data/version tokens.")
    migrate("--target", "1", expected_error="Downgrades are not supported")

    path = ROOT / "database/migrations/002_reference_fixture.sql"
    original = path.read_bytes()
    try:
        path.write_bytes(original + b"\n-- CI checksum drift proof\n")
        migrate(expected_error="Unknown, changed or noncontiguous migration history")
    finally:
        path.write_bytes(original)

    # Prove pending DDL and its history row roll back together on a migration error.
    pending = ROOT / "database/migrations/009_ci_failure_proof.sql"
    if pending.exists():
        raise RuntimeError("Refusing to overwrite an existing migration failure fixture.")
    try:
        with pending.open("x") as target:
            target.write("CREATE TABLE features.ci_rollback_marker(id integer);\nSELECT 1 / 0;\n")
        migrate(expected_error="division by zero")
    finally:
        pending.unlink(missing_ok=True)
    if query_as("migrator", "SELECT to_regclass('features.ci_rollback_marker') IS NULL AND (SELECT count(*) = 8 FROM migrations.history)") != "t":
        raise RuntimeError("Failed migration left DDL/history behind.")
    print("Fresh schema, 001 through 008 upgrade, retained layer ownership, concurrent rerun, checksum/downgrade rejection and atomic rollback passed.")


def verify_roles() -> None:
    assert query_as("audit_api", "SELECT count(*) FROM administrative_audit.events") == "0"
    query_as("audit_api", "SELECT workspace_id, state FROM workspace_directory.workspaces")
    query_as("audit_api", "SELECT workspace_id, subject FROM workspace_directory.members")
    for sql in ("SELECT * FROM features.reference_points", "SELECT display_name FROM workspace_directory.workspaces",
                "SELECT * FROM workspace_directory.layer_grants", "SET default_transaction_read_only = off; DELETE FROM administrative_audit.events WHERE false"):
        query_as("audit_api", sql, expected_state="42501")
    if query_as("migrator", """
SELECT count(*) = 4 AND bool_and(NOT rolsuper AND NOT rolcreatedb AND NOT rolcreaterole
    AND NOT rolreplication AND NOT rolbypassrls AND NOT rolinherit)
FROM pg_roles WHERE rolname IN ('opengeoforge_migrator', 'opengeoforge_app_writer', 'opengeoforge_render_reader', 'opengeoforge_query_reader');
""") != "t":
        raise RuntimeError("Unexpected database role attributes.")
    if query_as("migrator", """
SELECT NOT EXISTS (SELECT FROM pg_auth_members m JOIN pg_roles r ON r.oid = m.member
WHERE r.rolname IN ('opengeoforge_migrator', 'opengeoforge_app_writer', 'opengeoforge_render_reader', 'opengeoforge_query_reader'));
""") != "t":
        raise RuntimeError("Application roles unexpectedly inherit another role.")
    for table in TABLES:
        if query_as("render_reader", f"SELECT count(*) FROM rendering.{table}") != "1":
            raise RuntimeError("Approved layer is not readable.")
        for sql in (
            f"SELECT * FROM features.{table}",
            f"UPDATE rendering.{table} SET name = 'denied'",
            f"DELETE FROM rendering.{table}",
            f"INSERT INTO rendering.{table} (name, source_id, geom) SELECT name, source_id, geom FROM rendering.{table}",
            f"TRUNCATE features.{table}",
        ):
            query_as("render_reader", "BEGIN; " + sql + "; ROLLBACK;", "42501")
    if query_as("render_reader", "SELECT count(*) FROM public.geometry_columns WHERE f_table_schema = 'rendering'") != "3":
        raise RuntimeError("Typed render views are missing from GeoServer geometry metadata.")
    for actor in ("app_writer", "render_reader"):
        for sql in (
            "SET ROLE opengeoforge_migrator",
            "CREATE TABLE public.denied(id integer)",
            "CREATE TEMP TABLE denied(id integer)",
            "CREATE TABLE rendering.denied(id integer)",
            "SELECT * FROM migrations.history",
        ):
            query_as(actor, "BEGIN; " + sql + "; ROLLBACK;", "42501")
    query_as("migrator", "BEGIN; CREATE ROLE ci_denied; ROLLBACK;", "42501")
    query_as("app_writer", "BEGIN; UPDATE features.reference_sources SET license_spdx = 'denied'; ROLLBACK;", "42501")
    query_as("app_writer", "BEGIN; UPDATE features.reference_points SET version = gen_random_uuid(); ROLLBACK;", "42501")

    # Future tables/views remain private unless a migration grants access explicitly.
    query_as("migrator", """
BEGIN;
CREATE TABLE features.ci_unpublished(id integer);
CREATE VIEW rendering.ci_unpublished AS SELECT id FROM features.ci_unpublished;
CREATE VIEW api_reference.ci_unpublished AS SELECT id FROM features.ci_unpublished;
DO $$ BEGIN
    IF has_table_privilege('opengeoforge_render_reader', 'rendering.ci_unpublished', 'SELECT')
        OR has_table_privilege('opengeoforge_app_writer', 'features.ci_unpublished', 'SELECT')
        OR has_table_privilege('opengeoforge_query_reader', 'features.ci_unpublished', 'SELECT')
        OR has_table_privilege('opengeoforge_query_reader', 'api_reference.ci_unpublished', 'SELECT') THEN
        RAISE EXCEPTION 'Future table/view was automatically granted';
    END IF;
END; $$;
ROLLBACK;
""")
    for table in TABLES:
        if query_as("query_reader", f"SELECT count(*) FROM api_reference.{table}") != "1":
            raise RuntimeError("Approved public query view is not readable.")
        if query_as("query_reader", f"SELECT NOT has_table_privilege(current_user, 'api_reference.{table}', 'INSERT,UPDATE,DELETE,TRUNCATE')") != "t":
            raise RuntimeError("Public query login unexpectedly has write grants.")
        for statement, state in (
            (f"SELECT * FROM features.{table}", "42501"), (f"SELECT * FROM rendering.{table}", "42501"),
            # Joined publication views are intrinsically non-updatable, before executor ACL checks.
            (f"UPDATE api_reference.{table} SET name = 'denied'", "55000"),
            (f"DELETE FROM api_reference.{table}", "55000"),
            ("CREATE TEMP TABLE denied(id integer)", "42501"), ("SET ROLE opengeoforge_migrator", "42501"),
            ("SELECT * FROM migrations.history", "42501"),
        ):
            # Prove ACL/view behavior independently of the additional read-only default.
            query_as("query_reader", "BEGIN READ WRITE; " + statement + "; ROLLBACK;", state)
    if query_as("query_reader", "SHOW default_transaction_read_only") != "on":
        raise RuntimeError("Public query login is not read-only by default.")
    if query_as("query_reader", "SHOW statement_timeout") != "2s":
        raise RuntimeError("Public query login has no two-second statement budget.")
    query_as("query_reader", "SELECT pg_sleep(3)", "57014")
    for actor in ("app_writer", "render_reader", "query_reader"):
        query_as(actor, "SELECT event_id FROM administrative_audit.events", "42501")
    print("Separate authenticated role connections, approved view reads, query read-only/time budgets and denied writes/DDL/escalation passed.")


def verify_geometry() -> None:
    for table, wkt in (
        ("reference_points", "POINT(23.3219 42.6977)"),
        ("reference_lines", "LINESTRING(23.32 42.69,23.33 42.70)"),
        ("reference_polygons", "POLYGON((23.32 42.69,23.33 42.69,23.33 42.70,23.32 42.69))"),
    ):
        query_as("app_writer", f"""
BEGIN;
INSERT INTO features.{table}(name, source_id, geom)
VALUES ('valid write', 'opengeoforge.synthetic.v1', public.ST_GeomFromText('{wkt}', 4326));
DELETE FROM features.{table} WHERE name = 'valid write';
ROLLBACK;
""")
    for table, expression, state in (
        ("reference_points", "public.ST_GeomFromText('LINESTRING(23 42,24 43)',4326)", "22023"),
        ("reference_points", "public.ST_GeomFromText('POINT(23 42)',3857)", "22023"),
        ("reference_points", "public.ST_GeomFromEWKT('SRID=4326;POINT Z(23 42 5)')", "22023"),
        ("reference_points", "public.ST_GeomFromEWKT('SRID=4326;POINT M(23 42 5)')", "22023"),
        ("reference_points", "public.ST_GeomFromText('POINT EMPTY',4326)", "23514"),
        ("reference_points", "public.ST_GeomFromText('MULTIPOINT((23 42))',4326)", "22023"),
        ("reference_lines", "public.ST_GeomFromText('MULTILINESTRING((23 42,24 43))',4326)", "22023"),
        ("reference_polygons", "public.ST_GeomFromText('MULTIPOLYGON(((23 42,24 42,24 43,23 42)))',4326)", "22023"),
        ("reference_lines", "public.ST_GeomFromText('LINESTRING EMPTY',4326)", "23514"),
        ("reference_polygons", "public.ST_GeomFromText('POLYGON EMPTY',4326)", "23514"),
        ("reference_points", "public.ST_GeomFromText('POINT(181 42)',4326)", "23514"),
        ("reference_points", "public.ST_GeomFromText('POINT(NaN 42)',4326)", "23514"),
        ("reference_points", "NULL", "23502"),
        ("reference_lines", "public.ST_GeomFromText('LINESTRING(23 42,23 42)',4326)", "23514"),
        ("reference_polygons", "public.ST_GeomFromText('POLYGON((23 42,24 43,24 42,23 43,23 42))',4326)", "23514"),
        ("reference_lines", "(SELECT public.ST_MakeLine(public.ST_SetSRID(public.ST_Point(n * 0.00001,42),4326)) FROM generate_series(1,10001) n)", "23514"),
    ):
        query_as("app_writer", f"""
BEGIN;
INSERT INTO features.{table}(name, source_id, geom)
VALUES ('rejected write', 'opengeoforge.synthetic.v1', {expression});
ROLLBACK;
""", state)

    if query_as("app_writer", r"""
BEGIN;
SELECT version AS original FROM features.reference_points WHERE id = '00000000-0000-4000-8000-000000000001' \gset
UPDATE features.reference_points SET name = 'accepted edit', geom = public.ST_GeomFromText('POINT(23.3220 42.6977)',4326)
WHERE id = '00000000-0000-4000-8000-000000000001' AND version = :'original'
RETURNING version <> :'original'::uuid;
WITH stale AS (
    UPDATE features.reference_points SET name = 'stale edit'
    WHERE id = '00000000-0000-4000-8000-000000000001' AND version = :'original' RETURNING id
) SELECT count(*) FROM stale;
ROLLBACK;
""") != "t\n0":
        raise RuntimeError("Version changed/stale-write predicate check failed.")
    if query_as("render_reader", """
SELECT public.ST_X(p.geom) = 23.3219 AND public.ST_Y(p.geom) = 42.6977
    AND public.ST_SRID(p.geom) = 4326 AND public.ST_NDims(p.geom) = 2
    AND public.ST_Intersects(l.geom, p.geom) AND public.ST_Contains(a.geom, p.geom)
    AND public.ST_IsPolygonCCW(a.geom)
    AND public.ST_Distance(p.geom, public.ST_Transform(public.ST_Transform(p.geom,3857),4326)) < 0.00000001
FROM rendering.reference_points p CROSS JOIN rendering.reference_lines l CROSS JOIN rendering.reference_polygons a;
""") != "t":
        raise RuntimeError("Known location, axis order, topology or CRS round trip failed.")
    if query_as("app_writer", """
SELECT license_spdx = 'CC0-1.0' AND source_srid = 4326 AND dimensions = 2
    AND coordinate_order = 'longitude,latitude' AND source_uri LIKE 'https://github.com/%'
FROM features.reference_sources WHERE id = 'opengeoforge.synthetic.v1';
""") != "t":
        raise RuntimeError("Missing source/license/CRS metadata.")
    print("Valid DML, invalid type/SRID/Z/M/topology/empty/bounds/size rejection and version predicates passed.")


def verify_indexes() -> None:
    expressions = (
        "public.ST_SetSRID(public.ST_Point(x,y),4326)",
        "public.ST_MakeLine(public.ST_SetSRID(public.ST_Point(x,y),4326),public.ST_SetSRID(public.ST_Point(x+0.05,y+0.05),4326))",
        "public.ST_MakeEnvelope(x,y,x+0.05,y+0.05,4326)",
    )
    for table, expression in zip(TABLES, expressions):
        # A tiny fixture can legitimately use a sequential scan. Exercise the normal
        # planner with 20,000 distributed rows; do not force enable_seqscan=off.
        # Only the CI bootstrap administrator may SET ROLE. Never give the
        # production-shaped migration login membership of an application role.
        plan = json.loads(query_as("bootstrap", f"""
BEGIN;
SET LOCAL statement_timeout = '60s';
INSERT INTO features.{table}(name, source_id, geom)
SELECT 'CI plan fixture', 'opengeoforge.synthetic.v1', {expression}
FROM (SELECT -170 + (n % 200) * 1.7 AS x, -80 + (n / 200) * 1.6 AS y FROM generate_series(1,20000) n) grid;
ANALYZE features.{table};
SET LOCAL ROLE opengeoforge_render_reader;
EXPLAIN (FORMAT JSON) SELECT id FROM rendering.{table}
WHERE public.ST_Intersects(geom, public.ST_MakeEnvelope(23.319,42.695,23.325,42.701,4326));
RESET ROLE;
ROLLBACK;
"""))
        expected = f"{table}_geom_gix"
        nodes = [plan[0]["Plan"]]
        used = []
        while nodes:
            node = nodes.pop()
            if node.get("Index Name") == expected:
                used.append(node["Node Type"])
            nodes.extend(node.get("Plans", []))
        if not used:
            raise RuntimeError(f"Selective rendering query did not use {expected}: {plan}")
        print(f"Natural planner: rendering.{table} -> {expected} ({', '.join(used)}); 20,000 temporary rows rolled back.")


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")
    subprocess.run(["bash", "scripts/db/bootstrap.sh"], cwd=ROOT, check=True, timeout=60)
    subprocess.run(["bash", "scripts/db/bootstrap.sh"], cwd=ROOT, check=True, timeout=60)
    verify_migrations()
    verify_roles()
    verify_geometry()
    verify_indexes()
    migrate()
    print("Spatial schema acceptance checks passed; only the three reference features remain.")


if __name__ == "__main__":
    main()
