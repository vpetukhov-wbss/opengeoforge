#!/usr/bin/env bash
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/project.sh"
"${compose[@]}" down
# Never delete named volumes, signing material or database credentials.
