#!/usr/bin/env python3
"""Probe the real Gateway through private Compose DNS with a bounded startup wait."""

import json
import os
from pathlib import Path
import subprocess
import time
from access_control.http_probe import request
from access_control.verification import verify as verify_access


def private_json(compose: list[str], path: str) -> dict:
    status, _, body = request(compose, path)
    if status != 200:
        raise RuntimeError(f"Gateway catalogue probe returned HTTP {status}.")
    return json.loads(body)


def spatial_metadata(compose: list[str], table: str) -> dict:
    # table is selected only from the fixed fixture mapping below, never an HTTP value.
    sql = f"""
SELECT json_build_object(
    'geometryType', min(replace(public.ST_GeometryType(f.geom), 'ST_', '')),
    'dimensions', min(public.ST_NDims(f.geom)), 'srid', min(public.ST_SRID(f.geom)),
    'bounds', json_build_object(
        'west', public.ST_XMin(public.ST_Extent(f.geom)),
        'south', public.ST_YMin(public.ST_Extent(f.geom)),
        'east', public.ST_XMax(public.ST_Extent(f.geom)),
        'north', public.ST_YMax(public.ST_Extent(f.geom))),
    'license', min(s.license_spdx), 'source', min(s.source_uri))
FROM features.{table} f JOIN features.reference_sources s ON s.id = f.source_id;
"""
    result = subprocess.run(compose + ["exec", "-T", "postgres", "sh", "-ec", """
export PGPASSWORD="$(cat /run/secrets/postgres_password)"
psql -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 -Atc "$1"
""", "--", sql], text=True, capture_output=True, timeout=15, check=True)
    return json.loads(result.stdout)


def verify_catalogue(compose: list[str]) -> None:
    fixtures = {
        "reference-points": "reference_points",
        "reference-lines": "reference_lines",
        "reference-polygons": "reference_polygons",
    }
    layers = private_json(compose, "/api/v1/layers")["layers"]
    if [layer["id"] for layer in layers] != list(fixtures):
        raise SystemExit("The real Gateway did not return exactly the three curated public layer IDs.")
    for layer in layers:
        layer_id = layer["id"]
        if private_json(compose, f"/api/v1/layers/{layer_id}") != layer:
            raise SystemExit(f"List/detail metadata mismatch for public layer {layer_id}.")
        stored = spatial_metadata(compose, fixtures[layer_id])
        if stored["srid"] != 4326 or layer["crs"] != "OGC:CRS84":
            raise SystemExit(f"Unexpected WGS 84 reference CRS for {layer_id}.")
        for field in ("geometryType", "dimensions", "bounds"):
            if layer[field] != stored[field]:
                raise SystemExit(f"Public {field} disagrees with actual PostGIS fixture for {layer_id}.")
        if layer["attribution"] != {"license": stored["license"], "source": stored["source"]}:
            raise SystemExit(f"Public attribution disagrees with the stored source for {layer_id}.")
        if layer["permissions"] != {"discover": True, "query": True, "render": True, "edit": False}:
            raise SystemExit(f"Unexpected public permissions for {layer_id}.")
        if layer["delivery"] != {"geoJson": True, "wms": True, "wmts": False, "mvt": False}:
            raise SystemExit(f"Unexpected public delivery advertised for {layer_id}.")
    document = private_json(compose, "/openapi/v1.json")
    workspace_path = "/api/v1/admin/workspaces/{workspaceId}"
    layer_path = workspace_path + "/layers/{layerId}"
    bearer_operations = {
        "/api/v1/admin/audit": ("get",),
        "/api/v1/admin/context": ("get",),
        "/api/v1/admin/services": ("get",),
        "/api/v1/admin/limits": ("get",),
        workspace_path + "/audit": ("get",),
        workspace_path + "/members": ("get", "post"),
        workspace_path + "/members/{memberId}": ("delete",),
        workspace_path + "/layers": ("get", "post"),
        layer_path: ("get", "put"),
        layer_path + "/grants": ("get",),
        layer_path + "/grants/{memberId}/{operation}": ("put", "delete"),
        layer_path + "/publish": ("post",),
        layer_path + "/withdraw": ("post",),
        "/api/v1/workspaces/{workspaceId}/layers": ("get",),
        "/api/v1/workspace-layers/{layerId}/permissions": ("get",),
    }
    if document["info"]["version"] != "v1" or set(document["paths"]) != {
        "/api/v1/admin/workspaces", workspace_path, workspace_path + "/pause", workspace_path + "/resume",
        "/api/v1/layers", "/api/v1/layers/{layerId}",
        "/api/v1/features/{layerId}", "/api/v1/features/{layerId}/{featureId}", "/api/v1/identify/{layerId}", "/maps/wms",
        *bearer_operations,
    }:
        raise SystemExit("The real Gateway did not publish the bounded v1 OpenAPI contract.")
    for path, methods in bearer_operations.items():
        for method in methods:
            if document["paths"][path].get(method, {}).get("security") != [{"Bearer": []}]:
                raise SystemExit(f"The real Gateway did not publish the bearer requirement for {method.upper()} {path}.")
    print("Private catalogue contracts passed: public IDs, details, CRS, actual PostGIS bounds/geometry/provenance and versioned OpenAPI; no frontend.")


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")

    compose = ["docker", "compose", "--file", "compose.yaml", "--file", "compose.ci.yaml"]
    for path in ("/health/live", "/health/ready"):
        deadline = time.monotonic() + 60
        last_error = "Gateway did not respond before the deadline."
        while time.monotonic() < deadline:
            try:
                result = subprocess.run(
                    compose + ["exec", "-T", "redis", "busybox", "wget", "-q", "-T", "5", "-O", "-",
                               f"http://gateway:8080{path}"],
                    text=True, capture_output=True, timeout=10, check=False,
                )
            except subprocess.TimeoutExpired:
                last_error = "Private HTTP probe timed out."
            else:
                if result.returncode == 0:
                    actual = json.loads(result.stdout)
                    expected = {"service": "OpenGeoForge", "status": "Healthy"}
                    if actual != expected:
                        raise SystemExit(f"Unexpected public health contract at {path}: {actual!r}")
                    print(f"Private HTTP contract passed: {path}")
                    break
                last_error = result.stderr.strip() or f"HTTP probe exited with {result.returncode}"
            time.sleep(min(0.5, max(0, deadline - time.monotonic())))
        else:
            raise SystemExit(f"Private Gateway probe failed at {path}: {last_error}")
    verify_catalogue(compose)
    evidence = verify_access(compose)
    destination = Path("artifacts/access-control/evidence.json")
    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(json.dumps(evidence, indent=2) + "\n")


if __name__ == "__main__":
    main()
