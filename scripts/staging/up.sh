#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/project.sh"
# Capacity guard before starting containers/builds; do not pressure existing HomeLab apps.
[[ $(uname -m) == x86_64 ]] || { echo 'Staging requires amd64.' >&2; exit 2; }
[[ $(node --version) == v24.23.0 ]] || { echo 'Install the pinned Node 24.23.0 build tool first.' >&2; exit 2; }
# Only first startup requires the full free-memory budget. Existing bounded containers
# already consume part of that budget; require additional headroom for rebuilds.
required_kib=4194304
if [[ -n $(docker ps --quiet --filter "label=com.docker.compose.project=$COMPOSE_PROJECT_NAME") ]]; then required_kib=2097152; fi
awk -v needed="$required_kib" '/^MemAvailable:/ {exit !($2 >= needed)}' /proc/meminfo || { echo 'Insufficient available RAM; choose another host or wait for the new laptop.' >&2; exit 2; }
df -Pk . | awk 'END {exit !($4 >= 10485760)}' || { echo 'Require 10 GiB free disk for staging.' >&2; exit 2; }
python3 scripts/dev/init.py
python3 scripts/staging/auth.py init
"${compose[@]}" config --quiet
# No browser traffic until migrations, provisioning and client build succeed.
"${compose[@]}" stop edge
"${base[@]}" up --detach --wait --wait-timeout 300 postgres geoserver redis
bash scripts/db/bootstrap.sh
python3 scripts/db/migrate.py
python3 scripts/geoserver/provision.py
python3 scripts/geowebcache/provision.py
# File-backed Compose secret permissions are inherited by the non-root Gateway.
# Parent directory stays mode 0700, readable only by the operator on the host.
chmod 0444 .local/development/secrets/{query_reader_password,workspace_directory_password,audit_api_password}
"${compose[@]}" build gateway
"${compose[@]}" up --detach --no-deps gateway
for attempt in $(seq 1 60); do
  if "${compose[@]}" exec -T geoserver curl -fsS --max-time 3 http://gateway:8080/health/ready >/dev/null 2>&1; then break; fi
  [[ $attempt != 60 ]] || { echo 'Gateway failed startup.' >&2; exit 1; }
  sleep 2
done
"${compose[@]}" exec -T geoserver curl -fsS --max-time 10 http://gateway:8080/openapi/v1.json > "$state/openapi.json"
export EXPO_NO_TELEMETRY=1
for client in expo browser-acceptance; do
  (
    cd "apps/$client"
    npm ci --ignore-scripts --no-audit --no-fund
    mkdir -p src/generated
    ./node_modules/.bin/openapi-typescript "$OLDPWD/$state/openapi.json" -o src/generated/schema.d.ts
    if [[ $client == expo ]]; then npm run build; else npm run build -- --base /map/; fi
  )
done
# Only built browser assets are mounted into Caddy, never the source or credentials.
rm -rf "$state/web-next"
mkdir -p "$state/web-next/map"
cp -a apps/expo/dist/. "$state/web-next/"
cp -a apps/browser-acceptance/dist/. "$state/web-next/map/"
chmod -R a+rX "$state/web-next"
# Edge is stopped. Keep last client tree until the new tree is installed.
rm -rf "$state/web-previous"
if [[ -d "$state/web" ]]; then mv "$state/web" "$state/web-previous"; fi
mv "$state/web-next" "$state/web"
"${compose[@]}" up --detach --no-deps edge
if ! python3 scripts/staging/check.py; then
  "${compose[@]}" stop edge
  exit 1
fi
printf '%s\n' "$OGF_RELEASE" > "$state/release"
echo "Private staging ready through SSH forwarding: http://127.0.0.1:$OGF_STAGING_PORT/admin"
