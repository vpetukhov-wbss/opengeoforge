#!/usr/bin/env bash
# Read-only report for the reviewed, dedicated staging checkout.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."
[[ -f .local/staging/project && ! -L .local/staging/project ]] || { echo 'An existing staging checkout is required.' >&2; exit 2; }
source scripts/staging/project.sh
exec python3 scripts/operations/cache_status.py "$@"
