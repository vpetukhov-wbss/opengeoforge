# ADR 005: Shared layer authorization and bounded Gateway admission

Status: accepted for the #14 implementation; production rollout requires separate evidence.

## Context

The curated reference catalogue and bounded PostGIS queries have publication filtering but
need a reusable identity/resource boundary before any restricted API/map exposure. A
feature ID, map protocol or metadata flag must not provide a second authorization path.

## Decision

Use the framework JwtBearer handler for trusted HTTPS OIDC discovery/JWKS or pinned public
RSA JWKS. Require signed RS256 access tokens, expected issuer/audience/lifetime and a stable
subject. Named validation rules validate deployment settings and token context.

One authorization requirement handles Discover/Query/Render/Edit. Each mapped application
endpoint declares its operation; exact route layer grants, scopes and an optional signed
deployment tenant are checked independently. The catalogue projects the same requirement
for visibility and effective permission flags. An unannotated mapped route is denied;
health and the safe public OpenAPI document are explicit anonymous exceptions.

Keep the existing anonymous profile only for the three synthetic CC0 reference layers,
with no identity/tenant configuration and no edits. It is not a private publication mode.
No shared multi-tenant storage/RLS is introduced. Future private adapters must use the
verified tenant and preserve database isolation; source filtering remains necessary.

Native token buckets and concurrency limiters bound the process, caller and expensive
operations with zero queues. Endpoint cancellation deadlines complement the existing
PostGIS/query budgets. Explicit CORS origins permit bearer GET clients without cookies.
All responses remain no-store; safe correlated 401/403/429/504 contracts omit private detail.

## Alternatives and consequences

| Alternative | Decision |
| --- | --- |
| Inline JWT parsing or custom signature validation | Rejected; use maintained JwtBearer/IdentityModel validation |
| Per-protocol authorization or UI/catalogue-only checks | Rejected; one operation/layer policy for every route |
| Role/admin bypass or wildcard grants | Rejected; explicit scopes and exact public layer IDs |
| Client-selected tenant header | Rejected; trusted signed tenant must match configured deployment |
| Distributed quotas or dynamic policy database | Deferred; per-process bounds and deployment claims are sufficient for this slice |
| Multi-tenant storage in the reference schema | Deferred; no private rows may be inferred safe from claims alone |

Pinned key rotation needs a restart and an overlap policy; discovery mode uses framework
refresh. Per-process limits multiply across replicas and are not an edge security service.
Timeouts rely on cancellation and cannot safely replace started streaming responses. Map
handlers remain future work; test-only probes verify their required shared policy.

See [configuration, claim contracts, tests and safe rollback](../../api/access-control.md).
