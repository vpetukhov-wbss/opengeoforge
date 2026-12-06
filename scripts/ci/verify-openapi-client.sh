#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."

# This process owns its loopback listener. It never uses an external deployment.
mkdir -p artifacts/openapi
ASPNETCORE_ENVIRONMENT=Production Gateway__ServiceName=OpenGeoForge \
  dotnet src/GeoGateway.Api/bin/Release/net10.0/GeoGateway.Api.dll \
    --contentRoot "$PWD/src/GeoGateway.Api" --urls http://127.0.0.1:5089 \
    > artifacts/openapi/gateway.log 2>&1 &
gateway_pid=$!
trap 'kill "$gateway_pid" 2>/dev/null || true; wait "$gateway_pid" 2>/dev/null || true' EXIT

ready=false
deadline=$((SECONDS + 30))
while ((SECONDS < deadline)); do
  if ! kill -0 "$gateway_pid" 2>/dev/null; then
    echo 'The isolated contract-test Gateway exited; inspect artifacts/openapi/gateway.log.' >&2
    exit 1
  fi
  if curl --fail --silent --connect-timeout 1 --max-time 2 \
      http://127.0.0.1:5089/openapi/v1.json --output artifacts/openapi/v1.json; then
    ready=true
    break
  fi
  sleep 0.5
done
test "$ready" = true || { echo 'The contract-test Gateway did not start within 30 seconds.' >&2; exit 1; }
kill -0 "$gateway_pid"

cd tests/GeoGateway.Client.ContractTests
npm ci --ignore-scripts --no-audit --no-fund
npm run generate
npm run build
npm test
