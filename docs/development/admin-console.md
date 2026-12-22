# Administration web client

The Expo web console manages workspaces, membership, delegation, layer catalogue publication and scoped audit. It uses generated Gateway API contracts. The separate OpenLayers reference map is available at its own entry point. For a retained installation, use the [private staging guide](../deployment/homelab-staging.md), not the disposable demo below.

## Start a disposable demo

Use a clean checkout, Docker Compose, Node 24, Python, OpenSSL and an isolated project name.
The commands below create synthetic credentials and a private database. Use a fresh project
for each automated run.

```bash
export COMPOSE_PROJECT_NAME=opengeoforge-ci-admin-demo
python3 scripts/dev/init.py
python3 scripts/ci/access_control/create_fixture.py
bash scripts/ci/verify-private-stack.sh
OGF_CONSOLE_TEST=1 python3 scripts/ci/browser-gateway-proxy.py
```

In a second terminal from the repository root, build and preview the client.

```bash
cd apps/expo
npm ci --ignore-scripts
npm run generate
npm run build
npm run preview
```

Open `http://127.0.0.1:5180/admin`. The bridge binds to loopback and accepts workspace
writes only when the console test flag is set. For a separate local Gateway, use port
5080 and omit the bridge. Serve the exported web app and `/api/v1/` on the same HTTPS
origin for other deployments.

## Super Admin walkthrough

1. Use the short-lived `console-platform` value from the private ignored
   `.local/development/auth/tokens.json` in the access token form. Tokens stay in memory.
   Sign out or reload to clear the session. Keep tokens out of URLs, logs and screenshots.
2. Select **Create workspace**, enter a display name and unique slug, then save. The
   directory supplies a permanent UUID. The next screen opens that exact workspace.
3. In **Platform access**, enter issuer `https://opengeoforge-ci.invalid` and subject
   `console-workspace`. Confirm **Save assignment**. Creation and delegation commit
   independently. A failed assignment can be retried from **Manage access**.
4. Open **Register layer**. Try a unique ID such as `demo-meters`, a title, Point,
   EPSG:4326, bounds 23 / 42 / 24 / 43, CC0-1.0 and `https://data.example.invalid/meters`.
   Confirm the administrator and layer before saving the desired grants, including Discover
   and Edit for catalogue management. For previously registered layers enter their exact ID.
5. The directory uses the current version for metadata, pause and resume. On a conflict,
   return to **Workspaces**, refresh and review the current row before retrying.

## Workspace Admin walkthrough

1. Sign out and enter the `console-workspace` token. With multiple assignments, select
   the intended workspace in the header. Check its name in the sidebar. The overview
   opens first and links to the catalogue, membership and audit.
2. Open **Members & access**, select **Add member** and use issuer
   `https://opengeoforge-ci.invalid` with subject `console-member`. Save, choose the
   layer and grant Discover. The available operations come from your effective access
   on that layer. **Save grants** asks for confirmation.
3. Open **Layers** and choose the draft. With Edit access you can publish and withdraw
   its catalogue metadata. Review the current version after a conflict. The Gateway
   describes the [publication boundary](../api/workspace-layer-catalog.md#publication-boundary).
4. Remove a grant, then remove the member. Use **Refresh access** after changes by
   another administrator. The `console-workspace-reader` token exercises the same
   membership with read-only workspace access. An ordinary member receives an access
   denial on the admin page.

The identity form uses the actual issuer and subject accepted by the Gateway. The scope
selector uses server-provided assignments. Filters search loaded pages only. Use **Load more**
to extend them. Each layer operation is a separate transaction. The editor reloads the
stored grants after a partial failure.

## Verification and cleanup

The development-stack workflow runs `bash scripts/ci/verify-admin-console.sh` after the
database audit checks. Stop any manual bridge and preview before using it. It requires the
disposable stack, its local token file and the Chromium installation from the map check.
Tests create new workspaces. Playwright tracing, screenshots and video are off for this flow.

Stop both terminals with Ctrl+C. Dispose of only the demo project with the same project name.

```bash
docker compose --file compose.yaml --file compose.ci.yaml down --volumes --remove-orphans
```

The Gateway remains independently deployable. For rollback, stop serving the optional
console and remove the console check. No database migration is needed for the UI.

## Audit log (platform and workspace)

Select **Audit log** in either scope after making a successful workspace/member/layer
change. The panel loads committed records from the [audit read API](../api/administrative-audit.md).
Use event details to inspect exact actor identity, resource and correlation ID, and Load more
to read older entries. Search/status filters apply only to loaded events. Workspace
readers see their selected active workspace only; refreshing after revocation hides prior
rows and shows the access denial. Configure the separate audit reader secret before use.

## Workspace overview

The workspace landing page follows Figma frame 30:3475. It reads the first 50
visible layers and first 50 assigned members, plus the latest three committed
workspace audit events, through the existing generated API. Counts describe only
the returned, authorized pages; a cursor is indicated as more available. The
catalogue and membership panels provide full paginated navigation. Feature totals,
import progress and staged review are explicitly unavailable until their underlying
scoped APIs (#19, #23, #25, #67) exist; no sample counts or inactive job controls
are displayed. The view refreshes on entry and has a manual refresh. A 401/403
removes all previous overview data, including audit entries.

The browser acceptance verifies read-only access, actual layer and member data,
navigation, scope switching, unavailable metrics and revocation without renewing
the access token.

## Platform overview

The platform landing page follows frame 30:1721. Explicit platform read access
is required. Metrics are derived from the first 50 workspaces, and the five-row
preview navigates to the selected workspace's administrator assignments or the
full directory. A cursor indicates that more workspaces are available. Slugs
replace installation-wide administrator and layer aggregates until an aggregate
endpoint exists; querying every workspace for these counts would exceed the
bounded dashboard read (and platform-read alone does not grant layer access).
Core service health, quotas and job totals are intentionally unavailable. A
successful directory request confirms only that the administrative Gateway API
responds, not that any individual dependency is healthy. Refresh and re-entry
recheck authorization and hide previous rows on error. Write-only/delegation-only
accounts continue to start at their authorized action rather than the overview.

## Layer settings

The catalogue opens the selected layer's settings view (Figma 30:4885) with a
fresh exact layer read and operation permissions. The settings editor saves only
title, description, colour and opacity with the current version. Geometry, CRS,
layer ID and visibility policy are immutable here. A version conflict blocks
resubmission until the operator explicitly reloads and reviews current values.
Read-only or revoked grants cannot submit. The preview illustrates the selected
symbol using the actual settings, not sample spatial features. Feature totals,
actual data delivery and staged review remain unavailable until the respective
scoped workflows are implemented. The Gateway audits committed settings updates.
