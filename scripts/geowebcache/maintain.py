#!/usr/bin/env python3
"""Bounded seed/truncate/reseed of one allowlisted reference layer and zoom."""

import argparse
import time
import xml.etree.ElementTree as ET

from policy import GeoServerCatalog, POLICY, projected_bounds, tile_rectangle


def operate(catalog: GeoServerCatalog, layer: str, zoom: int, operation: str) -> dict:
    if layer not in POLICY["layers"] or operation not in ("seed", "truncate", "reseed"):
        raise ValueError("Layer/operation is outside the reference allowlist.")
    west, north, east, south = tile_rectangle(zoom)
    maximum = (east - west + 1) * (south - north + 1)
    if maximum > POLICY["maxTilesPerOperation"]:
        raise ValueError("Operation exceeds the reference tile budget.")
    path = f"gwc/rest/seed/{layer}"
    tasks = catalog.get(path + ".json").get("long-array-array", [])
    if any(task[4] in (0, 1) for task in tasks):
        raise RuntimeError("This layer already has a running or pending maintenance task.")
    request = ET.Element("seedRequest")
    for name, value in {"name": layer, "gridSetId": POLICY["grid"], "zoomStart": zoom,
                        "zoomStop": zoom, "format": POLICY["format"], "type": operation,
                        "threadCount": 1, "tileFailureRetryCount": 0, "totalFailuresBeforeAborting": 1}.items():
        ET.SubElement(request, name).text = str(value)
    coords = ET.SubElement(ET.SubElement(request, "bounds"), "coords")
    for value in projected_bounds():
        ET.SubElement(coords, "double").text = repr(value)
    started = time.monotonic()
    catalog.request("POST", path + ".xml", ET.tostring(request), content_type="application/xml")
    while time.monotonic() - started < 180:
        tasks = catalog.get(path + ".json").get("long-array-array", [])
        if any(task[4] == -1 for task in tasks):
            raise RuntimeError("Reference cache maintenance was aborted.")
        if not any(task[4] in (0, 1) for task in tasks):
            return {"layer": layer, "zoom": zoom, "operation": operation,
                    "maximumTiles": maximum, "elapsedSeconds": round(time.monotonic() - started, 2)}
        time.sleep(1)
    raise TimeoutError("Maintenance exceeded 180s; inspect this layer's task status before retrying.")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("seed", "truncate", "reseed"))
    parser.add_argument("layer", choices=POLICY["layers"])
    parser.add_argument("--zoom", type=int, required=True,
                        choices=range(POLICY["zoomStart"], POLICY["zoomStop"] + 1))
    args = parser.parse_args()
    print(operate(GeoServerCatalog(), args.layer, args.zoom, args.operation))


if __name__ == "__main__":
    main()
