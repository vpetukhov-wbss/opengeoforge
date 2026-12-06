# Private reference tile-cache lifecycle

This implements #11 after the [GeoServer publication](geoserver-reference.md), using its
unchanged pinned image and existing tile volume. No new public endpoint, database migration,
extension or service is added. GeoWebCache owns the tile cache; Redis is not a tile store.

## Apply and inspect

Run the existing database and GeoServer provisioning first, then from the repository root:

```bash
python3 scripts/geowebcache/provision.py
```

The command manages only the three reference tile layers, one versioned grid, and the
development stack's global/per-layer quota policy. It preserves catalog IDs and the
read-only PostGIS store. Run one operator/provisioning process at a time; these operations
are not an atomic transaction. A quota-file change restarts GeoServer and waits for health;
run this during a development maintenance window. Repeating unchanged provisioning does
not restart the service. Grid geometry drift fails rather than implicitly deleting tiles.

[`reference.json`](../../deploy/geowebcache/reference.json) owns the allowlist:

| Setting | All three `reference:reference_*` layers |
| --- | --- |
| Grid | `opengeoforge-webmercator-v2`, EPSG:3857, world origin, top-left WMTS rows |
| Tile / metatile | 256×256 pixels / 1×1 tiles; zero gutter |
| Format | `image/png` only; default styles, no additional parameter variants |
| Supported and cached zoom | 12–16 inclusive; matrix identifiers `12` … `16` |
| Reference region | West 23.31, south 42.69, east 23.34, north 42.71, transformed from EPSG:4326 |
| Disk / client expiration | No time-based disk expiry / 60 seconds client max-age |
| Maximum operator work | One layer and zoom per call; 1, 2, 6, 16 or 36 candidate tiles at z12…16; hard guard 64 |

Tile-aligned coverage extends to the intersecting tile edges. Other grids, formats, zooms
and tiles outside that coverage are rejected by GWC WMTS. `zoomStart`/`zoomStop` constrain
coverage: `minCachedLevel`/`maxCachedLevel` alone would allow uncached pass-through at
other zooms. These are private service settings, not public Gateway authorization; #14/#15
must enforce their own authenticated route/query bounds before any public exposure.

This custom grid contains exactly five resolutions, with WMTS matrix names `12` … `16`.
GWC's internal indices are **0 … 4**. Layer `zoomStart`/`zoomStop` and native REST
truncation use those indices; the operator command and WMTS requests use the matrix names.
Do not substitute one numbering scheme for the other. The pinned quota implementation
indexes coverage arrays by the internal level, so a subset beginning at internal level 12
can break eviction. The five-level grid keeps the external contract and zero-based accounting.

Disk expiration uses GWC's explicit `CACHE_NEVER_EXPIRE` value **-2**. Quota eviction and
explicit truncation still remove tiles when time-based expiration is disabled.

Use `reference/gwc/service/wmts` for consistent rendering in this workspace. GeoServer
catalog isolation is **not GWC authorization**: the pinned server can serve an already
cached tile through the global `gwc/service/wmts` path without an internal WMS render.
CI records this with authenticated internal requests. Both routes remain private; future
public layer authorization belongs at the Gateway, and must not rely on workspace isolation.
The authenticated internal transport also supports GWC REST and WMTS, bounds responses to
1 MiB/30 seconds, follows no redirects and keeps credentials out of argv and logs. Inspect
`gwc/rest/gridsets/<grid>.xml`, `gwc/rest/layers/<layer>.xml` and
`gwc/rest/diskquota.xml` through `GeoServerCatalog` in the same private stack. Do not export
full server/catalog configuration or add public admin ports.

## Disk quota and eviction

[`geowebcache-diskquota.xml`](../../deploy/geowebcache/geowebcache-diskquota.xml) enables
LRU eviction, checks every 10 seconds and one cleanup worker. This pin accounts tile-blob
bytes; the legacy `diskBlockSize` field is no longer an effective setting.
Each reference layer has a 64-MiB target. The separate global 64-MiB pool applies to layers
without an explicit quota; it does **not** cap the three explicit targets. Their configured
sum plus fallback is 256 MiB. Metadata, quota indexes, filesystem allocation and temporary
overshoot consume additional space. These asynchronous targets do not prevent disk-full
conditions; production storage needs headroom, monitoring and reviewed capacity limits.

The policy XML, grid configuration, PNGs and default embedded HSQL quota accounting live
under `/opt/geowebcache` on `geowebcache_tiles`. The GeoServer catalog/security and PostGIS
remain in their separate volumes. Quota policy installation uses a fixed path and atomic
replacement, then restarts only GeoServer; the [decision record](../architecture/decisions/002_reference-tile-cache.md)
explains why this pin's REST PUT alone is insufficient for persistence/scheduling.

## Seed, truncate and rebuild

Only the three known layer names, z12–16, PNG and the committed reference region are
accepted. There is no arbitrary BBOX, CQL, SQL, external URL or all-layer maintenance input.

```bash
python3 scripts/geowebcache/maintain.py seed reference:reference_points --zoom 16
python3 scripts/geowebcache/maintain.py truncate reference:reference_points --zoom 16
python3 scripts/geowebcache/maintain.py reseed reference:reference_points --zoom 16
```

`seed` warms the allowlisted tiles through sequential requests to the isolated workspace's
WMTS endpoint, allowing existing tiles to be reused. `truncate` submits one bounded native
GWC REST truncation task and polls its XML status. `reseed` truncates then warms the same
region. Repeat for lines/polygons or other supported zooms as needed. There is one active
request/thread per command, no native background render seed job, and a 180-second operation
budget checked between requests (an in-flight HTTP request can take up to 30 additional
seconds). This small synchronous reference workflow is not the durable worker planned in #19.

The command rejects existing pending/running tasks on that layer and fails on an aborted
truncation task. A polling timeout does not cancel a server truncation job; inspect
`gwc/rest/seed/<layer>.xml` before retrying. A warming failure leaves an ordinary partial
cache and can be retried. Serialize operators to avoid the preflight/submission race.

After a reference style or source-data change, truncate every affected supported zoom
and optionally seed again. Client caches can retain the previous image for up to 60 seconds.
Reconciliation alone is not a freshness guarantee. Automatic mutation-driven invalidation
and durable background orchestration remain #19 and later worker tasks.

If the tile volume is lost, retain PostGIS, the GeoServer catalog and existing credentials.
Recreate/start GeoServer with an empty tile volume, rerun tile provisioning, then request
or seed the bounded reference tiles. The first request is a MISS; the next is a HIT.
No database bootstrap/migration or feature reload is needed for this cache-only recovery.
Do not use `docker compose down --volumes` on retained development/production data.

## Real acceptance evidence

`scripts/ci/verify-geowebcache.py` runs only under a disposable `opengeoforge-ci-*` project,
after real PostGIS and GeoServer checks. It verifies:

- effective quota and layer settings, repeated reconciliation and restart persistence;
- seed of all three layers at z16 and real PNG cache HITs, at most 108 candidate tiles total;
- rejection of JPEG, another CRS grid, zooms 11/17 and an out-of-region tile;
- observed authenticated cache reuse on the private global route, without treating workspace isolation as authorization;
- actual tile eviction after temporarily reducing the point-layer quota to 1 KiB;
- truncate to zero PNG files and reseed, then preservation across restart;
- removal/recreation of exactly the tile volume identified from the GeoServer mount;
- restored committed policy and MISS → HIT rendering after complete cache loss;
- unchanged digest of all three PostGIS rows, including IDs, geometry, source and versions.

The `geowebcache-reference-evidence` Actions artifact retains only the synthetic PNGs and
sanitized JSON settings, counts, elapsed times and spatial digest for seven days. The PR
links actual passing runs; local XML/Python/Compose parsing alone does not establish these
runtime results. This cache test does not establish production backups, multi-node behavior,
public permissions, full-disk behavior or automated invalidation.

Rollback means applying a previously reviewed policy and rerunning provisioning on retained
volumes. Quota changes restart the service. A changed grid needs a new versioned name and
an explicit cache migration; deleted tiles can be regenerated, deleted PostGIS data cannot.
