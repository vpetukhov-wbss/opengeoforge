#!/usr/bin/env bash
# Non-destructive verification of this repository's isolated development stack.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
compose=(docker compose --file compose.yaml)

"${compose[@]}" config --quiet
"${compose[@]}" up --detach --wait --wait-timeout 300

for service in postgres geoserver redis; do
  container=$("${compose[@]}" ps --quiet "$service")
  bindings=$(docker inspect --format '{{json .HostConfig.PortBindings}}' "$container")
  if [[ "$bindings" != 'null' && "$bindings" != '{}' ]]; then
    echo "Unexpected published ports on $service" >&2
    exit 1
  fi
done

"${compose[@]}" exec -T postgres sh -ec '
  export PGPASSWORD="$(cat /run/secrets/postgres_password)"
  psql -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 <<SQL
SELECT postgis_full_version();
CREATE TABLE IF NOT EXISTS public.opengeoforge_dev_smoke (id integer PRIMARY KEY);
INSERT INTO public.opengeoforge_dev_smoke VALUES (1) ON CONFLICT DO NOTHING;
SQL
'
"${compose[@]}" exec -T geoserver sh -ec '
  printf retained > /opt/geoserver_data/.opengeoforge-dev-smoke
  curl --fail --silent --show-error --max-time 15 --output /dev/null \
    "http://localhost:8080/geoserver/gwc/service/wmts?REQUEST=GetCapabilities"
  printf "user = \"%s:%s\"\nurl = \"http://localhost:8080/geoserver/rest/about/version.json\"\n" \
    "$GEOSERVER_ADMIN_USER" "$(cat /run/secrets/geoserver_password)" \
    | curl --config - --fail --silent --show-error --max-time 15 --output /dev/null
'
"${compose[@]}" exec -T redis sh -ec '
  export REDISCLI_AUTH="$(cat /run/secrets/redis_password)"
  redis-cli --no-auth-warning SET opengeoforge:development-smoke volatile
'

# Recreate containers, retaining named volumes; never pass --volumes here.
"${compose[@]}" down
"${compose[@]}" up --detach --wait --wait-timeout 300

retained=$("${compose[@]}" exec -T postgres sh -ec '
  export PGPASSWORD="$(cat /run/secrets/postgres_password)"
  psql -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" -Atc \
    "SELECT count(*) FROM public.opengeoforge_dev_smoke WHERE id = 1"
')
test "$retained" = 1
"${compose[@]}" exec -T geoserver sh -ec '
  test "$(cat /opt/geoserver_data/.opengeoforge-dev-smoke)" = retained
  printf "user = \"%s:%s\"\nurl = \"http://localhost:8080/geoserver/rest/about/version.json\"\n" \
    "$GEOSERVER_ADMIN_USER" "$(cat /run/secrets/geoserver_password)" \
    | curl --config - --fail --silent --show-error --max-time 15 --output /dev/null
'
volatile=$("${compose[@]}" exec -T redis sh -ec '
  export REDISCLI_AUTH="$(cat /run/secrets/redis_password)"
  redis-cli --no-auth-warning EXISTS opengeoforge:development-smoke
')
test "$volatile" = 0

echo 'Private networking, PostGIS, GeoServer/GWC, durable volumes and volatile Redis verified.'
