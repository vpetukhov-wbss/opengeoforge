# Administrative audit storage

Migration 004 and the Gateway's internal `AdminAuditStore` provide the database and
query contract for the administration work in #63. Apply the updated
[bootstrap and migration procedure](spatial-database.md) on a fresh or retained volume.

## Event and access model

Each event carries schema version 1, an identity and UTC timestamp assigned by PostgreSQL,
the actor's verified issuer and subject, an action code, a resource ID, an optional workspace
ID, an outcome and a correlation ID. Callers supply the actor from the authenticated identity
and construct action, resource and correlation values on the server. Use the opaque token
subject and configured issuer, without display names, email addresses, bearer tokens,
request bodies, configuration values or free-form details.

| Database role | Audit permissions |
| --- | --- |
| `opengeoforge_audit_writer` | Append the allowed event columns. PostgreSQL supplies event ID, time and version. |
| `opengeoforge_audit_reader` | Read audit events. |
| `opengeoforge_migrator` | Own the audit schema and apply its numbered migrations. |

The reader and writer are `NOLOGIN` privilege groups. Provision membership separately
for the Gateway identities that need it. Keep the migration owner and bootstrap administrator
outside the application's connection configuration.

## Writing with a successful administrative change

The mutation owns the connection and transaction. Execute the mutation, call
`AdminAuditStore.AppendAsync(transaction, auditEvent, cancellationToken)` using that same
transaction, then commit both. Propagate audit failures and roll back the mutation on any
failure before commit. The store performs one parameterized insert with no independent
commit or retry. An event about a rejected or failed operation can be appended in a
separate transaction after the failed mutation transaction has been rolled back.

## Reading the journal

The store has two entry points. `ReadPlatformAsync` reads both platform and workspace
events from this deployment's database. `ReadWorkspaceAsync` requires a valid workspace
ID and filters by that exact ID in SQL. The caller must enforce current administrative
authority before invoking either entry point.

Pages contain 1–100 events, ordered by descending event ID. The next cursor is the
last returned ID when an older event exists. Pass it as the exclusive upper bound for
the next page in the same scope. The primary key supports platform paging, and a
workspace-and-ID index supports workspace paging. Event IDs give a deterministic order
for visible rows and may have gaps. Independent pages read current committed state.
Refresh from the first page to see newly committed events.

## Retention and recovery

The deployment operator owns retention, access review and recovery. The journal retains
events until that operator applies the deployment's documented retention policy. Runtime
roles have no update, deletion or truncation privileges. Treat audit actor data as
restricted operational data and keep retention and archive access under operator control.

Include `administrative_audit`, its identity sequence and role grants in database recovery
checks. Restore into a separate environment and verify platform and workspace queries before
switching. A failed migration rolls back under the existing migration runner. For an applied
migration, use a reviewed forward fix or a verified restore with matching sources.

The private Development stack runs database tests for committed and rolled-back events,
role restrictions, platform and workspace pagination, and reading the same pages after a
PostgreSQL restart. Its inputs are synthetic and the test runner uses the private Compose
network.

The [audit read API](../api/administrative-audit.md) uses migration 008 and an independent
read-only login for live workspace authorization and scoped journal pagination. See that
contract for deployment options, routes, cursor and error semantics.
