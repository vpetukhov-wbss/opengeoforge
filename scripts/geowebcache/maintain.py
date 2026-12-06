#!/usr/bin/env python3
"""Bounded seed/truncate/reseed of one allowlisted reference layer and zoom."""

import argparse
import time
from urllib.parse import urlencode
import xml.etree.ElementTree as ET

from policy import GeoServerCatalog, POLICY, projected_bounds, tile_parameters, tile_rectangle, xml_get


def tasks_for_layer(catalog: GeoServerCatalog, path: str) -> list[list[int]]:
    document = xml_get(catalog, path + ".xml")
    if document.tag != "long-array-array":
        raise RuntimeError("Unexpected cache-maintenance status document.")
    tasks = [[int(node.text) for node in task.findall("long")] for task in document]
    if any(len(task) != 5 or task[4] not in (-1, 0, 1, 2) for task in tasks):
        raise RuntimeError("Unexpected cache-maintenance task status.")
    return tasks


def operate(catalog: GeoServerCatalog, layer: str, zoom: int, operation: str) -> dict:
    if layer not in POLICY["layers"] or operation not in ("seed", "truncate", "reseed"):
        raise ValueError("Layer/operation is outside the reference allowlist.")
    west, north, east, south = tile_rectangle(zoom)
    maximum = (east - west + 1) * (south - north + 1)
    if maximum > POLICY["maxTilesPerOperation"]:
        raise ValueError("Operation exceeds the reference tile budget.")
    path = f"gwc/rest/seed/{layer}"
    if any(task[4] in (0, 1) for task in tasks_for_layer(catalog, path)):
        raise RuntimeError("This layer already has a running or pending maintenance task.")
    started = time.monotonic()
    if operation in ("truncate", "reseed"):
        request = ET.Element("seedRequest")
        native_index = zoom - POLICY["zoomStart"]
        for name, value in {"name": layer, "gridSetId": POLICY["grid"], "zoomStart": native_index,
                            "zoomStop": native_index, "format": POLICY["format"], "type": "truncate",
                            "threadCount": 1}.items():
            ET.SubElement(request, name).text = str(value)
        coords = ET.SubElement(ET.SubElement(request, "bounds"), "coords")
        for value in projected_bounds():
            ET.SubElement(coords, "double").text = repr(value)
        catalog.request("POST", path + ".xml", ET.tostring(request), content_type="application/xml")
        while True:
            tasks = tasks_for_layer(catalog, path)
            if any(task[4] == -1 for task in tasks):
                raise RuntimeError("Reference cache truncation was aborted.")
            if not any(task[4] in (0, 1) for task in tasks):
                break
            if time.monotonic() - started > 180:
                raise TimeoutError("Truncation exceeded 180s; inspect this layer's task status before retrying.")
            time.sleep(1)
    warmed = 0
    if operation in ("seed", "reseed"):
        # Synchronous warming stays on the isolated workspace's actual WMTS path.
        for row in range(north, south + 1):
            for column in range(west, east + 1):
                if time.monotonic() - started > 180:
                    raise TimeoutError("Reference cache warming exceeded its 180s operation budget.")
                parameters = tile_parameters(layer, zoom, column, row)
                data = catalog.request("GET", "reference/gwc/service/wmts?" + urlencode(parameters))[1]
                if not data.startswith(b"\x89PNG\r\n\x1a\n"):
                    raise RuntimeError("Cache warming did not return a reference PNG.")
                warmed += 1
    return {"layer": layer, "zoom": zoom, "operation": operation,
            "maximumTiles": maximum, "requestedTiles": warmed,
            "elapsedSeconds": round(time.monotonic() - started, 2)}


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
