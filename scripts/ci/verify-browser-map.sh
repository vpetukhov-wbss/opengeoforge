#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
case "${COMPOSE_PROJECT_NAME:-}" in opengeoforge-ci-*) ;; *) exit 2 ;; esac
python3 scripts/ci/browser-gateway-proxy.py &
bridge=$!
trap 'kill "$bridge" 2>/dev/null || true; wait "$bridge" 2>/dev/null || true' EXIT
export OGF_TEST_TOKENS="$PWD/.local/development/auth/tokens.json"
cd apps/browser-acceptance
npm ci --ignore-scripts --no-audit --no-fund
npm run generate
npm run build
npx playwright install --with-deps chromium
npm test
