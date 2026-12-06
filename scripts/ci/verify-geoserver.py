#!/usr/bin/env python3
"""Verify isolated catalog reconciliation and actual bounded WMS render contracts."""

import hashlib
import json
import math
import os
from pathlib import Path
import struct
import subprocess
import sys
from urllib.parse import urlencode
import xml.etree.ElementTree as ET
import zlib

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts/geoserver"))
from catalog import GeoServerCatalog  # noqa: E402

DEFINITION = json.loads((ROOT / "deploy/geoserver/reference.json").read_text())
WORKSPACE = DEFINITION["workspace"]
BASE = f"rest/workspaces/{WORKSPACE}"
STORE = f"{BASE}/datastores/{DEFINITION['store']}"
BBOX = (23.3179, 42.6937, 23.3259, 42.7017)
OUTPUT = ROOT / "artifacts/geoserver"


def run_provision() -> None:
    result = subprocess.run([sys.executable, "scripts/geoserver/provision.py"],
                            cwd=ROOT, capture_output=True, timeout=180)
    output = result.stdout + result.stderr
    for path in (ROOT / ".local/development/secrets").iterdir():
        if path.read_bytes().strip() in output:
            raise RuntimeError("Provisioning output contained a credential; output suppressed.")
    if result.returncode != 0:
        raise RuntimeError("Reference provisioning failed: " + output.decode(errors="replace"))


def resource_names(document: dict, collection: str, singular: str) -> list[str]:
    entries = document[collection].get(singular, [])
    if isinstance(entries, dict):
        entries = [entries]
    return sorted(item["name"] for item in entries)


def snapshot(catalog: GeoServerCatalog) -> dict:
    workspace = catalog.get(f"{BASE}.json")["workspace"]
    namespace = catalog.get(f"rest/namespaces/{WORKSPACE}.json")["namespace"]
    if workspace.get("isolated") is not True or namespace.get("isolated") is not True or namespace["uri"] != DEFINITION["namespace"]:
        raise RuntimeError(f"Reference workspace isolation/namespace drift: workspace={workspace.get('isolated')}, "
                           f"namespace={namespace.get('isolated')}, URI={namespace['uri']}")
    store = catalog.get(f"{STORE}.json")["dataStore"]
    entries = {item["@key"]: (str(item["$"]).lower() if isinstance(item["$"], bool) else str(item["$"]))
               for item in store["connectionParameters"]["entry"]}
    connection = {key: entries.get(key) for key in DEFINITION["connection"]}
    if connection != DEFINITION["connection"] or store.get("enabled") is not True:
        raise RuntimeError("Reference store connection/read-only identity drift.")
    expected_names = sorted(item["name"] for item in DEFINITION["layers"])
    expected_styles = sorted(item["style"] for item in DEFINITION["layers"])
    stores = resource_names(catalog.get(f"{BASE}/datastores.json"), "dataStores", "dataStore")
    types = resource_names(catalog.get(f"{STORE}/featuretypes.json"), "featureTypes", "featureType")
    styles = resource_names(catalog.get(f"{BASE}/styles.json"), "styles", "style")
    if stores != [DEFINITION["store"]] or types != expected_names or styles != expected_styles:
        raise RuntimeError("Duplicate or missing managed stores/layers/styles.")
    state = {"connection": connection, "stores": stores, "layers": {}, "styles": {}}
    for layer in DEFINITION["layers"]:
        name, style = layer["name"], layer["style"]
        feature_type = catalog.get(f"{STORE}/featuretypes/{name}.json")["featureType"]
        for key, expected in {"name": name, "nativeName": name, "title": layer["title"],
                              "srs": "EPSG:4326", "projectionPolicy": "NONE", "enabled": True, "advertised": True}.items():
            if feature_type.get(key) != expected:
                raise RuntimeError(f"Reference feature type drift: {name}/{key}")
        published = catalog.get(f"rest/layers/{WORKSPACE}:{name}.json")["layer"]
        default = published["defaultStyle"]
        # GeoServer serializes enabled/advertised on the underlying feature type;
        # LayerInfo's forwarding fields are transient and absent from this GET.
        if default["name"].split(":")[-1] != style:
            raise RuntimeError(f"Reference default style drift: {name}")
        if f"/workspaces/{WORKSPACE}/styles/" not in default.get("href", ""):
            raise RuntimeError("Default style did not resolve in the managed workspace.")
        state["layers"][name] = {key: feature_type.get(key) for key in (
            "nativeName", "title", "srs", "projectionPolicy", "enabled", "advertised", "nativeBoundingBox", "latLonBoundingBox")}
        state["styles"][style] = hashlib.sha256(catalog.request("GET", f"{BASE}/styles/{style}.sld")[1]).hexdigest()
    settings = catalog.get(f"rest/services/wms/workspaces/{WORKSPACE}/settings.json")["wms"]
    state["wms"] = {key: settings.get(key) for key in DEFINITION["wms"]}
    # GeoServer's JSON encoder can serialize numeric SRS strings as JSON numbers.
    codes = state["wms"].get("srs", {}).get("string", [])
    if not isinstance(codes, list):
        codes = [codes]
    state["wms"]["srs"] = {"string": [str(code).removeprefix("EPSG:") for code in codes]}
    if state["wms"] != DEFINITION["wms"]:
        raise RuntimeError("Workspace WMS limits/advertised CRS drift (non-secret managed fields): "
                           + json.dumps(state["wms"], sort_keys=True))
    return state  # Only whitelisted non-secret fields are eligible for an artifact.


def png_plane(data: bytes) -> bytes:
    """Compare bounded image scanlines/palette, excluding compression and metadata."""
    if not data.startswith(b"\x89PNG\r\n\x1a\n") or len(data) > 1048576:
        raise RuntimeError("WMS did not return a bounded PNG image.")
    offset, compressed, description, ended = 8, bytearray(), bytearray(), False
    while offset + 12 <= len(data):
        length = struct.unpack_from(">I", data, offset)[0]
        end = offset + length + 12
        if end > len(data):
            raise RuntimeError("Truncated WMS PNG chunk.")
        kind = data[offset + 4:offset + 8]
        payload = data[offset + 8:end - 4]
        if zlib.crc32(kind + payload) != struct.unpack_from(">I", data, end - 4)[0]:
            raise RuntimeError("WMS PNG checksum failed.")
        if kind == b"IHDR":
            if struct.unpack_from(">II", payload) != (512, 512):
                raise RuntimeError("Unexpected WMS output dimensions.")
            description.extend(payload)
        elif kind in (b"PLTE", b"tRNS"):
            description.extend(kind + payload)
        elif kind == b"IDAT":
            compressed.extend(payload)
        elif kind == b"IEND":
            ended = True
            offset = end
            break
        offset = end
    decoder = zlib.decompressobj()
    pixels = decoder.decompress(compressed, 2 * 1024 * 1024)
    if not ended or offset != len(data) or not pixels or not decoder.eof or decoder.unconsumed_tail:
        raise RuntimeError("Invalid or oversized WMS pixel stream.")
    return bytes(description) + pixels


def wms_parameters(layers: str, version: str, crs: str, bbox: tuple[float, ...]) -> dict:
    return {"service": "WMS", "version": version, "request": "GetMap", "layers": layers,
            "styles": "", "format": "image/png", "transparent": "false", "bgcolor": "0xffffff",
            "width": 512, "height": 512, "tiled": "false", "bbox": ",".join(map(str, bbox)),
            "srs" if version == "1.1.1" else "crs": crs}


def render(catalog: GeoServerCatalog, parameters: dict, filename: str | None = None) -> bytes:
    data = catalog.request("GET", f"{WORKSPACE}/wms?" + urlencode(parameters))[1]
    plane = png_plane(data)
    if filename is not None:
        (OUTPUT / filename).write_bytes(data)
    return plane


def verify_rendering(catalog: GeoServerCatalog) -> None:
    capabilities = ET.fromstring(catalog.request("GET", f"{WORKSPACE}/wms?service=WMS&version=1.3.0&request=GetCapabilities")[1])
    if capabilities.tag != "{http://www.opengis.net/wms}WMS_Capabilities":
        raise RuntimeError(f"Expected WMS 1.3.0 capabilities, got root={capabilities.tag}, version={capabilities.get('version')}")
    ns = {"wms": "http://www.opengis.net/wms"}
    # A virtual workspace may also advertise a named root container. Only leaf
    # layers represent the actual reference feature types in this catalog.
    names = []
    for item in capabilities.findall(".//wms:Layer", ns):
        name = item.find("wms:Name", ns)
        if item.find("wms:Layer", ns) is None and name is not None:
            names.append(name.text.split(":")[-1])
    expected = [item["name"] for item in DEFINITION["layers"]]
    if sorted(names) != sorted(expected):
        raise RuntimeError("Capabilities leaf layers differ from the reference catalog: " + repr(names))
    advertised = {item.text for item in capabilities.findall(".//wms:CRS", ns)}
    if not {"EPSG:4326", "EPSG:3857"}.issubset(advertised):
        raise RuntimeError("Expected geographic/projected CRS is not advertised.")

    for layer in DEFINITION["layers"]:
        name = f"{WORKSPACE}:{layer['name']}"
        parameters = wms_parameters(name, "1.1.1", "EPSG:4326", BBOX)
        visible = render(catalog, parameters, layer["name"] + ".png")
        empty = render(catalog, wms_parameters(name, "1.1.1", "EPSG:4326", (0, 0, 0.008, 0.008)))
        if visible == empty:
            raise RuntimeError(f"Reference layer rendered blank: {name}")
        feature_info = dict(parameters, request="GetFeatureInfo", query_layers=name,
                            info_format="application/json", feature_count=3, x=256, y=256)
        features = json.loads(catalog.request("GET", f"{WORKSPACE}/wms?" + urlencode(feature_info))[1])["features"]
        if len(features) != 1 or features[0]["properties"]["name"] != layer["title"]:
            raise RuntimeError(f"Known map location did not identify the expected feature: {name}")
        if layer["name"] == "reference_points":
            if features[0]["geometry"]["coordinates"][:2] != [23.3219, 42.6977]:
                raise RuntimeError("Map identify returned swapped or unexpected point coordinates.")

    layers = ",".join(f"{WORKSPACE}:{name}" for name in ("reference_polygons", "reference_lines", "reference_points"))
    canonical = render(catalog, wms_parameters(layers, "1.1.1", "EPSG:4326", BBOX), "reference-composite.png")
    lat_lon = (BBOX[1], BBOX[0], BBOX[3], BBOX[2])
    if render(catalog, wms_parameters(layers, "1.3.0", "EPSG:4326", lat_lon), "reference-wms130.png") != canonical:
        raise RuntimeError("WMS 1.3.0 latitude/longitude BBOX differs from WMS 1.1.1 output.")
    wrong = render(catalog, wms_parameters(layers, "1.3.0", "EPSG:4326", BBOX))
    if wrong == canonical:
        raise RuntimeError("Wrong WMS 1.3.0 axis ordering was not detected.")
    projected = (math.radians(BBOX[0]) * 6378137, math.log(math.tan(math.pi / 4 + math.radians(BBOX[1]) / 2)) * 6378137,
                 math.radians(BBOX[2]) * 6378137, math.log(math.tan(math.pi / 4 + math.radians(BBOX[3]) / 2)) * 6378137)
    if render(catalog, wms_parameters(layers, "1.3.0", "EPSG:3857", projected), "reference-webmercator.png") == wrong:
        raise RuntimeError("Projected WMS render is unexpectedly empty.")
    print("Nonblank point/line/polygon PNGs, center-pixel feature identification, WMS 1.1.1/1.3.0 axis equivalence and EPSG:3857 render passed.")


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")
    OUTPUT.mkdir(parents=True, exist_ok=True)
    catalog = GeoServerCatalog()
    catalog.request("GET", "rest/workspaces.json", authenticated=False, allowed=(401, 403))
    run_provision()
    first = snapshot(catalog)
    run_provision()
    if snapshot(catalog) != first:
        raise RuntimeError("Second provisioning changed the managed catalog.")
    print("Two authenticated provisioning runs produce the same three layers/styles with the read-only render store.")

    # Change only this disposable project's managed catalog, never application data.
    catalog.put(f"{STORE}/featuretypes/reference_points.json", {"featureType": {"title": "CI catalog drift", "enabled": False}})
    content = (ROOT / "deploy/geoserver/styles/reference_points.sld").read_bytes().replace(b"#d62828", b"#000000")
    catalog.request("PUT", f"{BASE}/styles/reference_points.sld", content, content_type="application/vnd.ogc.sld+xml")
    run_provision()
    if snapshot(catalog) != first:
        raise RuntimeError("Provisioning did not restore managed catalog/style drift.")
    print("Managed title, enabled-state and SLD drift recovery passed; anonymous REST access is denied.")

    verify_rendering(catalog)
    subprocess.run(["docker", "compose", "--file", "compose.yaml", "restart", "geoserver"],
                   cwd=ROOT, check=True, timeout=60, capture_output=True)
    subprocess.run(["docker", "compose", "--file", "compose.yaml", "up", "--detach", "--wait", "--wait-timeout", "300", "geoserver"],
                   cwd=ROOT, check=True, timeout=330, capture_output=True)
    if snapshot(catalog) != first:
        raise RuntimeError("Reference catalog did not survive GeoServer restart.")
    verify_rendering(catalog)
    (OUTPUT / "catalog-evidence.json").write_text(json.dumps(first, indent=2) + "\n")
    print("GeoServer reference acceptance passed, including restart persistence; sanitized catalog and PNG evidence saved.")


if __name__ == "__main__":
    main()
