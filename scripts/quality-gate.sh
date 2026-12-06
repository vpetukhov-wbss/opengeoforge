#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

dotnet restore OpenGeoForge.slnx
dotnet build OpenGeoForge.slnx --no-restore --configuration Release
dotnet test OpenGeoForge.slnx --no-build --configuration Release \
  --logger trx --results-directory artifacts/test-results
dotnet format OpenGeoForge.slnx --verify-no-changes --no-restore
git diff --check
