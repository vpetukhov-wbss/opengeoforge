# Synthetic reference fixture

The coordinate literals and descriptive fixture names in migration `002` are hand-authored
OpenGeoForge test data, dedicated under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/).
They are not derived from OpenStreetMap or another map dataset. This dedication applies to
the fixture data; repository code retains its Apache-2.0 license.

| Feature | Stable UUID suffix | Geometry |
| --- | --- | --- |
| Sofia verification point | `000001` | `(23.3219, 42.6977)` |
| Synthetic verification line | `000002` | Three points crossing the verification point |
| Synthetic verification area | `000003` | Closed counterclockwise rectangle containing both |

The point is an approximate map anchor in Sofia, Bulgaria. The line/area are illustrative;
they do not represent surveyed roads, parcels, ownership or administrative boundaries.
Source and stored CRS are **EPSG:4326**, **2D longitude then latitude**; Z/M and curves are
rejected by typed geometry columns. No transformation, repair or precision reduction occurs.
The source row records URI, license, SRID, dimensions and coordinate order.

IDs, names, provenance and coordinates are deterministic. Initial version tokens are random
UUIDs; migrations run once and reruns preserve tokens and application edits. These layers
are not published until #10. Use a map center of `[23.3219, 42.6977]` and a verification BBOX
of `[23.319, 42.695, 23.325, 42.701]` in longitude/latitude.
