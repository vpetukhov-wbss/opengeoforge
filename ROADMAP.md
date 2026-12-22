# Roadmap

OpenGeoForge is pre-1.0. The issue tracker is the source of truth for scope, dependencies and implementation status; these milestones describe the intended delivery order, not released features.

Current focus: [administration MVP (#39)](https://github.com/vpetukhov-wbss/opengeoforge/issues/39), including a private staging deployment. Workspace registration, access grants, metadata publication and the audit log are available; the operational and data-job screens need their backend contracts.

| Milestone | Scope |
| --- | --- |
| v0.1–0.3 | Foundation, PostGIS roles and migrations, GeoServer provisioning and tile cache, bounded Gateway reads and access control |
| v0.4 | [Public WMTS/MVT (#17)](https://github.com/vpetukhov-wbss/opengeoforge/issues/17), [application caching (#18)](https://github.com/vpetukhov-wbss/opengeoforge/issues/18), [durable jobs (#19)](https://github.com/vpetukhov-wbss/opengeoforge/issues/19) |
| v0.5 | Geometry validation, CRS transformation, versioned feature edits and targeted invalidation |
| v0.6 | [Staged imports (#23)](https://github.com/vpetukhov-wbss/opengeoforge/issues/23), reproducible reference data and [bounded exports (#25)](https://github.com/vpetukhov-wbss/opengeoforge/issues/25) |
| v0.7 | [Telemetry and capacity (#26)](https://github.com/vpetukhov-wbss/opengeoforge/issues/26), [backup/restore (#27)](https://github.com/vpetukhov-wbss/opengeoforge/issues/27), [production deployment (#28)](https://github.com/vpetukhov-wbss/opengeoforge/issues/28) |
| v0.8 | Reference application and native map adapters, headless integration examples, mobile/offline guidance |
| v0.9 | Upgrade and rollback, release security and load tests, compatibility matrix |
| v1.0 | Stable public contracts, documented support and extension policy, versioning and upgrade guide |

[Open issues](https://github.com/vpetukhov-wbss/opengeoforge/issues?q=is%3Aissue+is%3Aopen) · [Project board](https://github.com/users/vpetukhov-wbss/projects/18/views/1)
