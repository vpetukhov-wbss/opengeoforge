"""The small private reference tile policy; no arbitrary layer, CRS or spatial input."""

import json
import math
from pathlib import Path
import subprocess
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts/geoserver"))
from catalog import GeoServerCatalog  # noqa: E402

POLICY = json.loads((ROOT / "deploy/geowebcache/reference.json").read_text())
HALF_WORLD = math.pi * 6378137


def projected_bounds() -> list[float]:
    west, south, east, north = POLICY["bounds4326"]
    return [math.radians(west) * 6378137,
            math.log(math.tan(math.pi / 4 + math.radians(south) / 2)) * 6378137,
            math.radians(east) * 6378137,
            math.log(math.tan(math.pi / 4 + math.radians(north) / 2)) * 6378137]


def tile_rectangle(zoom: int) -> tuple[int, int, int, int]:
    if zoom not in range(POLICY["zoomStart"], POLICY["zoomStop"] + 1):
        raise ValueError("Zoom is outside the reference allowlist.")
    west, south, east, north = projected_bounds()
    span = 2 * HALF_WORLD / (2 ** zoom)
    # WMTS rows grow down from the north edge; the seed API uses projected bounds.
    return (math.floor((west + HALF_WORLD) / span), math.floor((HALF_WORLD - north) / span),
            math.floor((east + HALF_WORLD) / span), math.floor((HALF_WORLD - south) / span))


def grid_definition() -> ET.Element:
    grid = ET.Element("gridSet")
    ET.SubElement(grid, "name").text = POLICY["grid"]
    ET.SubElement(ET.SubElement(grid, "srs"), "number").text = "3857"
    coords = ET.SubElement(ET.SubElement(grid, "extent"), "coords")
    for value in [-HALF_WORLD, -HALF_WORLD, HALF_WORLD, HALF_WORLD]:
        ET.SubElement(coords, "double").text = repr(value)
    ET.SubElement(grid, "alignTopLeft").text = "true"
    resolutions = ET.SubElement(grid, "resolutions")
    scales = ET.SubElement(grid, "scaleNames")
    # External WMTS identifiers retain web zoom labels 12..16, while this custom
    # grid's internal level indices are contiguous 0..4 for quota page accounting.
    for zoom in range(POLICY["zoomStart"], POLICY["zoomStop"] + 1):
        ET.SubElement(resolutions, "double").text = repr(2 * HALF_WORLD / POLICY["tileSize"] / 2 ** zoom)
        ET.SubElement(scales, "string").text = str(zoom)
    for name, value in {"metersPerUnit": 1, "pixelSize": 0.00028, "tileHeight": POLICY["tileSize"],
                        "tileWidth": POLICY["tileSize"], "yCoordinateFirst": "false"}.items():
        ET.SubElement(grid, name).text = str(value)
    return grid


def tile_parameters(layer: str, zoom: int, column: int, row: int) -> dict:
    west, north, east, south = tile_rectangle(zoom)
    if layer not in POLICY["layers"] or not (west <= column <= east and north <= row <= south):
        raise ValueError("Tile is outside the reference allowlist.")
    return {"SERVICE": "WMTS", "VERSION": "1.0.0", "REQUEST": "GetTile", "LAYER": layer,
            "STYLE": "", "FORMAT": POLICY["format"], "TILEMATRIXSET": POLICY["grid"],
            "TILEMATRIX": zoom, "TILEROW": row, "TILECOL": column}


def layer_definition(document: ET.Element) -> ET.Element:
    if document.tag != "GeoServerLayer":
        raise RuntimeError("Expected an existing GeoServer-backed tile layer.")
    # Use GWC's explicit CACHE_NEVER_EXPIRE sentinel.
    for name, value in {"enabled": "true", "gutter": "0", "expireCache": "-2", "expireClients": "60",
                        "autoCacheStyles": "false"}.items():
        node = document.find(name)
        if node is None:
            node = ET.SubElement(document, name)
        node.text = value
    for name in ("mimeFormats", "gridSubsets", "metaWidthHeight", "parameterFilters", "expireCacheList", "blobStoreId"):
        for node in document.findall(name):
            document.remove(node)
    ET.SubElement(ET.SubElement(document, "mimeFormats"), "string").text = POLICY["format"]
    meta = ET.SubElement(document, "metaWidthHeight")
    for _ in range(2):
        ET.SubElement(meta, "int").text = "1"
    ET.SubElement(document, "parameterFilters")
    subset = ET.SubElement(ET.SubElement(document, "gridSubsets"), "gridSubset")
    ET.SubElement(subset, "gridSetName").text = POLICY["grid"]
    coords = ET.SubElement(ET.SubElement(subset, "extent"), "coords")
    for value in projected_bounds():
        ET.SubElement(coords, "double").text = repr(value)
    last_index = POLICY["zoomStop"] - POLICY["zoomStart"]
    for name, value in {"zoomStart": 0, "zoomStop": last_index,
                        "minCachedLevel": 0, "maxCachedLevel": last_index}.items():
        ET.SubElement(subset, name).text = str(value)
    return document


def xml_get(catalog: GeoServerCatalog, path: str) -> ET.Element:
    return ET.fromstring(catalog.request("GET", path)[1])


def compose(*args: str, body: bytes | None = None, timeout: int = 60) -> bytes:
    result = subprocess.run(["docker", "compose", "--file", "compose.yaml", *args], cwd=ROOT,
                            input=body, capture_output=True, timeout=timeout)
    if result.returncode:
        raise RuntimeError("Private tile-cache Compose operation failed; diagnostics suppressed.")
    return result.stdout


def restart() -> None:
    compose("restart", "geoserver")
    compose("up", "--detach", "--wait", "--wait-timeout", "300", "geoserver", timeout=330)


def install_quota(document: bytes) -> bool:
    # ConfigLoader and the quota-store provider must both reload from the same
    # persistent policy at startup. REST PUT only mutates the monitor's config.
    changed = compose("exec", "-T", "--user", "root", "geoserver", "sh", "-ec", """
target=/opt/geowebcache/geowebcache-diskquota.xml
before=$(stat -c '%u:%g:%a' /opt/geowebcache)
chown --reference=/opt/geoserver_data /opt/geowebcache
chmod u+rwx /opt/geowebcache
after=$(stat -c '%u:%g:%a' /opt/geowebcache)
temporary=$(mktemp /opt/geowebcache/.quota.XXXXXX)
trap 'rm -f "$temporary"' EXIT HUP INT TERM
cat > "$temporary"
if test -f "$target" && cmp -s "$temporary" "$target"; then
  if test "$before" = "$after"; then printf unchanged; else printf changed; fi
else
  chmod 644 "$temporary"
  chown --reference=/opt/geowebcache "$temporary"
  mv "$temporary" "$target"
  printf changed
fi
""", body=document)
    return changed == b"changed"
