#!/usr/bin/env python3
"""Apply immutable SQL migrations as the non-superuser owner inside local Compose."""

import argparse
import hashlib
from pathlib import Path
import re
import subprocess


def main() -> None:
    root = Path(__file__).resolve().parents[2]
    files = sorted((root / "database" / "migrations").glob("*.sql"))
    migrations = []
    for expected, path in enumerate(files, start=1):
        if not re.fullmatch(r"[0-9]{3}_[a-z0-9_]+\.sql", path.name) or int(path.name[:3]) != expected:
            raise SystemExit("Migration files must be a contiguous sequence starting at 001.")
        content = path.read_bytes()
        migrations.append((expected, hashlib.sha256(content).hexdigest(), content.decode("utf-8")))
    if not migrations:
        raise SystemExit("No migrations found.")

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--target", type=int, choices=range(1, len(migrations) + 1), default=len(migrations))
    args = parser.parse_args()
    values = ",".join(f"({version},'{checksum}')" for version, checksum, _ in migrations)
    sql = f"""
BEGIN;
SET LOCAL lock_timeout = '10s';
SET LOCAL statement_timeout = '60s';
SELECT pg_advisory_xact_lock(684319002);
CREATE TABLE IF NOT EXISTS migrations.history (
    version integer PRIMARY KEY,
    checksum text NOT NULL CHECK (checksum ~ '^[0-9a-f]{{64}}$'),
    applied_at timestamptz NOT NULL DEFAULT current_timestamp
);
DO $history$
BEGIN
    IF EXISTS (
        SELECT FROM migrations.history h
        LEFT JOIN (VALUES {values}) AS source(version, checksum) USING (version)
        WHERE source.version IS NULL OR source.checksum <> h.checksum
    ) OR (SELECT count(*) <> COALESCE(max(version), 0) FROM migrations.history) THEN
        RAISE EXCEPTION 'Unknown, changed or noncontiguous migration history; restore the matching sources';
    END IF;
    IF EXISTS (SELECT FROM migrations.history WHERE version > {args.target}) THEN
        RAISE EXCEPTION 'Downgrades are not supported';
    END IF;
END;
$history$;
"""
    for version, checksum, content in migrations[:args.target]:
        sql += rf"""
SELECT NOT EXISTS (SELECT FROM migrations.history WHERE version = {version}) AS apply_migration \gset
\if :apply_migration
\echo Applying migration {version:03d}
{content}
INSERT INTO migrations.history (version, checksum) VALUES ({version}, '{checksum}');
\endif
"""
    sql += "COMMIT;\n"
    subprocess.run(
        ["docker", "compose", "--file", "compose.yaml", "exec", "-T", "postgres", "sh", "-ec",
         'export PGPASSWORD="$(cat /run/secrets/migration_password)"; '
         'exec psql -X -q -h 127.0.0.1 -U opengeoforge_migrator -d opengeoforge -v ON_ERROR_STOP=1'],
        cwd=root, input=sql, text=True, check=True, timeout=180,
    )
    print(f"Spatial schema is at migration {args.target:03d}; checksums verified.")


if __name__ == "__main__":
    main()
