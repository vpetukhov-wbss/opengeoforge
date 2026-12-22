# Changelog

Changes below describe the pre-1.0 development line. Public contracts may change before a stable release.

## Unreleased

### API

- Reference-layer catalogue and bounded PostGIS GeoJSON queries, including identify.
- Signed JWT access control, operation scopes and layer permissions.
- Bounded WMS rendering through the Gateway.
- Workspace registry, versioned lifecycle and metadata changes, administrator delegation, membership and layer grants.
- Workspace layer registration and metadata publication; platform and workspace audit reads.

### Clients and deployment

- OpenLayers reference map and Expo web administration console.
- Private Compose stack with PostGIS migrations, repeatable GeoServer provisioning and GeoWebCache quotas.
- Persistent single-host staging profile with a loopback edge and staging-only identity issuer.

### Build

- Pinned .NET 10 SDK and servicing packages; restore, build, API contract and stack checks in CI.
