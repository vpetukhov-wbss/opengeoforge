# OpenGeoForge

OpenGeoForge is a self-hosted geospatial API built with .NET and PostGIS. It provides bounded spatial queries and map rendering through a single Gateway, so applications do not need direct access to the underlying database or GeoServer. An optional web console manages workspaces, members, layer metadata and administrative audit records.

The project is under active development (pre-1.0). The API and database schema are not yet stable release contracts.

## What works today

- **Spatial reads:** curated reference layers, GeoJSON feature lists and details, and spatial identify queries with explicit limits.
- **Map rendering:** authenticated WMS through the Gateway; private GeoServer with persistent GeoWebCache tiles and quotas.
- **Administration:** workspace registry, pause/resume, administrator delegation, membership, operation grants, draft layer registration, metadata publication and scoped audit.
- **Web clients:** Expo administration console and a small OpenLayers reference map, both using generated API types.
- **Deployment:** isolated Docker Compose development and private single-host staging profiles.

The current feature and map delivery paths serve synthetic reference data. Registering or publishing workspace metadata does not yet provision spatial data or map services for that layer. Durable jobs, imports/exports, feature editing, public WMTS/MVT, service telemetry and native mobile clients are [planned work](ROADMAP.md).

## Architecture

```mermaid
flowchart LR
    Client[Web or API client] --> Gateway[.NET Gateway]
    Gateway --> PostGIS[(PostgreSQL / PostGIS)]
    Gateway --> GeoServer[GeoServer]
    GeoServer --> PostGIS
    GeoServer --> Tiles[(GeoWebCache)]
```

PostGIS stores authoritative spatial data. GeoServer handles rendering; GeoWebCache owns the tile cache. Redis runs privately in the deployment stack for future application caching. Clients use the Gateway rather than private service endpoints.

See the [architecture overview](docs/architecture/overview.md) and [API documentation](docs/README.md#api).

## Run locally

Install the .NET SDK pinned in [`global.json`](global.json) (currently 10.0.405).

```bash
git clone https://github.com/vpetukhov-wbss/opengeoforge.git
cd opengeoforge

dotnet run --project src/GeoGateway.Api --no-launch-profile --urls http://127.0.0.1:5080
```

In another terminal:

```bash
curl --fail http://127.0.0.1:5080/health/ready
curl --fail http://127.0.0.1:5080/api/v1/layers
curl --fail http://127.0.0.1:5080/openapi/v1.json
```

This starts the Gateway only, with its anonymous reference catalogue. Database-backed queries, WMS and administrative operations require their respective configured services. Readiness checks startup and the enabled PostgreSQL roles. CI and HomeLab staging also probe the configured GeoServer WMS renderer; liveness remains process-only. Redis and GeoWebCache are observed separately with the [private cache status command](docs/operations/production-readiness.md#private-cache-status), not Gateway readiness dependencies. See [Gateway health](docs/operations/production-readiness.md#gateway-health).

For the complete stack, use one of the following guides:

| Environment | Guide |
| --- | --- |
| Local development | [PostGIS, GeoServer and Redis](docs/development/local-stack.md) |
| Disposable admin and map demo | [Administration console](docs/development/admin-console.md) · [Reference map](docs/development/browser-map.md) |
| Private HomeLab staging | [Deployment and SSH access](docs/deployment/homelab-staging.md) |

Use the staging instructions for a retained installation. The disposable acceptance scripts create test data and must not run against a retained deployment.

## Repository layout

| Path | Purpose |
| --- | --- |
| `src/GeoGateway.Api` | Gateway endpoints, authorization and feature-specific implementation |
| `src/OpenGeoForge.Contracts` | Public HTTP contracts |
| `database` | PostGIS bootstrap, migrations and fixtures |
| `apps/expo` | Administration web client |
| `apps/browser-acceptance` | OpenLayers reference map and browser tests |
| `deploy`, `scripts` | Container configuration, provisioning and verification |
| `tests` | Gateway tests and generated-client contract checks |
| `docs` | API contracts, architecture decisions and operator guides |

## Tests and contributions

```bash
bash scripts/quality-gate.sh
```

This runs restore, build, .NET tests and formatting. See the [CI gates](docs/engineering/ci-gates.md) for private-stack, generated-client and browser acceptance checks.

[Documentation](docs/README.md) · [Roadmap](ROADMAP.md) · [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [Issues](https://github.com/vpetukhov-wbss/opengeoforge/issues)

Licensed under [Apache-2.0](LICENSE).
