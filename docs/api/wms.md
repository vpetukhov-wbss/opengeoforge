# Bounded WMS GetMap through the Gateway

Issue #15 implements `GET /maps/wms`, described in the versioned `/openapi/v1.json`.
The headless service needs no frontend. [ADR 006](../architecture/decisions/006_bounded-wms-gateway.md)
records the constrained profile and renderer trust boundary.

## Published profile

Only `SERVICE=WMS`, `REQUEST=GetMap`, `VERSION=1.1.1` or `1.3.0`, and `FORMAT=image/png`
are supported. One public layer is selected from `reference-points`, `reference-lines`
and `reference-polygons`. `STYLES` is omitted/empty for its fixed default, or equals that
same public layer ID. Layer IDs/styles are case-sensitive; parameter names are
case-insensitive. Duplicate parameters, unknown keys, control characters and individual
values longer than 160 characters are rejected. There are no external style documents,
arbitrary renderer URLs, vendor options, unrestricted filters, multi-layer requests,
GetCapabilities, GetFeatureInfo, WFS or write operations in this profile.

| Parameter | Contract |
| --- | --- |
| `SERVICE`, `REQUEST`, `VERSION`, `LAYERS`, `FORMAT` | Required fixed values/allowlists above |
| `SRS` | Required only for 1.1.1; `EPSG:4326` or `EPSG:3857`; do not also send `CRS` |
| `CRS` | Required only for 1.3.0; same two identifiers; do not also send `SRS` |
| `BBOX` | Required four finite, ordered numbers; axis semantics below |
| `WIDTH`, `HEIGHT` | Required integers, 1–2048 each; product at most 1,048,576 pixels |
| `STYLES` | Optional empty/default or selected public layer ID |
| `TRANSPARENT` | Optional `true`/`false`; default `true` |

| Version/CRS | BBOX order | World bounds and maximum span per axis |
| --- | --- | --- |
| 1.1.1 / EPSG:4326 | west,south,east,north (longitude/latitude) | Longitude ±180°, latitude ±90°; span ≤1° |
| 1.3.0 / EPSG:4326 | south,west,north,east (latitude/longitude) | Same geographic bounds and spans |
| Either / EPSG:3857 | minX,minY,maxX,maxY (metres) | Each coordinate within ±20037508.342789244; span ≤100000 m |

Antimeridian-wrapping and zero-area extents are rejected. The Gateway validates axis-aware
bounds and forwards their order unchanged; GeoServer performs projection. No coordinate
repair, magnitude-based CRS guessing or SRID relabeling occurs.

For example, after enabling rendering, a public-reference-mode client can request:

```bash
curl --get --fail http://127.0.0.1:5080/maps/wms \
  --data-urlencode SERVICE=WMS --data-urlencode REQUEST=GetMap \
  --data-urlencode VERSION=1.3.0 --data-urlencode LAYERS=reference-points \
  --data-urlencode FORMAT=image/png --data-urlencode CRS=EPSG:4326 \
  --data-urlencode BBOX=42.6937,23.3179,42.7017,23.3259 \
  --data-urlencode WIDTH=512 --data-urlencode HEIGHT=512 --output reference.png
```

In secured mode provide a bearer access token through your client's protected credential
handling, with `ogf.maps.read`, an exact `ogf_layer` grant and the configured signed tenant.
The [shared access policy](access-control.md) runs before WMS validation/availability.
Missing or duplicate `LAYERS` cannot identify an authorized resource: they fail 401 in
anonymous reference mode or 403 for an authenticated secured caller. A secured caller
without the exact layer grant receives 403 even for unknown IDs; an authorized unknown
ID fails the publication allowlist with 400. Metadata flags do not grant render access.

## Configuration and trust boundary

| Setting | Default / validation |
| --- | --- |
| `Wms__Enabled` | `false`; valid authorized requests receive 503 until enabled |
| `Wms__Origin` | Required when enabled; trusted canonical HTTPS origin without path, userinfo, query or fragment |
| `Wms__AllowInsecureHttp` | `false`; explicit opt-in permits HTTP on an isolated development network |
| `Wms__RenderTimeoutSeconds` | 8; startup accepts 1–10 seconds |

Named `WmsOriginRule` and `WmsTimeoutRule` compose through `ValidatingRule<T>` at startup;
named request rules compose parameter, protocol, publication, CRS, bounds and image checks.
The private target is always `/geoserver/reference/wms`. Public IDs map to fixed private
layer/style names, independently of incoming URLs/headers. Provision the private reference
workspace with the existing read-only PostGIS publication and styles before enabling it.
The current three reference layers contain synthetic CC0 data, with no private tenant rows.

Incoming bearer tokens, cookies and tenant headers are never forwarded to GeoServer.
The client follows no redirects, uses no cookie jar or ambient HTTP proxy, has at most
eight upstream connections and a three-second connection timeout. No admin credential is
mounted in the Gateway. Keep GeoServer REST/admin and service ports private; arbitrary
`/geoserver/...` routes and WFS-T are not proxied. Private-layer publication with separate
renderer credentials/tenant data needs its own security design.

The linked rendering deadline covers response headers and body reads. Caller disconnects
cancel the same work and dispose the upstream response; there are no retries. The response
is fully buffered before public headers/body start and is limited to 4 MiB even without a
Content-Length. HTTP status/content type and PNG signature/IHDR dimensions/IEND envelope
are checked. This is a bounded envelope check, not a full PNG codec/CRC/decompression check;
the trusted renderer and real-image acceptance remain separate boundaries.
The shared admission limits bound expensive requests globally and per caller, while the
private GeoServer service retains its own render time/memory limits. Cancellation requires
cooperation and is not a hard renderer process kill.

## Responses, errors and cache policy

Success is `image/png`, `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`.
Upstream cache headers, redirects, cookies and private diagnostics are not copied.
No shared image cache, ETag, conditional GET or tile warming is enabled by this route.

| Status | Type suffix under `urn:opengeoforge:problem:` | Meaning |
| --- | --- | --- |
| 400 | `invalid-wms-request` | Named request rules failed; `errors.query` contains safe messages |
| 400 | Standard HTTP problem | Framework integer binding rejected a malformed/overflowing dimension |
| 401 / 403 / 429 | Shared access/admission types | Identity, exact layer/tenant/scope or work budget denial |
| 502 | `wms-upstream-failure` | Network, upstream HTTP/OGC error, redirect, body limit or PNG envelope failure |
| 503 | `wms-unavailable` | Rendering disabled |
| 504 | `wms-timeout` | Rendering deadline observed |
| 504 | `request-timeout` | Shared endpoint deadline observed first |

Errors use `application/problem+json`, no-store, path-only `instance` and `traceId`;
no upstream URL, XML, token, exception message or query value is included. Malformed
integer binding returns safe 400 consistently in Development and Production. Other
transport/proxy failures remain outside the application error boundary.

## Verification and rollback

Run the backend and [generated-consumer checks](layer-catalogue.md#run-and-generate-a-consumer).
The Wms test folder exercises allowlists/bounds, real signed user/service claims,
safe failures, known/unknown-length body limits, timeout/caller cancellation and recovery.
A loopback Kestrel renderer exercises the native HTTP handler's cookie and redirect behavior.
The generated strict TypeScript consumer uses uppercase protocol parameters and the binary
response option, consumes typed 400/503 errors and rejects undocumented operations/keys.

Development stack CI compares decoded Gateway PNG pixels with the actual private GeoServer
fixture for all three layers, includes an empty-extent control, verifies both versions'
EPSG:4326 axis order and EPSG:3857 rendering, and checks real user/service 401/403/400 cases.
`artifacts/wms-gateway` retains synthetic PNGs and sanitized evidence; no tokens/keys are
uploaded. Consult the current PR's checks for execution evidence.

There is no database migration. Disable `Wms__Enabled` or roll back the secured image with
matching access settings. Do not disable identity enforcement to recover a private deployment.
Public WMTS/MVT remains #17. The [reference map](../development/browser-map.md) exercises WMS through the Gateway; production rollout is not yet verified.

References: [GeoServer 3 WMS basics and axis order](https://docs.geoserver.org/3.0.x/en/user/services/wms/basics/),
[GetMap parameters](https://docs.geoserver.org/3.0.x/en/user/services/wms/reference/).
