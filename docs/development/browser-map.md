# Read-only browser acceptance (#16)

`apps/browser-acceptance` is a thin React/OpenLayers acceptance client, separate from the
future complete Expo reference app. It consumes generated Gateway OpenAPI types. The
backend image and build do not depend on it. It has no mobile/native build or editing.

## Clean disposable acceptance

Requires Docker/Compose, Node 24, Python/OpenSSL and a clean checkout of this branch:

```bash
export COMPOSE_PROJECT_NAME=opengeoforge-ci-browser-demo
python3 scripts/dev/init.py
python3 scripts/ci/access_control/create_fixture.py
bash scripts/ci/verify-private-stack.sh
```

This provisions a disposable private stack, reconciles GeoServer/GWC, starts the secured
Gateway, generates TypeScript from that Gateway, builds the browser client and runs
Chromium acceptance. It uses synthetic CC0 fixtures only. Do not select an existing real
project name or database. CI retains the browser screenshot and results for seven days.

To inspect the running disposable stack interactively, run in one terminal:

```bash
python3 scripts/ci/browser-gateway-proxy.py
```

In another:

```bash
cd apps/browser-acceptance
npm ci --ignore-scripts
npm run generate
npm run dev
```

Open http://127.0.0.1:5173. For this secured fixture profile, use the `user` access token
from the private ignored `.local/development/auth/tokens.json` in the Access token panel.
Never paste it into URLs, Git, screenshots or shared logs. Token values remain in browser
memory; clearing or reloading removes them. No identity-provider login UI is implemented.
The CI token expires after one hour; rerun isolated fixture provisioning and restart the
Gateway to refresh its public key. An anonymous Gateway may be used separately for the
three reviewed reference layers only, with rendering and feature queries explicitly enabled.

The development proxy serves only the public Gateway paths on loopback; service ports stay
unpublished. The Python Docker-exec bridge is CI/demo tooling, not a production proxy.
For deployment serve the built `dist` and route `/api` and `/maps` to the public Gateway
under the same HTTPS origin. Vite development mode is not a production server.

## Demonstration

1. Apply a valid token if the Gateway requires it. Confirm the layer list loads.
2. The reference point is shown near 23.3219 E, 42.6977 N (Sofia).
3. Click the center point to identify its name. Select lines or polygons to render another layer.
4. Toggle visibility off/on, then use Reload to retry a failed request.
5. Missing identity, missing grants, rate limits, offline and backend unavailability have distinct messages.

Only one layer is visible at a time. The image is the bounded 512×512 reference extent,
not an unlimited pan/zoom WMS client. Input data/image extent is EPSG:4326; the view is
EPSG:3857 with explicit OpenLayers transformations. Identify sends longitude/latitude,
metric radius and a fixed bounded reference bbox; GeoServer GetFeatureInfo is not used.
No external basemap, geolocation, third-party imagery or private endpoint is requested.
API requests use cancellation; map resources and object URLs are disposed on changes.

Playwright tests the real signed Gateway -> GeoServer -> PostGIS critical path, visible
colored map pixels, layer selection, hide/show, identify and same-origin-only networking.
Separate intercepted 401/503 tests verify error text; these are UX tests, not backend evidence.
The screenshot is synthetic map output, with no token field populated and no browser traces.

Stop the bridge/dev server with Ctrl+C. Dispose **only this disposable project** when finished:

```bash
docker compose --file compose.yaml --file compose.ci.yaml down --volumes --remove-orphans
```

No database migration. Roll back by removing the client/CI browser step; retain the secured
Gateway settings. The implementation PR for #16 is stacked on the WMS PR #55 until its dependencies are merged.
