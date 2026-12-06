# ADR 001: Explicit SQL migrations and separated database roles

Status: accepted for the development/CI reference stack in #9.

## Decision and reason

Use immutable numbered SQL migrations applied by `psql` as a non-superuser schema owner.
A small Python runner checks SHA-256 history under an advisory lock in one transaction.
Provision roles/extensions separately using an explicit administrator step that works on
both existing volumes and fresh databases. Typed geometry tables enforce canonical storage;
GeoServer reads only named rendering views through a separate account.

There is no application persistence layer yet. Native SQL expresses PostGIS types, GiST
indexes and privileges directly without adding a framework or coupling API startup to DDL.
Migrations require an operator/deployment step; Gateway and GeoServer cannot apply them.

## Alternatives

EF migrations would add an unused ORM boundary. A standalone migration framework would
add dependencies for two SQL files. `initdb` scripts alone do not upgrade retained volumes.
A shared administrator login would let rendering or request processing alter schema/data.
Keep the SQL files when moving to a mature migration framework if later requirements need it.

## Security and performance

Only the migrator owns feature/rendering schemas; app/render accounts cannot create or
change grants. Explicit grants prevent future tables from being published automatically.
Read views preserve native geometry expressions and index paths. Transactional DDL can
take locks; bound lock/statement time and review future large-table changes individually.
This is database/layer separation, not tenant isolation or complete edit authorization.

## Migration, rollback and acceptance

Use the [spatial database procedure](../../development/spatial-database.md) on preserved
volumes, then verify the exact migration history. No automatic destructive down migration
is provided. Failed upgrades roll back; retained data needs a reviewed forward fix or a
verified restore into a separate environment. CI must demonstrate fresh and incremental
upgrades, authenticated role restrictions, geometry failures, version changes, deterministic
fixtures and selective natural GiST plans before this implementation is accepted.
