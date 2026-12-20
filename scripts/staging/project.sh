# Source from staging scripts in a dedicated checkout, never from CI/dev scripts.
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
export COMPOSE_PROJECT_NAME="${COMPOSE_PROJECT_NAME:-opengeoforge-staging}"
if [[ ! "$COMPOSE_PROJECT_NAME" =~ ^opengeoforge-staging(-[a-z0-9]+)*$ ]]; then
  echo 'A dedicated opengeoforge-staging project name is required.' >&2; exit 2
fi
export OGF_RELEASE=$(git rev-parse HEAD)
if [[ -n $(git status --porcelain --untracked-files=normal) ]]; then
  echo 'Use a clean checkout of the reviewed release.' >&2; exit 2
fi
export OGF_STAGING_PORT="${OGF_STAGING_PORT:-18095}"
[[ "$OGF_STAGING_PORT" =~ ^[0-9]{4,5}$ ]] && (( 1024 <= 10#$OGF_STAGING_PORT && 10#$OGF_STAGING_PORT <= 65535 )) || exit 2
[[ ! -L .local && ! -L .local/staging && ! -L .local/development ]] || exit 2
docker info >/dev/null
umask 077
compose=(docker compose --file compose.yaml --file compose.staging.yaml)
base=(docker compose --file compose.yaml)
state=.local/staging
marker="$state/project"
if [[ -e "$marker" ]]; then
  [[ ! -L "$marker" && $(cat "$marker") == "$COMPOSE_PROJECT_NAME" ]] || { echo 'Staging checkout belongs to a different project.' >&2; exit 2; }
else
  [[ ! -e .local/development && ! -e "$state" ]] || { echo 'Use a fresh dedicated staging checkout; do not reuse development credentials.' >&2; exit 2; }
  [[ -z $(docker ps --all --quiet --filter "label=com.docker.compose.project=$COMPOSE_PROJECT_NAME") && -z $(docker volume ls --quiet --filter "label=com.docker.compose.project=$COMPOSE_PROJECT_NAME") ]] || { echo 'Existing staging project found without its checkout marker.' >&2; exit 2; }
  mkdir -p "$state"; chmod 700 .local "$state"
  printf '%s\n' "$COMPOSE_PROJECT_NAME" > "$marker"
fi
for container in $(docker ps --all --quiet --filter "label=com.docker.compose.project=$COMPOSE_PROJECT_NAME"); do
  [[ $(docker inspect --format '{{index .Config.Labels "com.docker.compose.project.working_dir"}}' "$container") == "$PWD" ]] || { echo 'Project is owned by a different checkout.' >&2; exit 2; }
done
