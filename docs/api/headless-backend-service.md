# Headless / Backend-Only Service Mode

OpenGeoForge is first a geospatial backend platform. A frontend is optional.

## Deployment modes

### Full reference product
```text
OpenGeoForge backend + Expo/web reference client
```

### Headless
```text
OpenGeoForge backend only
customer web/mobile/desktop/GIS client
```

### Internal platform
```text
product backend -> OpenGeoForge private APIs/maps
```

The backend contract remains independent of the reference React/Expo client.

## Available API families

| Contract | Routes |
| --- | --- |
| [Layer catalogue](layer-catalogue.md) | `/api/v1/layers`, `/api/v1/layers/{layerId}` |
| [Reference feature queries](feature-queries.md) | `/api/v1/features/{layerId}`, `/api/v1/features/{layerId}/{featureId}`, `/api/v1/identify/{layerId}` |
| [WMS rendering](wms.md) | `/maps/wms` |
| [Workspace directory](workspace-directory.md), [membership](workspace-membership.md), [layer metadata](workspace-layer-catalog.md), [audit](administrative-audit.md) | `/api/v1/admin/context`, `/api/v1/admin/workspaces`, related scoped operations, `/api/v1/admin/audit` |
| [Platform operations](platform-operations.md) | `/api/v1/admin/services`, `/api/v1/admin/limits` |
| Startup health | `/health/live`, `/health/ready` |
| OpenAPI | `/openapi/v1.json` in the Gateway; the private staging edge does not publish this route |

See the generated OpenAPI document for request/response definitions and the linked contracts for authorization and limits. Feature reads and WMS are currently tied to the approved reference publication; workspace catalogue metadata does not imply data delivery.

Geometry validation/transformation, feature writes, statistics, imports/exports and public MVT/WMTS are planned. The paths in future issues are proposals, not callable API endpoints today.

## Formats

GeoJSON:
```http
Content-Type: application/geo+json
```

MVT:
```http
Content-Type: application/vnd.mapbox-vector-tile
```

Esri interoperability must be explicit via documented endpoint/profile/content negotiation.

Do not return Esri JSON and GeoJSON ambiguously from the same contract.

## OpenAPI

The application API must publish/version an OpenAPI document.

Use it to generate TypeScript clients/types for the reference frontend.

GeoServer REST/admin endpoints are never included in public OpenAPI.

## Authentication

The implemented [access-control contract](access-control.md) validates OIDC/JWKS-backed
RS256 JWTs for user and client-credentials clients. Scopes, exact layer grants and an optional
signed deployment tenant are enforced by the same API/map policy. The default anonymous
profile is limited to the approved synthetic reference layers.

API keys are not implemented. Any future API-key support requires:
- scopes;
- rotation;
- hashing/storage policy;
- rate limits;
- audit.

## CORS

Headless deployment needs explicit allowed origins.

Never ship unrestricted credentialed CORS.

## Query safety

Clients never send raw SQL or unrestricted CQL/ECQL.

Bound:
- bbox;
- time range;
- row/feature count;
- geometry vertices;
- image dimensions;
- export size;
- expensive concurrent jobs.

## HTTP caching

Use ETag/Cache-Control/conditional GET where safe.

Tenant/private data must never leak through a shared cache key.

## Concurrency

Use one documented optimistic concurrency strategy consistently.

Stale edits return 409 Conflict, or use an explicit ETag/If-Match model if adopted by ADR.

## Independence

No backend slice may require the Expo frontend to be deployed.
