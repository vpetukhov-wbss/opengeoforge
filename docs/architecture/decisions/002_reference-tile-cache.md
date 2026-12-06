# ADR 002: Bounded reference GeoWebCache policy and persistent quotas

Status: proposed in #11 for the development/CI reference stack.

## Decision and reason

Use the GeoWebCache **2.0.2** bundled with the unchanged GeoServer **3.0.2** image.
GWC owns rendered PNG tiles in `geowebcache_tiles`; Redis remains an application cache.
PostGIS and the GeoServer catalog have separate volumes. Use one versioned EPSG:3857
grid and restrict each reference layer's coverage, zooms, format and metatile dimensions.
Keep maintenance to one layer, one zoom, one thread and at most 64 candidate tiles.
Warm this small region synchronously through the isolated workspace WMTS endpoint;
use native GWC REST only for bounded truncation. This keeps rendering on the same
workspace/style boundary as normal tile requests without background seed job management.

Use only the five resolutions corresponding to web zooms 12–16, named `12` … `16` in
WMTS, with internal GWC indices 0–4. In the pinned implementation,
[`PagePyramid.toGridCoverage`](https://github.com/GeoWebCache/geowebcache/blob/2.0.2/geowebcache/diskquota/core/src/main/java/org/geowebcache/diskquota/storage/PagePyramid.java)
allocates an array by subset level count and indexes it by internal level. A subset starting
at internal level 12 can therefore break quota eviction. Contiguous zero-based internal
levels preserve the intended external matrix names and avoid changing the image pin.

Enable LRU disk quotas from a committed XML policy. In the pinned GWC implementation,
the diskquota REST PUT updates the in-memory config but neither saves it nor reschedules
the monitor. Therefore the private operator command atomically installs that one XML file
in `/opt/geowebcache` and restarts GeoServer when its bytes change. The existing
`GEOWEBCACHE_CACHE_DIR` property selects that config directory as well as tile storage.
Effective REST inspection and a real eviction test verify enforcement after startup.

## Alternatives and consequences

REST-only quota changes would be lost on restart. A read-only bind mount would complicate
GWC's own config save/replacement behavior. Redis tile duplication adds a second cache
owner. There is no need for another image, extension, external quota database or worker.
The bundled JDBC quota store defaults to embedded HSQL in the tile volume.

Quota installation causes a brief interruption in this single-node development stack.
Quotas are asynchronous eviction targets, not a filesystem reservation or a hard capacity
limit: keep disk headroom and monitor free space before production. An explicit layer
quota is excluded from the global pool; the three 64-MiB layer targets plus a separate
64-MiB fallback pool total 256 MiB of configured targets, excluding metadata/overshoot.

Catalog workspace isolation is not a GWC security boundary: cached tiles can be reused on
the private global WMTS path. Keep GWC private and require future Gateway layer authorization.

The provisioner refuses geometry changes to an existing named grid. Introduce a new grid
version and explicitly retire old cached data in a reviewed migration. Style/data changes
need bounded truncate/rebuild; automated edit invalidation remains #19.

## Verification and rollback

See the [tile-cache runbook](../../development/tile-cache.md). CI must demonstrate effective
settings, rejected combinations, seed/truncate/reseed, real quota eviction, restart
persistence and removal/recreation of **only** its disposable tile volume. Spatial IDs,
geometry, source metadata and version tokens must remain unchanged throughout.
Reapplying a reviewed earlier policy restores settings; deleted tiles are regenerated from
PostGIS and styles. This is not a production backup/restore procedure.

Pinned source evidence: [GeoServer GWC dependency](https://github.com/geoserver/geoserver/blob/3.0.2/src/pom.xml),
[config path selection](https://github.com/geoserver/geoserver/blob/3.0.2/src/gwc/src/main/java/org/geoserver/gwc/config/GeoserverXMLResourceProvider.java),
[quota REST](https://github.com/GeoWebCache/geowebcache/blob/2.0.2/geowebcache/diskquota/core/src/main/java/org/geowebcache/diskquota/rest/controller/DiskQuotaController.java),
[scheduled monitor](https://github.com/GeoWebCache/geowebcache/blob/2.0.2/geowebcache/diskquota/core/src/main/java/org/geowebcache/diskquota/DiskQuotaMonitor.java).
