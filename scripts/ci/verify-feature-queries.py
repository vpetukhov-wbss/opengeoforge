#!/usr/bin/env python3
"""Exercise the real non-root Gateway and PostGIS on this disposable private CI stack."""

from concurrent.futures import ThreadPoolExecutor
import json
import os
from pathlib import Path
import subprocess
import time
from urllib.parse import urlencode
from uuid import UUID

ROOT = Path(__file__).resolve().parents[2]
COMPOSE = ["docker", "compose", "--file", "compose.yaml", "--file", "compose.ci.yaml"]
BBOX = "23.31,42.69,23.33,42.71"
FIXTURE_BBOX = "25,42,26,43"


def sql_command() -> list[str]:
    return COMPOSE + ["exec", "-T", "postgres", "sh", "-ec", """
export PGPASSWORD="$(cat /run/secrets/postgres_password)"
exec psql -X -qAt -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1
"""]


def sql(statement: str) -> str:
    result = subprocess.run(sql_command(), cwd=ROOT, input=statement, text=True,
                            capture_output=True, timeout=30, check=True)
    return result.stdout.strip()


def get(path: str, expected: int = 200) -> dict:
    # Reuse the stack's real curl client: bounded HTTP framing, including 4xx bodies.
    raw = subprocess.run(COMPOSE + ["exec", "-T", "geoserver", "curl", "--disable", "--silent", "--show-error",
                                    "--max-time", "8", "--include", "--http1.0", "--header", "Accept: application/geo+json",
                                    f"http://gateway:8080{path}"],
                         cwd=ROOT, text=True, capture_output=True, timeout=12, check=True).stdout
    header, separator, body = raw.partition("\n\n")
    if not separator:
        raise RuntimeError("Private HTTP response has no header/body boundary.")
    lines = header.splitlines()
    status = int(lines[0].split()[1])
    headers = dict(line.lower().split(":", 1) for line in lines[1:] if ":" in line)
    if status != expected:
        raise RuntimeError(f"Expected HTTP {expected}, received {status} for {path}: {body[:1000]}")
    if headers.get("cache-control", "").strip() != "no-store":
        raise RuntimeError("Feature response lacks no-store.")
    media_type = "application/geo+json" if status == 200 else "application/problem+json"
    if not headers.get("content-type", "").strip().startswith(media_type):
        raise RuntimeError(f"Feature response has an incorrect media type for HTTP {status}.")
    data = json.loads(body)
    if status != 200 and (not data.get("traceId") or data.get("status") != status):
        raise RuntimeError("Error lacks the safe correlated Problem Details contract.")
    if '"crs"' in body:
        raise RuntimeError("Deprecated CRS member leaked into RFC 7946 output.")
    return data


def list_path(layer: str, **parameters: object) -> str:
    return f"/api/v1/features/{layer}?" + urlencode(parameters)


def identify_path(layer: str, **parameters: object) -> str:
    return f"/api/v1/identify/{layer}?" + urlencode(parameters)


def seed_contracts() -> None:
    for layer, geometry_type, suffix in (
        ("reference-points", "Point", "1"), ("reference-lines", "LineString", "2"),
        ("reference-polygons", "Polygon", "3"),
    ):
        page = get(list_path(layer, bbox=BBOX))
        assert page["type"] == "FeatureCollection" and page["nextCursor"] is None
        assert len(page["features"]) == 1
        feature = page["features"][0]
        expected_id = "00000000-0000-4000-8000-00000000000" + suffix
        assert feature["type"] == "Feature" and feature["id"] == expected_id
        assert feature["geometry"]["type"] == geometry_type
        UUID(feature["properties"]["version"])
        assert feature == get(f"/api/v1/features/{layer}/{expected_id}")
        matches = get(identify_path(layer, bbox=BBOX, longitude=23.3219, latitude=42.6977, radiusMeters=1))
        assert [item["id"] for item in matches["features"]] == [expected_id]
        exact = get(list_path(layer, bbox=BBOX, name=feature["properties"]["name"]))
        assert exact["features"] == [feature]
        assert get(list_path(layer, bbox=BBOX, name="' OR 1=1 --"))["features"] == []
    point = get(list_path("reference-points", bbox=BBOX))["features"][0]["geometry"]["coordinates"]
    assert abs(point[0] - 23.3219) < 1e-12 and abs(point[1] - 42.6977) < 1e-12
    assert get(list_path("reference-points", bbox="24,42,25,43"))["features"] == []
    # Bbox selection is inclusive on its boundary.
    assert len(get(list_path("reference-points", bbox="23.3219,42.6977,23.33,42.71"))["features"]) == 1
    assert get(identify_path("reference-points", bbox=BBOX, longitude=23.33, latitude=42.70, radiusMeters=1))["features"] == []
    missing = get("/api/v1/features/reference-points/00000000-0000-4000-8000-000000000099", 404)
    assert missing["type"] == "urn:opengeoforge:problem:feature-not-found"
    get(list_path("unpublished", bbox=BBOX), 404)
    for path in (
        "/api/v1/features/reference-points", list_path("reference-points", bbox="0,0,180,90"),
        list_path("reference-points", bbox="179,42,-179,43"),
        list_path("reference-points", bbox="23,42,NaN,43"),
        list_path("reference-points", bbox=BBOX, limit=0), list_path("reference-points", bbox=BBOX, limit=101),
        list_path("reference-points", bbox=BBOX, limit="garbage"),
        list_path("reference-points", bbox=BBOX, name="a" * 201),
        list_path("reference-points", bbox=BBOX, cursor="bad"),
        list_path("reference-points", bbox=BBOX, cql_filter="INCLUDE"),
        list_path("reference-points", bbox=BBOX, tenant="private"),
        list_path("reference-points", bbox=BBOX) + "&limit=1&limit=2",
        identify_path("reference-points", bbox=BBOX, longitude=23.3219, latitude=42.6977, radiusMeters=501),
        identify_path("reference-points", bbox=BBOX, longitude=24, latitude=42.6977, radiusMeters=100),
        "/api/v1/features/reference-points/invalid-uuid",
        "/api/v1/features/reference-points/00000000-0000-4000-8000-000000000001?name=ignored",
    ):
        get(path, 400)
    print("Seeded Point/LineString/Polygon list/detail/identify, stable IDs, lon/lat, media types, exact literals and invalid requests passed.")


def create_query_fixtures() -> None:
    sql("""
BEGIN;
INSERT INTO features.reference_sources(id,title,source_uri,license_spdx,source_srid,coordinate_order,dimensions)
VALUES ('opengeoforge.ci.private','CI unpublished','https://example.invalid','CC-BY-4.0',4326,'longitude,latitude',2);
INSERT INTO features.reference_points(id,name,source_id,geom)
VALUES ('10000000-0000-4000-8000-000000000004','CI unpublished','opengeoforge.ci.private',public.ST_GeomFromText('POINT(23.3219 42.6977)',4326));
INSERT INTO features.reference_polygons(id,name,source_id,geom)
VALUES ('10000000-0000-4000-8000-000000000003','CI query hole','opengeoforge.synthetic.v1',
    public.ST_GeomFromText('POLYGON((25.45 42.65,25.45 42.75,25.55 42.75,25.55 42.65,25.45 42.65),(25.48 42.68,25.52 42.68,25.52 42.72,25.48 42.72,25.48 42.68))',4326));
INSERT INTO features.reference_points(id,name,source_id,geom)
SELECT ('20000000-0000-4000-8000-' || lpad(n::text,12,'0'))::uuid,'CI query page','opengeoforge.synthetic.v1',
    public.ST_Transform(public.ST_Transform(public.ST_SetSRID(public.ST_Point(25.5 + n * 0.00001,42.5),4326),3857),4326)
FROM generate_series(1,101) n;
INSERT INTO features.reference_lines(id,name,source_id,geom)
SELECT ('30000000-0000-4000-8000-' || lpad(feature::text,12,'0'))::uuid,'CI query vertices','opengeoforge.synthetic.v1',
    (SELECT public.ST_MakeLine(public.ST_SetSRID(public.ST_Point(25.5 + n * 0.0000001,42.5),4326) ORDER BY n)
     FROM generate_series(1,5000) n)
FROM generate_series(1,2) feature;
INSERT INTO features.reference_lines(id,name,source_id,geom)
VALUES ('30000000-0000-4000-8000-000000000003','CI query vertices','opengeoforge.synthetic.v1',
    public.ST_GeomFromText('LINESTRING(25.5 42.5,25.51 42.51)',4326));
COMMIT;
""")


def signed_area(ring: list[list[float]]) -> float:
    return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(ring, ring[1:])) / 2


def query_fixture_contracts() -> dict:
    # A row from a different source stays inaccessible through both collection and detail.
    assert len(get(list_path("reference-points", bbox=BBOX))["features"]) == 1
    get("/api/v1/features/reference-points/10000000-0000-4000-8000-000000000004", 404)
    polygon = get(list_path("reference-polygons", bbox=FIXTURE_BBOX, name="CI query hole"))["features"][0]
    rings = polygon["geometry"]["coordinates"]
    assert len(rings) == 2 and all(ring[0] == ring[-1] for ring in rings)
    assert signed_area(rings[0]) > 0 and signed_area(rings[1]) < 0
    assert get(identify_path("reference-polygons", bbox=FIXTURE_BBOX, longitude=25.5, latitude=42.7,
                             radiusMeters=1, name="CI query hole"))["features"] == []
    assert len(get(identify_path("reference-polygons", bbox=FIXTURE_BBOX, longitude=25.46, latitude=42.7,
                                radiusMeters=1, name="CI query hole"))["features"]) == 1
    # SQL also tests a known 3857 -> 4326 transformation independently of API serialization.
    assert sql("SELECT public.ST_Distance(public.ST_Transform(public.ST_SetSRID(public.ST_Point(2596182.032331646886,5266071.316349922679),3857),4326),public.ST_SetSRID(public.ST_Point(23.3219,42.6977),4326))<0.000000001") == "t"
    first = get(list_path("reference-points", bbox=FIXTURE_BBOX, name="CI query page", limit=100))
    assert len(first["features"]) == 100 and first["nextCursor"]
    second = get(list_path("reference-points", bbox=FIXTURE_BBOX, name="CI query page", limit=100, cursor=first["nextCursor"]))
    assert len(second["features"]) == 1 and second["nextCursor"] is None
    ids = [item["id"] for item in first["features"] + second["features"]]
    assert ids == sorted(set(ids)) and len(ids) == 101
    get(list_path("reference-points", bbox=FIXTURE_BBOX, name="other", limit=100, cursor=first["nextCursor"]), 400)
    get(list_path("reference-lines", bbox=FIXTURE_BBOX, name="CI query page", limit=100, cursor=first["nextCursor"]), 400)
    assert len(get(list_path("reference-points", bbox=FIXTURE_BBOX, name="CI query page", limit=1))["features"]) == 1
    page = get(list_path("reference-lines", bbox=FIXTURE_BBOX, name="CI query vertices", limit=2))
    assert sum(len(item["geometry"]["coordinates"]) for item in page["features"]) == 10000 and page["nextCursor"]
    problem = get(list_path("reference-lines", bbox=FIXTURE_BBOX, name="CI query vertices", limit=3), 422)
    assert problem["type"] == "urn:opengeoforge:problem:feature-vertex-limit"
    remaining = get(list_path("reference-lines", bbox=FIXTURE_BBOX, name="CI query vertices", limit=2, cursor=page["nextCursor"]))
    assert len(remaining["features"]) == 1 and remaining["nextCursor"] is None
    # Bounded parallel reads exercise the same singleton pool without shared request state.
    with ThreadPoolExecutor(max_workers=4) as pool:
        pages = list(pool.map(lambda _: get(list_path("reference-points", bbox=BBOX)), range(4)))
    assert all(len(page["features"]) == 1 for page in pages)
    print("Real PostGIS publication filtering, holes/winding, CRS transform, 100+1 keyset pages, exact 10000 vertex boundary and parallel reads passed.")
    return {"pageIds": ids, "polygonWithHole": polygon, "vertexBoundary": 10000, "vertexRejection": problem["type"]}


def verify_time_budget() -> None:
    # Hold a real base-table lock; the API must stop at its role's lock budget.
    with ThreadPoolExecutor(max_workers=1) as pool:
        locked = pool.submit(sql, "BEGIN; LOCK TABLE features.reference_points IN ACCESS EXCLUSIVE MODE; SELECT pg_sleep(5); ROLLBACK;")
        deadline = time.monotonic() + 4
        while time.monotonic() < deadline:
            if sql("SELECT EXISTS (SELECT FROM pg_locks WHERE relation='features.reference_points'::regclass AND mode='AccessExclusiveLock' AND granted)") == "t":
                break
            if locked.done():
                locked.result()
                raise RuntimeError("Lock fixture ended before it could be observed.")
            time.sleep(0.05)
        else:
            raise RuntimeError("Timed out waiting for the owned lock fixture.")
        start = time.monotonic()
        problem = get(list_path("reference-points", bbox=BBOX), 504)
        assert problem["type"] == "urn:opengeoforge:problem:feature-query-timeout" and problem.get("detail") is None
        assert time.monotonic() - start < 4
        locked.result(timeout=10)
    assert len(get(list_path("reference-points", bbox=BBOX))["features"]) == 1
    print("Real database lock timeout returns safe HTTP 504; pool recovers for the next request.")


def cleanup_query_fixtures() -> None:
    sql("""
BEGIN;
DELETE FROM features.reference_points WHERE id::text LIKE '10000000-%' OR id::text LIKE '20000000-%';
DELETE FROM features.reference_lines WHERE id::text LIKE '30000000-%';
DELETE FROM features.reference_polygons WHERE id='10000000-0000-4000-8000-000000000003';
DELETE FROM features.reference_sources WHERE id='opengeoforge.ci.private';
COMMIT;
""")
    assert sql("SELECT (SELECT count(*) FROM features.reference_points)=1 AND (SELECT count(*) FROM features.reference_lines)=1 AND (SELECT count(*) FROM features.reference_polygons)=1") == "t"


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")
    seed_contracts()
    try:
        create_query_fixtures()
        evidence = query_fixture_contracts()
        verify_time_budget()
    finally:
        cleanup_query_fixtures()
    target = ROOT / "artifacts/feature-queries/evidence.json"
    target.parent.mkdir(parents=True, exist_ok=True)
    target.write_text(json.dumps(evidence, indent=2) + "\n")
    print("Bounded GeoJSON feature/identify acceptance passed; only the original reference features remain.")


if __name__ == "__main__":
    main()
