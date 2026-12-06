# Repeatable private GeoServer reference publication

This implements #10 for the existing development/CI stack, using GeoServer **3.0.2** and
the unchanged immutable image pin. PostGIS support and SLD 1.0 are built into that image;
no additional extensions, community modules or startup downloads are required. The database
fixture/roles from #9 must be provisioned first. This is not a public Gateway map route or
a production deployment; those are later increments.

## Provision from a fresh or retained development volume

From the repository root, keep the existing credentials and named volumes:

```bash
python3 scripts/dev/init.py
docker compose --file compose.yaml up --detach --wait --wait-timeout 300
bash scripts/db/bootstrap.sh
python3 scripts/db/migrate.py
python3 scripts/geoserver/provision.py
```

The `up` step also mounts the new internal HTTP client script when upgrading an existing
container. Python 3.10+ and Docker Compose run on the host; the existing GeoServer container
supplies curl. There is no new runtime service/image or Python package dependency.

Run the last command again at any time to reconcile the managed configuration. The command
does not migrate the database, reset features, restart the server or delete any resources.
Run one provisioning process at a time; it is a bounded sequence of REST operations, not
an atomic catalog transaction. A partial failure exits nonzero and can be retried after
correcting the cause. It never silently treats an unexpected HTTP error as absence.

## Versioned ownership and connection

[`deploy/geoserver/reference.json`](../../deploy/geoserver/reference.json) owns:

| Resource | Managed definition |
| --- | --- |
| Workspace | `reference`, isolated; no change to the global default workspace |
| Namespace | `urn:opengeoforge:reference` |
| Store | `reference_postgis`, host `postgres:5432`, database `opengeoforge`, schema `rendering` |
| Database login | `opengeoforge_render_reader`, not the bootstrap/migration/writer login |
| Layers | `reference_points`, `reference_lines`, `reference_polygons` |
| Default styles | Workspace-scoped SLD files of the same names under `deploy/geoserver/styles` |
| Native/declared CRS | EPSG:4326 with native handling; no relabeling of another source CRS |
| Workspace WMS | Advertise EPSG:4326/EPSG:3857; 10-second rendering and 16-MiB request-memory limits |

When creating the local WMS override, the provisioner copies the installed global service's
protocol name, supported-version descriptors and schema-base URL, then applies the versioned
reference overrides. It does not update the global service or assume that a partial local
service definition inherits those protocol fields automatically.

The read-only render role can select only the approved database views. GeoServer cannot
write base application tables or apply migrations. The store uses a small 1–4 connection
pool, validated connections and prepared statements. Its runtime password is read from the
existing local render secret and sent through stdin; no secret is present in the JSON file.

Bounding boxes intentionally cover the small fixture extent, not the entire world. They
are explicitly configured in longitude/latitude for catalog metadata. These three
synthetic datasets are not survey/parcel boundaries. See the [fixture source and CC0
dedication](../../database/fixtures/README.md).

The red point, blue line and translucent teal polygon use built-in vector symbolizers.
They reference no remote icons, fonts or external styles. The normal SLD parser is used
on upload; `raw=true` and unvalidated style passthrough are not used.

## Private authentication and secret handling

The provisioning transport executes curl **inside the GeoServer container** against
`http://127.0.0.1:8080/geoserver/rest/...`. It accepts no external base URL, follows no
redirects, bounds response size/time and keeps admin credentials out of argv and output.
A mode-0600 temporary curl config is removed on exit; request bodies are sent on stdin.
The Python wrapper never prints raw response bodies or transport stderr because they can
contain server diagnostics or sensitive store configuration. Failures report method,
resource path and status; inspect detailed server diagnostics locally without publishing
unredacted catalog exports/logs. Do not enable shell tracing or curl verbose output.

Only GeoServer's existing admin secret is mounted in that container. The host provisioning
process reads the render password from `.local/development/secrets`; it does not add a
bootstrap/migration/writer credential to GeoServer. GeoServer persists its store credential
in its protected data directory using its own security configuration. Treat the entire
GeoServer volume and backups as sensitive; never commit/export them into CI artifacts.

Base Compose publishes **no host ports**. REST/admin endpoints remain internal. The optional
existing admin overlay remains localhost-only; the provisioner does not enable it. Anonymous
REST access is explicitly tested as denied. Private WMS access is for internal services;
future public access must pass through the authorized/bounded Gateway (#14/#15).

## Bounded WMS verification and axis order

CI requests 512×512 PNGs with `tiled=false`, a small fixed BBOX and a bounded HTTP response.
It identifies the known feature at the center pixel through GetFeatureInfo and compares
nonblank output against an empty control extent for each geometry type.

The same reference image is checked with these **different** BBOX contracts:

| WMS contract | CRS | BBOX order | Verification BBOX |
| --- | --- | --- | --- |
| 1.1.1 | EPSG:4326 | west,south,east,north | `23.3179,42.6937,23.3259,42.7017` |
| 1.3.0 | EPSG:4326 | south,west,north,east | `42.6937,23.3179,42.7017,23.3259` |
| 1.3.0 | EPSG:3857 | minx,miny,maxx,maxy in metres | Transform the WGS84 bounds; do not assign a new SRID to unchanged numbers |

WMS 1.1.1 and correctly ordered 1.3.0 output must have identical image scanlines/palettes
after PNG metadata/compression are excluded. Intentionally wrong 1.3.0 ordering must give
different output. EPSG:3857 is separately rendered through GeoServer's actual reprojection.
This does not establish other WMS/WFS versions or arbitrary CRS behavior.

The test runner `scripts/ci/verify-geoserver.py` requires a disposable `opengeoforge-ci-*`
project. It runs after the real spatial migration/role checks and verifies:

- two provisioning runs have identical managed resources/settings/style hashes and no duplicates;
- managed title, layer enabled-state and SLD drift are restored by another run;
- capabilities advertise the intended layers and geographic/projected CRS;
- each shape renders at the known location, with matching feature identification;
- reference catalog, styles and rendering survive a GeoServer restart;
- provisioning stdout/stderr contain none of this CI project's credential values.

The `geoserver-reference-evidence` Actions artifact contains only synthetic PNG images and
a whitelist of non-secret catalog fields/style hashes. It is retained for seven days.
No store response, password, server data directory or raw server log is uploaded. Review
`reference-composite.png` for the red point over the blue line inside the teal polygon.
Local JSON/XML/Compose parsing does not prove runtime rendering; the PR links actual CI runs.

## Drift recovery, cache decision and rollback

1. Inspect the managed source files and confirm the database/credentials match this environment.
2. Keep the existing GeoServer/PostgreSQL volumes and local credentials. Do not reset them.
3. Rerun `python3 scripts/geoserver/provision.py`. It creates missing managed resources and
   updates the listed fields/styles in place. It leaves unrelated resources untouched.
4. Check internal WMS output and the expected layer/style associations. Fix upstream source
   changes in Git so the next reconciliation does not undo an intentional change.

Unknown extra layers/styles are not deleted or renamed automatically. Identify their owner
and plan any removal separately. The strict CI inventory assumes its newly created, dedicated
reference workspace; the normal provisioner does not purge a developer's additions.
If the catalog is unreadable rather than ordinary field/style drift, restore the GeoServer
data directory and its security material from a matching backup, then reconcile. Tested
disaster recovery/production backups remain #27.

These are private reference layers and CI bypasses the tile cache. This change does not
seed, truncate or rebuild GeoWebCache. An existing cached environment can retain old tiles
after a style/catalog change: coordinate targeted invalidation before serving that rollout.
The separate [tile-cache increment](tile-cache.md) implements #11's grid, quota and bounded
manual maintenance/recovery policy. Mutation-driven invalidation remains #19; do not mistake
a successful uncached WMS request for a cache-invalidation test or production release approval.

To roll back managed settings/styles, check out their previous reviewed versions and rerun
the provisioner against the retained environment. This does not undo #9's database schema,
remove newly created resources or clear tiles. A source-only revert also does not alter a
live catalog. No production deployment, credential rotation or destructive reset is part
of this increment.

## Primary references

- [GeoServer 3 REST data stores](https://docs.geoserver.org/3.0.x/en/user/rest/api/datastores/)
- [Feature types](https://docs.geoserver.org/3.0.x/en/user/rest/api/featuretypes/)
- [Workspace styles and SLD validation](https://docs.geoserver.org/3.0.x/en/user/rest/api/styles/)
- [WMS versions and axis ordering](https://docs.geoserver.org/3.0.x/en/user/services/wms/basics/)
