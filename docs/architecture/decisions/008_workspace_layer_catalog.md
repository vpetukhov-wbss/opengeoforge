# ADR 008 Workspace catalogue publication

Status accepted for the workspace layer catalogue in #66.

## Decision

Keep the layer identity and workspace ownership in the registry introduced by #65.
A separate catalogue row carries the declared geometry/CRS profile, bounded display
settings, publication state and version. Registration writes the ownership and draft
entry in one transaction. This preserves existing layer IDs and their grants during
the upgrade to migration 007.

The catalogue identifies the owner and checks current membership and grants in storage.
Private discovery uses the same typed metadata contract as the existing Gateway, with a
bounded by-workspace collection and detail by globally unique layer ID. The reference
collection remains stable. Public metadata conveys the configured source coverage and
reference attribution and exposes only the currently implemented capability.

## Alternatives

Using GeoServer names as ownership would make authorization depend on infrastructure
naming and bypass the workspace registry. Activating feature and map delivery from an
administrative toggle would couple catalogue state to a source adapter that must still
prove workspace scope, data readiness and supported geometry. Those integrations belong
with their data publication and delivery workflows.

## Verification and rollback

The application rechecks access under the workspace lock before mutating a catalogue
row. The version and audit append share the database transaction. A retained 006 volume
can apply the additive migration before deploying the Gateway. Roll back the application
to the earlier compatible build, or follow the documented recovery procedure for a
database restore.
