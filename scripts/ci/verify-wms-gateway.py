#!/usr/bin/env python3
"""Actual authorized Gateway -> private GeoServer -> PostGIS reference-map acceptance."""

import importlib.util
import json
import os
from pathlib import Path
import subprocess
from urllib.parse import urlencode
from access_control.http_probe import request_binary

ROOT = Path(__file__).resolve().parents[2]
COMPOSE = ["docker", "compose", "--file", "compose.yaml", "--file", "compose.ci.yaml"]
BBOX = (23.3179, 42.6937, 23.3259, 42.7017)


def get(parameters: dict, expected: int = 200, token: str | None = "user") -> bytes:
    status, headers, body = request_binary(COMPOSE, "/maps/wms?" + urlencode(parameters), token)
    assert status == expected, f"Gateway map returned HTTP {status}, expected {expected}."
    assert headers["cache-control"].strip() == "no-store"
    if status == 200:
        assert headers["content-type"].strip().startswith("image/png")
        assert headers["x-content-type-options"].strip() == "nosniff"
    else:
        problem = json.loads(body)
        assert problem["status"] == expected and problem.get("traceId")
        for forbidden in (b"geoserver:", b"reference_postgis", b"169.254.169.254", b"ci-tenant"):
            assert forbidden not in body
    assert "set-cookie" not in headers
    return body


def parameters(layer: str, version: str, bbox: tuple) -> dict:
    return {"SERVICE": "WMS", "REQUEST": "GetMap", "VERSION": version, "LAYERS": layer, "STYLES": "",
            "FORMAT": "image/png", "WIDTH": 512, "HEIGHT": 512, "TRANSPARENT": "false",
            "SRS" if version == "1.1.1" else "CRS": "EPSG:4326", "BBOX": ",".join(map(str, bbox))}


def projected_bbox() -> tuple:
    sql = """SELECT json_build_array(
ST_X(ST_Transform(ST_SetSRID(ST_Point(23.3179,42.6937),4326),3857)),
ST_Y(ST_Transform(ST_SetSRID(ST_Point(23.3179,42.6937),4326),3857)),
ST_X(ST_Transform(ST_SetSRID(ST_Point(23.3259,42.7017),4326),3857)),
ST_Y(ST_Transform(ST_SetSRID(ST_Point(23.3259,42.7017),4326),3857)));"""
    result = subprocess.run(COMPOSE + ["exec", "-T", "postgres", "sh", "-ec", """
export PGPASSWORD="$(cat /run/secrets/postgres_password)"
exec psql -X -qAt -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1
"""], cwd=ROOT, input=sql, text=True, capture_output=True, timeout=15, check=True)
    return tuple(json.loads(result.stdout))


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A disposable opengeoforge-ci-* project is required.")
    spec = importlib.util.spec_from_file_location("reference_render", ROOT / "scripts/ci/verify-geoserver.py")
    reference = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(reference)
    output = ROOT / "artifacts/wms-gateway"
    output.mkdir(parents=True, exist_ok=True)
    evidence = {"versions": ["1.1.1", "1.3.0"], "crs": ["EPSG:4326", "EPSG:3857"], "layers": []}
    projected = projected_bbox()
    for public in ("reference-points", "reference-lines", "reference-polygons"):
        query = parameters(public, "1.1.1", BBOX)
        png = get(query)
        plane = reference.png_plane(png)
        native_name = public.replace("-", "_")
        assert plane == reference.png_plane((ROOT / f"artifacts/geoserver/{native_name}.png").read_bytes())
        (output / f"{public}.png").write_bytes(png)
        assert reference.png_plane(get(parameters(public, "1.1.1", (0, 0, .008, .008)))) != plane
        lat_lon = (BBOX[1], BBOX[0], BBOX[3], BBOX[2])
        assert reference.png_plane(get(parameters(public, "1.3.0", lat_lon))) == plane
        assert reference.png_plane(get(parameters(public, "1.3.0", BBOX))) != plane
        for version in ("1.1.1", "1.3.0"):
            mercator = parameters(public, version, projected)
            mercator["SRS" if version == "1.1.1" else "CRS"] = "EPSG:3857"
            assert reference.png_plane(get(mercator)) != reference.png_plane(get(mercator | {"BBOX": "0,0,1000,1000"}))
        evidence["layers"].append(public)
    base = parameters("reference-points", "1.1.1", BBOX)
    get(base, 200, "service")
    get(base, 401, None)
    for token in ("no-layer", "no-map-scope", "wrong-tenant"):
        get(base, 403, token)
    get(base | {"LAYERS": "unpublished"}, 403)
    for key, value in (("STYLES", "unknown"), ("SRS", "EPSG:27700"),
                       ("WIDTH", 2049), ("FORMAT", "image/svg+xml"), ("REQUEST", "GetCapabilities"),
                       ("CQL_FILTER", "INCLUDE"), ("url", "http://169.254.169.254/"), ("SLD", "https://untrusted.invalid/a.sld")):
        get(base | {key: value}, 400)
    get(base | {"WIDTH": 2048, "HEIGHT": 2048}, 400)
    evidence["authorization"] = "user/service, missing identity, layer, render scope and tenant checked"
    evidence["bounds"] = "image dimensions/pixels, CRS, style, operation, URL/filter allowlists checked"
    (output / "evidence.json").write_text(json.dumps(evidence, indent=2) + "\n")
    print("Gateway WMS acceptance passed: actual fixture PNGs, both versions/CRS, axis-order controls, user/service authorization and bounded unsafe-input rejection.")


if __name__ == "__main__":
    main()
