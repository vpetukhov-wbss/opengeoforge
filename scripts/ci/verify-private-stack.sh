#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."

# Never run recreation/cleanup against the developer's default project.
case "${COMPOSE_PROJECT_NAME:-}" in
  opengeoforge-ci-*) ;;
  *) echo 'A unique opengeoforge-ci-* project name is required.' >&2; exit 2 ;;
esac

bash scripts/dev/verify-stack.sh
python3 scripts/ci/verify-spatial.py
python3 scripts/ci/verify-geoserver.py
python3 scripts/ci/verify-geowebcache.py
compose=(docker compose --file compose.yaml --file compose.ci.yaml)
"${compose[@]}" config --quiet
# Compose file-backed secrets preserve host permissions. Make only the ephemeral Gateway
# secrets readable by its non-root container. The host parent directory stays private.
chmod 0444 .local/development/secrets/{query_reader_password,workspace_directory_password,audit_api_password}
"${compose[@]}" build gateway
"${compose[@]}" up --detach --wait --wait-timeout 300

container=$("${compose[@]}" ps --quiet gateway)
bindings=$(docker inspect --format '{{json .HostConfig.PortBindings}}' "$container")
test "$bindings" = 'null' || test "$bindings" = '{}'
test "$(docker inspect --format '{{.Config.User}}' "$container")" = app

# Exercise PostGIS itself as well as the separately running Gateway process.
srid=$("${compose[@]}" exec -T postgres sh -ec '
  export PGPASSWORD="$(cat /run/secrets/postgres_password)"
  psql -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 -Atc \
    "SELECT ST_SRID(ST_SetSRID(ST_Point(23.3219, 42.6977), 4326))"
')
test "$srid" = 4326

# Use existing private containers as HTTP clients: no host ports or Docker socket.
python3 scripts/ci/verify-gateway.py
python3 scripts/ci/verify-feature-queries.py
python3 scripts/ci/verify-wms-gateway.py
bash scripts/ci/verify-browser-map.sh
echo 'CI private deployment: PostGIS spatial query and non-root Gateway HTTP contracts passed.'
