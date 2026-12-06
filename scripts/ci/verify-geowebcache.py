#!/usr/bin/env python3
"""Exercise real bounded tiles, quota eviction and complete disposable tile-volume loss."""

import hashlib
import json
import math
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import time
from urllib.parse import urlencode
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "scripts/geowebcache"))
from policy import GeoServerCatalog, HALF_WORLD, POLICY, compose, install_quota, projected_bounds, restart, tile_parameters, xml_get  # noqa: E402
from maintain import operate  # noqa: E402

OUTPUT = ROOT / "artifacts/geowebcache"
QUOTA = ROOT / "deploy/geowebcache/geowebcache-diskquota.xml"


def provision() -> None:
    result = subprocess.run([sys.executable, "scripts/geowebcache/provision.py"], cwd=ROOT,
                            capture_output=True, timeout=420)
    output = result.stdout + result.stderr
    for path in (ROOT / ".local/development/secrets").iterdir():
        if path.read_bytes().strip() in output:
            raise RuntimeError("Tile provisioning output contained a credential; output suppressed.")
    if result.returncode:
        raise RuntimeError("Tile provisioning failed: " + output.decode(errors="replace"))


def quota_snapshot(catalog: GeoServerCatalog) -> dict:
    effective = xml_get(catalog, "gwc/rest/diskquota.xml")
    # Strip the diskquota XML namespace, which is absent from REST on some versions.
    for node in effective.iter():
        node.tag = node.tag.split("}")[-1]
    desired = ET.parse(QUOTA).getroot()
    paths = ["enabled", "cacheCleanUpFrequency", "cacheCleanUpUnits",
             "maxConcurrentCleanUps", "globalExpirationPolicyName"]
    state = {path: effective.findtext(path) for path in paths}
    if state != {path: desired.findtext(path) for path in paths}:
        raise RuntimeError("Effective disk quota settings differ from the committed policy: " + repr(state))
    # This pinned REST serializer exposes Quota.bytes and Java class element
    # names, unlike ConfigLoader's value/units aliases in the persistent XML.
    quota_bytes = int(effective.findtext("globalQuota/bytes", "-1"))
    if quota_bytes != 64 * 1024 * 1024:
        raise RuntimeError("Effective global quota byte count differs from 64 MiB.")
    quotas = {node.findtext("layer"): {"policy": node.findtext("expirationPolicyName"),
                                      "bytes": int(node.findtext("quota/bytes", "-1"))}
              for node in effective.findall("layerQuotas/*")}
    expected = {node.findtext("layer"): {"policy": node.findtext("expirationPolicyName"),
                                        "bytes": int(node.findtext("quota/value")) * 1024 * 1024}
                for node in desired.findall("layerQuotas/LayerQuota")}
    if quotas != expected:
        raise RuntimeError("Effective per-layer quotas differ from the committed policy.")
    return dict(state, globalQuotaBytes=quota_bytes, layers=quotas)


def snapshot(catalog: GeoServerCatalog) -> dict:
    state = {"quota": quota_snapshot(catalog), "layers": {}}
    for name in POLICY["layers"]:
        layer = xml_get(catalog, f"gwc/rest/layers/{name}.xml")
        values = {key: layer.findtext(key) for key in ("id", "name", "enabled", "gutter", "expireCache", "expireClients")}
        if values["name"] != name or values["enabled"] != "true" or values["gutter"] != "0":
            raise RuntimeError("Unexpected tile-layer identity or rendering bounds.")
        if values["expireCache"] != "-2" or values["expireClients"] != "60":
            raise RuntimeError("Tile expiration policy drift.")
        filters = layer.find("parameterFilters")
        if (filters is not None and len(filters)) or layer.findtext("blobStoreId"):
            raise RuntimeError("Unexpected parameter variants or non-default tile blob store.")
        formats = [node.text for node in layer.findall("mimeFormats/string")]
        subsets = layer.findall("gridSubsets/gridSubset")
        meta = [node.text for node in layer.findall("metaWidthHeight/int")]
        if formats != [POLICY["format"]] or len(subsets) != 1 or meta != ["1", "1"]:
            raise RuntimeError("Tile format/grid/metatile allowlist drift.")
        subset = subsets[0]
        last_index = POLICY["zoomStop"] - POLICY["zoomStart"]
        for key, value in {"gridSetName": POLICY["grid"], "zoomStart": 0,
                           "zoomStop": last_index, "minCachedLevel": 0,
                           "maxCachedLevel": last_index}.items():
            if subset.findtext(key) != str(value):
                raise RuntimeError(f"Tile subset allowlist drift: {key}")
        extent = [float(node.text) for node in subset.findall("extent/coords/double")]
        if len(extent) != 4 or any(abs(a - b) > 1e-7 for a, b in zip(extent, projected_bounds())):
            raise RuntimeError("Tile coverage differs from the bounded reference region.")
        state["layers"][name] = dict(values, formats=formats, grid=POLICY["grid"], extent=extent,
                                    wmtsZoom=[POLICY["zoomStart"], POLICY["zoomStop"]], internalLevels=[0, last_index])
    return state


def tile(catalog: GeoServerCatalog, layer: str, *, changes: dict | None = None, expected: int = 200,
         workspace: bool = True) -> tuple[bytes, str]:
    zoom = POLICY["zoomStop"]
    span = 2 * HALF_WORLD / (2 ** zoom)
    x = math.floor((math.radians(23.3219) * 6378137 + HALF_WORLD) / span)
    y = math.floor((HALF_WORLD - math.log(math.tan(math.pi / 4 + math.radians(42.6977) / 2)) * 6378137) / span)
    parameters = tile_parameters(layer, zoom, x, y)
    parameters.update(changes or {})
    headers = {}
    endpoint = "reference/gwc/service/wmts?" if workspace else "gwc/service/wmts?"
    status, payload = catalog.request("GET", endpoint + urlencode(parameters),
                                      allowed=(200, 400), response_headers=headers)
    if status != expected:
        # Service exception enum/locator only; never print internal diagnostic text.
        code = locator = "unknown"
        if status == 400 and headers.get("content-type", "").startswith("text/xml"):
            exception = ET.fromstring(payload).find(".//{*}Exception")
            if exception is not None:
                candidate = exception.get("exceptionCode", "")
                if candidate in ("InvalidParameterValue", "MissingParameterValue", "TileOutOfRange"):
                    code = candidate
                candidate = exception.get("locator", "").upper()
                if candidate in parameters:
                    locator = candidate
        raise RuntimeError(f"Reference WMTS HTTP {status}, expected {expected}; code={code}, locator={locator}")
    if expected == 200:
        if (not payload.startswith(b"\x89PNG\r\n\x1a\n") or len(payload) > 1048576
                or struct.unpack_from(">II", payload, 16) != (256, 256)):
            raise RuntimeError("WMTS did not return a bounded 256px PNG.")
        result = headers.get("geowebcache-cache-result", "")
        if result not in ("HIT", "MISS"):
            raise RuntimeError("WMTS cache-result evidence is missing: " + result)
        return payload, result
    if (changes or {}).get("FORMAT") == "image/jpeg":
        # GeoServerTileLayer rejects unsupported formats with HTTP 400 text/plain;
        # WMTS parameter/coverage failures use an OWS exception document instead.
        if payload.decode() != f"image/jpeg is not a supported format for {layer}":
            raise RuntimeError("JPEG was not rejected by the managed format allowlist.")
    elif payload.startswith(b"\x89PNG") or "Exception" not in ET.fromstring(payload).tag:
        raise RuntimeError("Non-allowlisted request did not return a service exception.")
    return payload, "rejected"


def stored_tiles() -> int:
    return int(compose("exec", "-T", "geoserver", "sh", "-ec",
                       "find /opt/geowebcache -type f -name '*.png' -printf '.' | wc -c").strip())


def spatial_digest() -> str:
    tables = [name.split(":")[1] for name in POLICY["layers"]]
    sql = " UNION ALL ".join(
        f"SELECT '{name}' || id::text || name || source_id || version::text || public.ST_AsEWKT(geom) AS value FROM features.{name}"
        for name in tables) + " ORDER BY value;"
    data = compose("exec", "-T", "postgres", "sh", "-ec", """
export PGPASSWORD="$(cat /run/secrets/app_writer_password)"
exec psql -X -qAt -h 127.0.0.1 -U opengeoforge_app_writer -d opengeoforge -v ON_ERROR_STOP=1
""", body=sql.encode())
    if len(data.splitlines()) != 3:
        raise RuntimeError("Expected the three authoritative spatial fixtures.")
    return hashlib.sha256(data).hexdigest()


def verify_eviction(catalog: GeoServerCatalog) -> dict:
    before = stored_tiles()
    pressure = ET.parse(QUOTA).getroot()
    pressure.find("layerQuotas/LayerQuota/quota/value").text = "1"
    pressure.find("layerQuotas/LayerQuota/quota/units").text = "KiB"
    started = time.monotonic()
    try:
        install_quota(ET.tostring(pressure))
        restart()
        effective = xml_get(catalog, "gwc/rest/diskquota.xml")
        point_quota = next(node for node in effective.findall("layerQuotas/*")
                           if node.findtext("layer") == POLICY["layers"][0])
        if int(point_quota.findtext("quota/bytes", "-1")) != 1024:
            raise RuntimeError("The temporary persistent 1-KiB point quota was not loaded.")
        deadline = time.monotonic() + 120
        while time.monotonic() < deadline:
            remaining = stored_tiles()
            if remaining < before:
                return {"tilesBefore": before, "tilesAfter": remaining,
                        "elapsedSeconds": round(time.monotonic() - started, 2), "temporaryPointQuotaKiB": 1}
            time.sleep(2)
        logs = compose("logs", "--no-color", "--tail", "1000", "geoserver").decode(errors="replace")
        markers = ("Failed to get a quota store", "Error running cache diskquota enforcement task",
                   "Cache information is still being gathered", "lock acquisition failure",
                   "user lacks privilege", "Permission denied", "No suitable driver")
        # Only known marker booleans and exception class names may leave the raw log.
        diagnostics = {marker: marker.lower() in logs.lower() for marker in markers}
        diagnostics["exceptionTypes"] = sorted(set(re.findall(
            r"\b((?:org|java|javax)\.[A-Za-z0-9_.$]+(?:Exception|Error))\b", logs)))
        raise RuntimeError("Enabled LRU quota did not evict real cached tiles within 120s: " + json.dumps(diagnostics))
    finally:
        install_quota(QUOTA.read_bytes())
        restart()


def lose_tile_volume() -> None:
    # CI-only: remove exactly the volume mounted at the tile path; preserve both
    # authoritative PostGIS and the separately mounted GeoServer catalog volume.
    container = compose("ps", "--quiet", "geoserver").decode().strip()
    mounts = json.loads(subprocess.run(["docker", "inspect", "--format", "{{json .Mounts}}", container],
                                      check=True, capture_output=True, text=True, timeout=30).stdout)
    volume = next(mount["Name"] for mount in mounts if mount["Destination"] == "/opt/geowebcache" and mount["Type"] == "volume")
    if volume != os.environ["COMPOSE_PROJECT_NAME"] + "_geowebcache_tiles":
        raise RuntimeError("Refusing removal of a volume outside this disposable CI project's tile store.")
    compose("stop", "geoserver")
    compose("rm", "--force", "geoserver")
    subprocess.run(["docker", "volume", "rm", volume], check=True, capture_output=True, timeout=30)
    compose("up", "--detach", "--wait", "--wait-timeout", "300", "geoserver", timeout=330)


def main() -> None:
    if not os.environ.get("COMPOSE_PROJECT_NAME", "").startswith("opengeoforge-ci-"):
        raise SystemExit("A unique opengeoforge-ci-* project name is required.")
    OUTPUT.mkdir(parents=True, exist_ok=True)
    catalog = GeoServerCatalog()
    before = spatial_digest()
    provision()
    initial = snapshot(catalog)
    provision()
    if snapshot(catalog) != initial:
        raise RuntimeError("Repeated tile provisioning changed effective settings.")
    print("Effective LRU quotas and repeated tile-layer reconciliation passed.", flush=True)
    operations = []
    for layer in POLICY["layers"]:
        operations.append(operate(catalog, layer, 16, "seed"))
        print(f"Completed bounded seed for {layer}; stored PNGs={stored_tiles()}.", flush=True)
        payload, result = tile(catalog, layer)
        if result != "HIT":
            raise RuntimeError("Bounded seeding did not populate the requested tile.")
        (OUTPUT / (layer.split(":")[1] + ".png")).write_bytes(payload)
    seeded = stored_tiles()
    if not 3 <= seeded <= sum(operation["maximumTiles"] for operation in operations):
        raise RuntimeError("Seeded tile file count is outside its bounded budget.")
    for changes in ({"FORMAT": "image/jpeg"}, {"TILEMATRIXSET": "EPSG:4326"},
                    {"TILEMATRIX": 11}, {"TILEMATRIX": 17}, {"TILECOL": 0, "TILEROW": 0}):
        tile(catalog, POLICY["layers"][0], changes=changes, expected=400)
    # Catalog workspace isolation does not protect an already cached GWC tile:
    # the private global route can reuse it without dispatching a WMS render.
    global_cache_result = tile(catalog, POLICY["layers"][0], workspace=False)[1]
    if global_cache_result != "HIT":
        raise RuntimeError("Private global WMTS did not reuse the existing reference tile.")
    eviction = verify_eviction(catalog)
    print(f"Seeded {seeded} bounded reference PNGs; five allowlist rejections and actual LRU eviction passed.", flush=True)
    for layer in POLICY["layers"]:
        operations.append(operate(catalog, layer, 16, "truncate"))
    if stored_tiles() != 0:
        raise RuntimeError("Bounded truncation left reference PNGs behind.")
    for layer in POLICY["layers"]:
        operations.append(operate(catalog, layer, 16, "reseed"))
        if tile(catalog, layer)[1] != "HIT":
            raise RuntimeError("Reseeding did not rebuild the reference tile.")
    restart()
    if snapshot(catalog) != initial or tile(catalog, POLICY["layers"][0])[1] != "HIT":
        raise RuntimeError("Tile policy/data did not survive restart.")
    print("Truncate/reseed and tile/policy restart persistence passed.", flush=True)
    lose_tile_volume()
    if spatial_digest() != before or stored_tiles() != 0:
        raise RuntimeError("Tile-volume loss affected authoritative data or did not empty the cache.")
    provision()
    if snapshot(catalog) != initial:
        raise RuntimeError("Committed policy did not recover after tile-volume loss.")
    for layer in POLICY["layers"]:
        if tile(catalog, layer)[1] != "MISS" or tile(catalog, layer)[1] != "HIT":
            raise RuntimeError("Recovered tile store did not rebuild on demand (MISS -> HIT).")
    if spatial_digest() != before:
        raise RuntimeError("Tile lifecycle changed authoritative spatial IDs, geometry or versions.")
    evidence = {"policy": POLICY, "effective": initial, "seededTiles": seeded, "operations": operations,
                "eviction": eviction, "spatialDigestBeforeAndAfter": before,
                "restartPersistence": True, "tileVolumeLossRecovery": True,
                "allowlistRejections": 5, "privateGlobalCacheResult": global_cache_result,
                "recoveryCacheResults": ["MISS", "HIT"]}
    (OUTPUT / "tile-cache-evidence.json").write_text(json.dumps(evidence, indent=2) + "\n")
    print("Reference tile acceptance passed: bounded seed/truncate/reseed, allowlist rejection, real LRU eviction, restart and tile-volume loss/rebuild; PostGIS unchanged.")


if __name__ == "__main__":
    main()
