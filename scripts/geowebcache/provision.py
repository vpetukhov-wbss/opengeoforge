#!/usr/bin/env python3
"""Reconcile the private reference cache; changing quotas restarts GeoServer."""

import xml.etree.ElementTree as ET

from policy import GeoServerCatalog, POLICY, ROOT, compose, grid_definition, layer_definition, restart


def main() -> None:
    catalog = GeoServerCatalog()
    path = f"gwc/rest/gridsets/{POLICY['grid']}.xml"
    status, content = catalog.request("GET", path, allowed=(200, 404))
    expected = grid_definition()
    if status == 404:
        catalog.request("PUT", path, ET.tostring(expected), content_type="application/xml")
    else:
        current = ET.fromstring(content)
        # Grid changes can invalidate existing tiles. Refuse an in-place migration.
        for name in ("name", "srs/number", "tileWidth", "tileHeight", "alignTopLeft"):
            if current.findtext(name) != expected.findtext(name):
                raise RuntimeError("Managed grid drift: use a new versioned grid name for migration.")
        for name in ("resolutions/double", "extent/coords/double"):
            actual = [float(node.text) for node in current.findall(name)]
            desired = [float(node.text) for node in expected.findall(name)]
            if len(actual) != len(desired) or any(abs(a - b) > 1e-8 for a, b in zip(actual, desired)):
                raise RuntimeError("Managed grid geometry drift: refusing implicit tile invalidation.")
        if [node.text for node in current.findall("scaleNames/string")] != [
            node.text for node in expected.findall("scaleNames/string")
        ]:
            raise RuntimeError("Managed matrix-name drift: use a new versioned grid name.")
    for layer in POLICY["layers"]:
        path = f"gwc/rest/layers/{layer}.xml"
        document = layer_definition(ET.fromstring(catalog.request("GET", path)[1]))
        catalog.request("PUT", path, ET.tostring(document), content_type="application/xml")

    # In GWC 2.0.2 diskquota REST PUT only changes memory. Persist atomically and
    # restart to load both enforcement scheduling and configuration from disk.
    changed = compose("exec", "-T", "--user", "root", "geoserver", "sh", "-ec", """
target=/opt/geowebcache/geowebcache-diskquota.xml
before=$(stat -c '%u:%g:%a' /opt/geowebcache)
# DefaultStorageFinder silently falls back if the runtime user cannot write here.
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
""", body=(ROOT / "deploy/geowebcache/geowebcache-diskquota.xml").read_bytes())
    if changed == b"changed":
        restart()
    print("Reference tile allowlist and persistent LRU quotas reconciled.")


if __name__ == "__main__":
    main()
