# ADR 006: Allowlisted WMS GetMap with bounded buffered responses

Status: accepted for #15; production rollout requires separate evidence.

## Context

The reference PostGIS/GeoServer workspace and common layer policy exist. Headless clients
need map pixels through the Gateway while GeoServer administration and private service
addresses remain unreachable through the public routing surface. WMS version/CRS axis
differences and unbounded renderer parameters require an explicit contract.

## Decision

Expose one GET route, `/maps/wms`, for GetMap 1.1.1/1.3.0, PNG, three reviewed single-layer
public IDs, fixed styles and EPSG:4326/3857. Named validation rules enforce the allowlists,
axis-aware finite bbox, image dimensions and total pixel count. Reject unknown/duplicate
parameters, arbitrary URLs, external styles and unrestricted filters. No generic reverse
proxy or full WMS discovery surface is introduced.

Declare Render metadata using one trusted query-parameter name. The existing policy
requires the operation scope, exact single-layer grant and configured signed tenant;
catalogue permissions intersect the same policy with the explicit Wms publication flag.
No resource can be selected from a duplicate/missing layer value. Default rendering is off.

Rebuild the upstream request against a startup-validated origin and fixed workspace path,
using no incoming credentials/cookies or admin secret. Disable redirects, cookies and
ambient proxy use. Bound HTTP connections, connection/render time and both known/unknown
response sizes. Fully buffer at most 4 MiB before returning PNG, checking its envelope
and requested dimensions. Forward caller cancellation through response body I/O and dispose
resources on every path. Preserve the shared expensive-operation admission limits.

Success and safe correlated Problem Details are no-store. Never forward renderer XML,
private diagnostics, cookies, redirect locations or cache policy. Private rendering keeps
its independent server time/memory budget. Use real decoded fixture pixels and empty/axis
controls in disposable CI, in addition to HTTP/access/cancellation tests.

## Alternatives and consequences

| Alternative | Decision |
| --- | --- |
| Generic YARP pass-through / arbitrary query forwarding | Rejected; unnecessary upstream selection and OGC/vendor surface |
| Streaming unchecked renderer bytes | Rejected here; a late body/size/error failure cannot safely replace a started PNG |
| Admin credential forwarded or mounted in Gateway | Rejected; reviewed synthetic workspace needs no admin authority |
| PNG decoder dependency in Gateway | Deferred; bounded envelope checks, trusted renderer and full decoded CI comparison suffice for this profile |
| Cached shared images or GetCapabilities | Deferred; authorization-aware cache/discovery needs a separate contract |
| WMTS/MVT, browser app, private tenant stores | Separate roadmap slices #17/#16 and future publication work |

Buffering costs up to a bounded 4 MiB response plus validation/copy buffers per admitted
render; concurrency limits are part of the memory envelope. PNG envelope validation does
not promise CRC/decompression safety for an untrusted renderer. Coordinate validation does
not transform data, and cooperative cancellation cannot forcibly terminate renderer work.

See [WMS configuration, protocol limits, evidence and rollback](../../api/wms.md).
