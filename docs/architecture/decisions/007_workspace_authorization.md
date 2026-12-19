# ADR 007 Workspace authorization

Status accepted for the administrative membership slice in #65.

## Decision

PostgreSQL owns workspace membership, layer ownership and discretionary layer grants.
The Gateway uses verified token issuer, subject, deployment identity and operation scopes.
Access to workspace data requires a
current membership and the specific grant from storage. This lets revocation take effect
on the next authorization check without waiting for token expiry.

Membership and layer ownership reference the workspace directory. Layer IDs are globally
unique to match Gateway resource routes. Composite foreign keys bind grants to a member
and layer in the same workspace. The three curated reference IDs stay reserved.
Private delivery routes must declare `WithLayerAccess(..., workspaceOnly: true)` so
they require durable workspace authority in every deployment profile.

Membership and grant changes lock the workspace directory row before checking current
authority and writing. The row also serializes pause and resume. This bounds concurrent
changes within a workspace and preserves independence across workspaces. Any API that
adds or moves layer ownership must preserve the same ownership boundary. The audit write
uses the mutation transaction.

## Alternatives

Embedding workspace roles and layer grants solely in access tokens leaves stale authority
in circulation until tokens expire. A permission cache introduces another invalidation
boundary. Live bounded PostgreSQL decisions reuse the deployment's existing source of
truth. The curated reference profile continues to support its current token grant and
anonymous policies.

## Verification and rollback

Use signed synthetic actors and separate workspaces in PostgreSQL integration tests.
Exercise delegation, exact operation checks, cross-workspace denial, membership revocation
with the same token, pause and audit. An upgrade applies the migration before exposing
the routes. Roll back the application to a matching build with the additive schema retained
or use the documented database recovery procedure.
