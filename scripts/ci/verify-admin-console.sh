#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
case "${COMPOSE_PROJECT_NAME:-}" in opengeoforge-ci-*) ;; *) exit 2 ;; esac

# These writes must run after the audit tests that require an empty journal.
OGF_CONSOLE_TEST=1 python3 scripts/ci/browser-gateway-proxy.py &
bridge=$!
trap 'kill "$bridge" 2>/dev/null || true; wait "$bridge" 2>/dev/null || true' EXIT
export OGF_TEST_TOKENS="$PWD/.local/development/auth/tokens.json"
export EXPO_NO_TELEMETRY=1
cd apps/expo
npm ci --ignore-scripts --no-audit --no-fund
npm run generate
npm run build
# The map check has installed the same pinned Playwright Chromium version.
npm test
