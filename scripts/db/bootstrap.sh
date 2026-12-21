#!/usr/bin/env bash
# Explicit local development/CI provisioning; never takes an external database URL.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
docker compose --file compose.yaml exec -T postgres sh -ec '
  export PGPASSWORD="$(cat /run/secrets/postgres_password)"
  export MIGRATION_PASSWORD="$(cat /run/secrets/migration_password)"
  export APP_WRITER_PASSWORD="$(cat /run/secrets/app_writer_password)"
  export RENDER_READER_PASSWORD="$(cat /run/secrets/render_reader_password)"
  export QUERY_READER_PASSWORD="$(cat /run/secrets/query_reader_password)"
  export AUDIT_API_PASSWORD="$(cat /run/secrets/audit_api_password)"
  test -n "$AUDIT_API_PASSWORD"
  export WORKSPACE_DIRECTORY_PASSWORD="$(cat /run/secrets/workspace_directory_password)"
  test -n "$MIGRATION_PASSWORD"
  test -n "$APP_WRITER_PASSWORD"
  test -n "$RENDER_READER_PASSWORD"
  test -n "$QUERY_READER_PASSWORD"
  test -n "$WORKSPACE_DIRECTORY_PASSWORD"
  exec psql -X -q -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1
' < database/bootstrap.sql
