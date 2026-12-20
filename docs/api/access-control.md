# Gateway identity, layer access and work budgets

Issue #14 implements `Features/AccessControl` and [ADR 005](../architecture/decisions/005_layer-access-control.md).
The headless Gateway validates signed access tokens itself. Its catalogue, feature list,
feature detail, identify and [WMS GetMap](wms.md) routes use one layer policy. WMS uses
`WithLayerAccess(Render, "LAYERS")` to select one exact query-layer grant. WMTS/MVT remain #17. No browser,
API-key issuer, login endpoint or identity-provider administration is included.

## Deployment modes

The default `AccessControl:Enabled=false` serves only the three reviewed synthetic CC0
reference layers anonymously. Feature queries still require their separate opt-in. This
profile accepts no Authority, Issuer, Audience, SigningKeysFile or TenantId settings, so
leaving identity configuration behind while disabling enforcement fails startup. It does
not permit anonymous editing or publishing additional private layers. Keep the underlying
PostGIS publication views restricted to the approved synthetic source.

For user/application access set `AccessControl__Enabled=true`, configure one identity mode
below, and provision scoped tokens in a trusted OAuth2/OIDC provider. Both user tokens and
client-credentials tokens require a stable `sub`; service tokens may also carry `client_id`.
The Gateway does not issue tokens or infer permissions from an admin role.

| Setting | OIDC discovery mode | Pinned public-key mode |
| --- | --- | --- |
| `AccessControl__Authority` | Required trusted HTTPS issuer/discovery base | Empty |
| `AccessControl__Issuer` | Optional explicit expected HTTPS issuer; otherwise discovery issuer | Required expected HTTPS issuer |
| `AccessControl__Audience` | Required exact API audience, nonblank and at most 256 characters | Same |
| `AccessControl__SigningKeysFile` | Empty | Absolute existing **public JWKS** file, 1–16,384 bytes |
| `AccessControl__TenantId` | Optional lowercase deployment tenant ID, 1–64 ASCII letters/digits/hyphens | Same |
| `AccessControl__AllowedOrigins__0` | Optional exact browser origin; up to 16 distinct origins | Same |

Only RS256 signatures with RSA keys of at least 2048 bits and token types `at+jwt` or `JWT`
are accepted. Issuer, audience, signature, expiration and not-before are validated with
30 seconds of clock tolerance. Tokens need an explicit expiration and a single nonblank
`sub` of at most 256 characters. Scope/tenant/client claims must be unambiguous and bounded;
there are at most 64 exact layer grants. Invalid signatures, malformed tokens or ambiguous
identity claims receive 401 without identity-provider diagnostics.

OIDC metadata/JWKS retrieval requires HTTPS, uses a five-second backchannel timeout and the
framework's discovery/key-refresh behavior. Authority and any local key file are trusted
deployment configuration, never request inputs. Pinned mode supports 1–4 distinct `kid`
values, public RSA signing keys only, no private parameters; provision readable file mounts
for the API account. Pinned files are loaded at process startup: replace the public key
set and restart for rotation, retaining overlap with
unexpired tokens. No private signing key belongs in the Gateway.

## Claims and common policy

For example, the identity provider may issue signed claims with `sub="user-123"`,
`scope="ogf.layers.read ogf.features.read"`, `ogf_layer=["reference-points"]` and, for a
tenant-bound deployment, `tenant_id="tenant-a"`. These are claim examples, not bearer tokens.

| Operation | Required scope | Resource check |
| --- | --- | --- |
| Catalogue list | `ogf.layers.read` | Only return entries with an exact `ogf_layer` grant |
| Catalogue detail | `ogf.layers.read` | Exact grant for route `layerId` |
| Feature list/detail/identify | `ogf.features.read` | Exact grant for route `layerId` |
| WMS GetMap | `ogf.maps.read` | Exact grant for the single `LAYERS` value; rendering also requires Wms opt-in |
| Future edits | `ogf.features.write` | Same policy foundation; no edit routes implemented here |

Scope names and public layer IDs are case-sensitive. Scopes are space-delimited; wildcard
layer grants are rejected. A valid discovery token with no granted layers gets an empty
list. `permissions` in catalogue metadata intersects configured capabilities with the
caller's scopes/grants; `delivery` continues to describe configured publication. Those
flags do not replace endpoint authorization. A feature UUID, alternative feature route,
admin role, query parameter or client-supplied tenant header cannot grant layer access.
In reference-only deployments an unknown layer gives 404 after applicable access checks.
With the workspace directory enabled, secured non-reference layer requests use the live
[workspace authorization policy](workspace-membership.md). An unknown or unauthorized
workspace layer receives the same 403 for an authenticated caller.

WMS applies its publication allowlist with 400 after authorization. A missing or
duplicate `LAYERS` cannot identify an authorized resource and fails closed before WMS
parameter validation (401 in anonymous reference mode; 403 for authenticated callers).

When TenantId is set, every application request requires a signed `tenant_id` equal to it.
Missing/wrong tenant returns 403; headers and query strings cannot override it. This is
**deployment tenant isolation**. The current three-layer store contains only reference
fixtures; there is no shared private multi-tenant store or database RLS in this slice.
Any future private publication/data adapter must bind the verified tenant and preserve
storage isolation. A token layer grant never publishes an otherwise hidden source row.

Mapped routes without operation metadata fail closed through the fallback policy. Health
and the public OpenAPI document explicitly allow anonymous access and contain no identity
configuration. Unmapped routes and framework method rejections retain 404/405. OpenAPI
advertises HTTP bearer authentication, with a document security requirement in secured mode.

## Administrative access context

`GET /api/v1/admin/context` returns `AdminContextResponse` for the current authenticated
caller in a secured deployment. The operation declares bearer authentication in OpenAPI
in both deployment modes.

| Response field | Source |
| --- | --- |
| `canReadPlatform` | The exact `ogf.admin.platform.read` scope |
| `canWritePlatform` | The exact `ogf.admin.platform.write` scope with an auditable issuer and subject |
| `canDelegatePlatform` | The exact `ogf.admin.platform.delegate` scope with an auditable issuer and subject |
| `workspaceIds` | Up to 64 current active Workspace Administrator assignments with `ogf.admin.workspace.read` when the directory is enabled |
| `workspaceNames` | Display names keyed by the same live workspace IDs. Empty in the reference profile. |
| `canWriteWorkspace` | The caller has a live administrator assignment and the exact `ogf.admin.workspace.write` scope. Only applies to the listed workspaces. |
| `platformGrantScopes` | Signed operation scopes a platform delegate can assign. Null for other callers. Layer access still requires the owning workspace's explicit grants. |

Directory-enabled deployments resolve exact issuer and subject assignments from
PostgreSQL. A caller with only a workspace read scope and no current assignment receives
403. When the directory is disabled, the reference profile can still return up to 64
validated signed `ogf_workspace_admin` claims as context hints. If a deployment tenant is
configured, the token must match it.

The panels can use the response to show the appropriate navigation. Workspace existence,
current membership and resource access are checked by the corresponding administration
operations as those contracts are added. The [platform workspace directory](workspace-directory.md)
requires the exact read or write scope for each operation. Layer access requires its own scopes and
grants. Successful and denied responses use `Cache-Control: no-store`.

## Admission, deadlines and CORS

All `/api/v1` and `/maps` requests pass the following in-process admission chain with no
waiting queue. Expensive operations are Query, Render and Edit. Authenticated caller
partitions use the validated `(tenant_id, sub)`; anonymous callers share a budget per
connection IP. Spoofed forwarding headers and unvalidated JWT contents are not identities.

| `AccessLimits` setting | Default | Startup bounds |
| --- | --- | --- |
| `RequestsPerMinute` | 120 | 1–10,000 per caller |
| `GlobalRequestsPerMinute` | 600 | 1–100,000 per process |
| `ConcurrentRequests` | 16 | 1–256 application requests |
| `ConcurrentQueries` | 8 | 1–8 expensive operations; no greater than ConcurrentRequests |
| `ConcurrentQueriesPerCaller` | 2 | 1–ConcurrentQueries |
| `RequestTimeoutSeconds` | 12 | 1–30 seconds |

Rates are initially full token buckets: the configured value is both burst capacity and
the refill rate per minute. The native partition helper replenishes by elapsed time on a
shared timer, so a 120/min bucket can admit its initial 120 plus tokens restored while
requests are in transit (about 2/second). This is not a strict count in a rolling or fixed
one-minute window. Exhaustion/concurrency contention returns 429 immediately with `Retry-After`
seconds and safe Problem Details. Concurrency rejection uses a one-second retry hint;
clients should back off rather than assume a reservation. Rejected requests may consume
an earlier bucket's tokens. Admission precedes authorization, so an exhausted request may
receive 429 before its 401/403. Health/OpenAPI are outside these application budgets.

The endpoint timeout cancels RequestAborted and returns a safe 504 when cancellation is
observed before a response starts. Handlers/dependencies must observe cancellation; this
is not a hard process kill or a promise to replace a partially streamed response. Existing
[feature budgets](feature-queries.md) still bound bbox, row/vertex count, database pool,
SQL statement/lock/command and query I/O deadlines. Leases release after completion or
observed cancellation. These limits are per process, not distributed quotas or perimeter
DDoS protection; scaling, edge controls and capacity evidence remain separate work.
The host owns and disposes both the chain and all inner partition limiters at shutdown.

AllowedOrigins is empty by default. Configure canonical exact HTTPS origins (HTTP loopback
is allowed for local clients), with no wildcard, trailing slash, path, credentials, query
or fragment. Allowed cross-origin requests use GET, POST, PUT or DELETE and Authorization/Content-Type headers.
Retry-After, WWW-Authenticate and Location are exposed. The browser sends bearer authorization without cookies.
CORS is a browser response policy, not an access grant for server clients.

| Status | Type suffix under `urn:opengeoforge:problem:` | Meaning |
| --- | --- | --- |
| 401 | `authentication-required` | Missing/invalid token; `WWW-Authenticate: Bearer` |
| 403 | `access-denied` | Valid identity lacks operation, resource or deployment tenant permission |
| 429 | `request-budget-exceeded` | Rate/concurrency admission failed; `Retry-After` seconds |
| 504 | `request-timeout` | Endpoint deadline observed; database deadlines retain `feature-query-timeout` |

Errors use `application/problem+json`, `Cache-Control: no-store`, path-only `instance` and
`traceId`; no token, SQL, tenant value, issuer URL or dependency exception is returned.

## Verification and rollback

The backend tests use real RS256 signatures and JwtBearer validation, including a controlled
OIDC discovery/JWKS HTTP transport, user/service clients, wrong audience/issuer/signature,
expired/future/missing-expiration tokens, scopes, tenants, exact routes, fallback, CORS,
startup validation, rate/concurrency and cancellation/recovery. WMS tests and disposable
stack acceptance exercise the actual GetMap route with this Render policy; WMTS/MVT remain separate work.

The disposable Development stack CI enables pinned-key access on the real non-root Gateway
and retains existing PostGIS geometry/query checks. OpenSSL creates an ephemeral RSA key;
only public JWKS is mounted, the signing key is deleted, and bearer headers enter curl by
stdin. Tokens stay in ignored private directories and are not uploaded. Sanitized
`artifacts/access-control/evidence.json` records actual user/service access, administrative
context, 401/403 and 429 checks.
The CI job and current PR checks are the evidence of execution, not this document alone.

There is no database migration. Roll back to a previously validated **secured** image and
its matching identity settings. Do not disable authentication to recover restricted service;
disable publication or stop the service if a secure configuration cannot be restored.
No production deployment, credential rotation or production-readiness approval is performed.

References: [ASP.NET JWT bearer](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0),
[rate limiting](https://learn.microsoft.com/en-us/aspnet/core/performance/rate-limit?view=aspnetcore-10.0),
[request timeouts](https://learn.microsoft.com/en-us/aspnet/core/performance/timeouts?view=aspnetcore-10.0),
[CORS](https://learn.microsoft.com/en-us/aspnet/core/security/cors?view=aspnetcore-10.0),
[pinned token-bucket refill](https://github.com/dotnet/runtime/blob/v10.0.15/src/libraries/System.Threading.RateLimiting/src/System/Threading/RateLimiting/TokenBucketRateLimiter.cs),
[partition timer ownership](https://github.com/dotnet/runtime/blob/v10.0.15/src/libraries/System.Threading.RateLimiting/src/System/Threading/RateLimiting/ChainedPartitionedRateLimiter.cs).
