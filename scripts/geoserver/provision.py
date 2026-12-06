#!/usr/bin/env python3
"""Reconcile only the versioned development reference workspace; never delete resources."""

import json
import re

from catalog import GeoServerCatalog, ROOT


def provision() -> None:
    definition = json.loads((ROOT / "deploy/geoserver/reference.json").read_text())
    workspace = definition["workspace"]
    store = definition["store"]
    password = (ROOT / ".local/development/secrets/render_reader_password").read_text().strip()
    if not re.fullmatch(r"[0-9a-f]{64}", password):
        raise RuntimeError("Invalid development render credential; no value is logged.")
    catalog = GeoServerCatalog()
    base = f"rest/workspaces/{workspace}"
    catalog.upsert(base + ".json", "rest/workspaces", {"workspace": {"name": workspace, "isolated": True}})
    # GeoServer synchronizes isolation between a workspace and its namespace.
    # Include the primitive flag in both updates instead of resetting it to false.
    catalog.put(f"rest/namespaces/{workspace}.json", {"namespace": {
        "prefix": workspace, "uri": definition["namespace"], "isolated": True,
    }})

    entries = dict(definition["connection"], passwd=password, namespace=definition["namespace"])
    datastore = {"dataStore": {"name": store, "enabled": True,
                 "connectionParameters": {"entry": [{"@key": key, "$": value} for key, value in entries.items()]}}}
    catalog.upsert(f"{base}/datastores/{store}.json", f"{base}/datastores", datastore)

    for layer in definition["layers"]:
        style = layer["style"]
        content = (ROOT / f"deploy/geoserver/styles/{style}.sld").read_bytes()
        status, _ = catalog.request("GET", f"{base}/styles/{style}.json?quietOnNotFound=true", allowed=(200, 404))
        catalog.request("PUT" if status == 200 else "POST",
                        f"{base}/styles/{style}.sld" if status == 200 else f"{base}/styles?name={style}",
                        content, content_type="application/vnd.ogc.sld+xml")
        name = layer["name"]
        feature_type = {"featureType": {
            "name": name, "nativeName": name, "title": layer["title"],
            "srs": "EPSG:4326", "projectionPolicy": "NONE", "enabled": True, "advertised": True,
            "nativeBoundingBox": definition["bounds"], "latLonBoundingBox": definition["bounds"],
        }}
        catalog.upsert(f"{base}/datastores/{store}/featuretypes/{name}.json",
                       f"{base}/datastores/{store}/featuretypes", feature_type)
        catalog.put(f"rest/layers/{workspace}:{name}.json", {"layer": {
            "enabled": True, "advertised": True, "defaultStyle": {"name": style, "workspace": workspace},
        }})

    # Workspace-scoped overrides only; other workspaces/global services are untouched.
    catalog.put(f"rest/services/wms/workspaces/{workspace}/settings", {"wms": definition["wms"]})
    print("Reference GeoServer workspace, read-only PostGIS store, three layers and SLD styles reconciled.")


if __name__ == "__main__":
    provision()
