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

run_database_tests() {
  local test_filter="$1"
  local report="$2"
  local expected="$3"
  # The test output contains Gateway appsettings and is the content root inside this container.
  docker run --rm --network "${COMPOSE_PROJECT_NAME}_private" --user "$(id -u):$(id -g)" \
    --env DOTNET_CLI_HOME=/tmp --env DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    --env ASPNETCORE_TEST_CONTENTROOT_GEOGATEWAY_API=/audit-tests \
    --env OGF_AUDIT_TEST_PASSWORD_FILE=/audit-password \
    --env OGF_WORKSPACE_TEST_PASSWORD_FILE=/workspace-password \
    --mount "type=bind,src=$PWD/.local/development/secrets/postgres_password,dst=/audit-password,readonly" \
    --mount "type=bind,src=$PWD/.local/development/secrets/workspace_directory_password,dst=/workspace-password,readonly" \
    --mount "type=bind,src=$test_dll_dir,dst=/audit-tests,readonly" \
    --mount "type=bind,src=$results_dir,dst=/audit-results" \
    "$sdk_image" dotnet exec "$test_runner" /audit-tests/GeoGateway.Api.Tests.dll \
    /TestCaseFilter:"$test_filter" \
    /Logger:"trx;LogFileName=$report" /ResultsDirectory:/audit-results
  python3 - "$results_dir/$report" "$expected" <<'PY'
import sys
import xml.etree.ElementTree as ET

counters = ET.parse(sys.argv[1]).find(".//{*}Counters")
expected = sys.argv[2]
if counters is None or counters.get("executed") != expected or counters.get("passed") != expected:
    raise SystemExit(f"Expected {expected} executed and passing database tests.")
PY
}

audit_tests=GeoGateway.Api.Tests.Administration.Audit.AdminAuditStoreDatabaseTests
run_database_tests "FullyQualifiedName=$audit_tests.Writes_within_the_caller_transaction_and_enforces_audit_role_privileges" write.trx 1
"${compose[@]}" restart --no-deps postgres
"${compose[@]}" up --detach --wait --wait-timeout 60 postgres
run_database_tests "FullyQualifiedName=$audit_tests.Reads_the_committed_audit_pages_after_database_restart" restart.trx 1
run_database_tests "FullyQualifiedName~GeoGateway.Api.Tests.Administration.Workspaces.WorkspaceDirectoryDatabaseTests" workspace-directory.trx 2
run_database_tests "FullyQualifiedName~GeoGateway.Api.Tests.Administration.Membership.WorkspaceMembershipDatabaseTests" workspace-membership.trx 2
run_database_tests "FullyQualifiedName~GeoGateway.Api.Tests.Administration.Layers.WorkspaceLayerDatabaseTests" workspace-layers.trx 2
