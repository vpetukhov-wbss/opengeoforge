# Documentation

## Getting started

- [Local development stack](development/local-stack.md)
- [Administration web client](development/admin-console.md)
- [Reference map](development/browser-map.md)
- [Private staging deployment](deployment/homelab-staging.md)

## API

- [Layer catalogue](api/layer-catalogue.md)
- [GeoJSON queries and identify](api/feature-queries.md)
- [WMS rendering](api/wms.md)
- [Authentication and layer authorization](api/access-control.md)
- [Workspace registry](api/workspace-directory.md)
- [Membership and grants](api/workspace-membership.md)
- [Workspace layer metadata](api/workspace-layer-catalog.md)
- [Administrative audit](api/administrative-audit.md)
- [Platform operations](api/platform-operations.md)
- [Backend-only integration](api/headless-backend-service.md)

## Architecture and spatial contracts

- [Architecture overview](architecture/overview.md) and [principles](architecture/principles.md)
- [Architecture decisions](architecture/decisions/)
- [Geometry](standards/geometry.md), [CRS/axis order](standards/crs-axis-order.md), [GeoJSON](standards/geojson.md), [Esri JSON](standards/esri-json.md), [interoperability](standards/interoperability.md)
- [HTTP API conventions](standards/api.md)
- [Spatial database](development/spatial-database.md), [GeoServer](development/geoserver-reference.md), [tile cache](development/tile-cache.md), [audit storage](development/administrative-audit.md)

## Client design

The administration and reference map web clients exist today; native and editing guidance describes the target architecture, not shipped clients.

- [Reference client architecture](frontend/reference-client-architecture.md), [Expo](frontend/expo-architecture.md), [React/TypeScript](frontend/react-expo-typescript.md)
- [Map engines](frontend/map-engine-strategy.md), [OpenLayers projections](frontend/openlayers.md)
- [iOS](frontend/ios.md), [Android](frontend/android.md), [mobile storage/security](frontend/mobile-storage-security.md)

## Engineering and operations

- [Contributing](../CONTRIBUTING.md), [engineering conventions](engineering/assistant-guide.md) and [.NET conventions](engineering/dotnet/README.md)
- [CI gates](engineering/ci-gates.md)
- [Production deployment requirements](deployment/production.md), [readiness checklist](operations/production-readiness.md)
- [Security policy](../SECURITY.md)
