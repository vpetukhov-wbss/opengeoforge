#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."

case "${COMPOSE_PROJECT_NAME:-}" in
  opengeoforge-ci-*) ;;
  *) echo 'A unique opengeoforge-ci-* project name is required.' >&2; exit 2 ;;
esac

dotnet build tests/GeoGateway.Api.Tests/GeoGateway.Api.Tests.csproj --configuration Release
read -r _ sdk_image _ < deploy/ci/Gateway.Dockerfile
test_runner="/usr/share/dotnet/sdk/$(dotnet --version)/vstest.console.dll"
test_dll_dir="$PWD/tests/GeoGateway.Api.Tests/bin/Release/net10.0"
results_dir="$PWD/artifacts/audit-tests"
mkdir -p "$results_dir"
compose=(docker compose --file compose.yaml)

run_audit_test() {
  local test_method="$1"
  local report="$2"
  docker run --rm --network "${COMPOSE_PROJECT_NAME}_private" --user "$(id -u):$(id -g)" \
    --env DOTNET_CLI_HOME=/tmp --env DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    --env OGF_AUDIT_TEST_PASSWORD_FILE=/audit-password \
    --mount "type=bind,src=$PWD/.local/development/secrets/postgres_password,dst=/audit-password,readonly" \
    --mount "type=bind,src=$test_dll_dir,dst=/audit-tests,readonly" \
    --mount "type=bind,src=$results_dir,dst=/audit-results" \
    "$sdk_image" dotnet exec "$test_runner" /audit-tests/GeoGateway.Api.Tests.dll \
    /TestCaseFilter:"FullyQualifiedName=GeoGateway.Api.Tests.Administration.Audit.AdminAuditStoreDatabaseTests.$test_method" \
    /Logger:"trx;LogFileName=$report" /ResultsDirectory:/audit-results
  python3 - "$results_dir/$report" <<'PY'
import sys
import xml.etree.ElementTree as ET

counters = ET.parse(sys.argv[1]).find(".//{*}Counters")
if counters is None or counters.get("executed") != "1" or counters.get("passed") != "1":
    raise SystemExit("Expected one executed and passing database audit test.")
PY
}

run_audit_test Writes_within_the_caller_transaction_and_enforces_audit_role_privileges write.trx
"${compose[@]}" restart --no-deps postgres
"${compose[@]}" up --detach --wait --wait-timeout 60 postgres
run_audit_test Reads_the_committed_audit_pages_after_database_restart restart.trx
