# Architecture

OpenGeoForge exposes an HTTP API that keeps storage and GIS rendering private. The reference clients are optional; they use the same contracts as external applications.

## Current deployment

| Component | Responsibility |
| --- | --- |
| `GeoGateway.Api` | Authentication, authorization, bounded reference queries, WMS, workspace administration and audit |
| PostgreSQL / PostGIS | Canonical geometry, workspace metadata, memberships, grants and committed audit records |
| GeoServer | Reference-layer rendering from approved read-only database views |
| GeoWebCache | Private tile storage, grid/format restrictions and disk quotas |
| Redis | Private, volatile service available for future application-level caching |
| Expo web / OpenLayers | Administration console / reference map, with generated HTTP contracts |

In private staging, Caddy serves the two browser clients and forwards application requests to the Gateway. PostgreSQL, Redis and GeoServer have no public listeners. See the [staging deployment](../deployment/homelab-staging.md) for the actual network boundary.

## Data and access

PostGIS is authoritative. The Gateway uses parameterized Npgsql queries; clients cannot send SQL or unrestricted CQL. GeoJSON is the default feature interchange. GeoServer renders the approved reference views through a separate read-only role. The Gateway enforces signed scopes and exact layer grants; workspace administration also checks current database assignments.

The workspace catalogue stores ownership, settings and publication metadata. Publishing metadata is not the same as provisioning a spatial layer or enabling feature delivery. See the [publication boundary](../api/workspace-layer-catalog.md#publication-boundary).

## Planned boundaries

Feature writes, durable import/export/cache jobs, public tile delivery and operational telemetry have separate roadmap issues. There is currently no Worker deployment or implemented gRPC service boundary. Use in-process features until a separate process is justified. GeoServer is accessed over HTTP/OGC/REST, PostGIS over Npgsql.

See [architecture principles](principles.md), [decisions](decisions/) and the [roadmap](../../ROADMAP.md).
