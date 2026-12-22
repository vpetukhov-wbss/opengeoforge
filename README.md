# OpenGeoForge

**Open geospatial infrastructure for modern applications.**

[![License](https://img.shields.io/github/license/vpetukhov-wbss/opengeoforge)](LICENSE)
![Status](https://img.shields.io/badge/status-pre--1.0-orange)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![PostGIS](https://img.shields.io/badge/PostGIS-spatial-336791)
![GeoServer](https://img.shields.io/badge/GeoServer-compatible-4BA74B)

OpenGeoForge is an open-source, production-oriented geospatial platform for storing, serving, rendering, querying and editing spatial data.

It is designed to give ordinary application teams a strong GIS backend without forcing every product team to build and operate its own mapping infrastructure.

## What OpenGeoForge is for

OpenGeoForge can support:

- utility networks, pipes, manholes, valves and cables;
- properties, parcels and administrative boundaries;
- roads, traffic, accidents and incidents;
- statistics, choropleths, heatmaps and dashboards;
- environmental and reference datasets;
- asset tracking and sensor data;
- personal and commercial mapping applications;
- Angular, Ionic, Blazor Hybrid and other web/mobile clients.

## Core stack

- .NET 10 Minimal APIs
- PostgreSQL + PostGIS
- GeoServer
- GeoWebCache
- Redis
- NetTopologySuite
- GeoJSON / RFC 7946
- Esri JSON / ArcGIS REST interoperability
- MVT
- WMS / WFS / WMTS
- OpenLayers / MapLibre
- React + Expo / iOS / Android
- Docker
- OpenTelemetry

## Architecture

```text
                         Internet
                            |
                           HTTPS
                            |
                    +-------v--------+
                    | GeoGateway.Api |
                    | .NET 10        |
                    +---+-----+------+
                        |     |
              HTTP/OGC  |     | Npgsql/NTS
                        |     |
                +-------v-+ +-v----------------+
                |GeoServer| | PostgreSQL/PostGIS|
                |   + GWC | +-------------------+
                +----+----+
                     |
                 tile cache

           Redis = application cache/coordination
           gRPC  = optional internal .NET boundaries
```

**GeoServer, PostgreSQL and Redis are private infrastructure.** Public applications communicate through the OpenGeoForge Gateway.

See [Architecture Overview](docs/architecture/overview.md).

## Design principles

1. **Open standards first**
2. **Production by default**
3. **PostGIS is the spatial source of truth**
4. **GeoJSON is the default application interchange**
5. **MVT/WMTS for scalable rendering**
6. **GeoServer stays private**
7. **Application edits go through validated APIs**
8. **Secure by default**
9. **Self-hostable and cloud portable**
10. **KISS, DRY and YAGNI**

See [Architecture Principles](docs/architecture/principles.md).

## Project status

OpenGeoForge is currently **pre-1.0 / early development**.

Public contracts may change until v1.0. The roadmap is intentionally incremental so the platform can be validated against real applications before stabilizing APIs.

See [ROADMAP.md](ROADMAP.md).

## Implemented foundation

The repository currently provides a buildable .NET Gateway, shared health response contract,
and in-process HTTP integration tests. The private development stack also provides versioned
PostGIS reference tables, separated database roles and synthetic point/line/polygon fixtures;
see the [spatial database setup](docs/development/spatial-database.md). The [GeoServer reference setup](docs/development/geoserver-reference.md)
publishes those views privately with repeatable SLD styles and bounded WMS checks. The
[reference tile cache](docs/development/tile-cache.md) adds an explicit grid/format/zoom
allowlist, persistent LRU quotas and bounded cache maintenance/recovery checks. Public
authentication, feature queries, Gateway map routes, editing, background workers and reference applications remain planned.

The [public v1 layer catalogue](docs/api/layer-catalogue.md) now describes the three approved
synthetic layers with stable IDs, safe CRS/bounds, attribution and effective capabilities.
`/openapi/v1.json` publishes the typed application contract; generated TypeScript consumer
checks run independently of any frontend. Catalogue validation uses composable named rules.

### Prerequisites and quickstart

Install **.NET SDK 10.0.405**, pinned exactly in `global.json`. The SDK was verified against
[Microsoft's .NET 10 release metadata](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json)
on 2026-12-11. Runtime and test-package versions are maintained centrally.

From the repository root:

```bash
dotnet restore OpenGeoForge.slnx
dotnet build OpenGeoForge.slnx --no-restore --configuration Release
dotnet test OpenGeoForge.slnx --no-build --configuration Release
dotnet format OpenGeoForge.slnx --verify-no-changes --no-restore
dotnet run --project src/GeoGateway.Api --no-launch-profile --urls http://127.0.0.1:5080
```

In another terminal:

```bash
curl --fail http://127.0.0.1:5080/health/live
curl --fail http://127.0.0.1:5080/health/ready
curl --fail http://127.0.0.1:5080/api/v1/layers
curl --fail http://127.0.0.1:5080/api/v1/layers/reference-points
curl --fail http://127.0.0.1:5080/openapi/v1.json
```

Both health routes return `{"service":"OpenGeoForge","status":"Healthy"}` when ready.
Liveness tests the HTTP process only. Readiness checks startup and the last successful
probe of each enabled PostgreSQL role (feature queries, workspace directory and audit
reader). It reports HTTP 503 before the first successful probe, during failure or when
the sample expires. GeoServer and Redis are not checked yet. Public responses omit
dependency diagnostics and are not cacheable. See [production readiness](docs/operations/production-readiness.md#gateway-health).

`Gateway:ServiceName` is validated at startup (1–64 characters, not whitespace). Override
it with `Gateway__ServiceName` or the normal .NET configuration providers. No credentials
are needed for this foundation. Default allowed hosts are loopback only; configure
`AllowedHosts` explicitly when introducing an edge/proxy. This HTTP quickstart is local
only; production TLS and private infrastructure are separate delivery tasks.

### Source layout

- `src/GeoGateway.Api/Features/<Feature>/`: feature-specific endpoints and behavior.
- `src/GeoGateway.Api/Features/FeatureQueries/`: bounded PostGIS GeoJSON list/detail and identify, named rules, configuration and query execution.
- `src/GeoGateway.Api/Features/Catalog/`: Catalog endpoints, filters, errors, rules and publication registry.
- `src/GeoGateway.Api/Configuration/`: validated runtime configuration.
- `src/OpenGeoForge.Contracts/`: deliberately small public transport contracts.
- `src/OpenGeoForge.Contracts/Catalog/`: Catalog models and responses, built with named immutable initialization.
- `tests/GeoGateway.Api.Tests/`: HTTP startup/readiness and diagnostic-redaction tests.
- `tests/GeoGateway.Client.ContractTests/`: generated TypeScript consumer acceptance; dev-only Node/npm tools.

The tests run a real ASP.NET Core test host without external services or production data.
A Worker project and additional layers will be introduced only when implemented use cases
require them. Catalogue rollback is a code revert; the existing database has its own
documented migration/recovery procedure. See the [catalogue contract](docs/api/layer-catalogue.md)
for the separate generated-client command and its Node 24 prerequisite.
The [feature-query contract](docs/api/feature-queries.md) describes opt-in PostGIS reads,
source publication, limits and real private-stack acceptance.

## Documentation

- [Architecture overview](docs/architecture/overview.md)
- [Architecture principles](docs/architecture/principles.md)
- [Geometry standards](docs/standards/geometry.md)
- [GeoJSON profile](docs/standards/geojson.md)
- [Esri JSON / ArcGIS geometry rules](docs/standards/esri-json.md)
- [Geometry interoperability model](docs/standards/interoperability.md)
- [CRS and axis-order rules](docs/standards/crs-axis-order.md)
- [OpenLayers integration rules](docs/frontend/openlayers.md)
- [React + Expo + TypeScript rules](docs/frontend/react-expo-typescript.md)
- [Expo architecture](docs/frontend/expo-architecture.md)
- [Map engine strategy](docs/frontend/map-engine-strategy.md)
- [iOS GIS rules](docs/frontend/ios.md)
- [Android GIS rules](docs/frontend/android.md)
- [Mobile storage & security](docs/frontend/mobile-storage-security.md)
- [Reference client architecture](docs/frontend/reference-client-architecture.md)
- [Headless/backend-only service mode](docs/api/headless-backend-service.md)
- [API standards](docs/standards/api.md)
- [Local private development stack](docs/development/local-stack.md)
- [Production deployment](docs/deployment/production.md)
- [Production readiness](docs/operations/production-readiness.md)
- [Shared engineering and assistant guide](docs/engineering/assistant-guide.md)
- [Pull request CI gates and diagnostics](docs/engineering/ci-gates.md)
- [Contributing](CONTRIBUTING.md)
- [Security policy](SECURITY.md)
- [Governance](GOVERNANCE.md)

## Open-source mission

> Make production-grade geospatial infrastructure accessible to application developers without requiring every team to become GIS infrastructure specialists.

## Contributing

Contributions, bug reports, design discussions and documentation improvements are welcome.

Please read [CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request.

## Security

Do not report vulnerabilities in public issues. Follow [SECURITY.md](SECURITY.md).

## License

Licensed under the [Apache License 2.0](LICENSE).
