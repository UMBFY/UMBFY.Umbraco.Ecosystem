#!/usr/bin/env bash
# Content Studio M3.7 automated validation (no Docker/SQL/host/OpenAI BYOK).
# Writes logs under artifacts/m3.7-validation/logs. Exit non-zero on first failure.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
OUT="$ROOT/artifacts/m3.7-validation"
mkdir -p "$OUT/logs" "$OUT/test-results"

run() {
  local name="$1"; shift
  echo "=== $name ==="
  "$@" 2>&1 | tee "$OUT/logs/${name}.log"
}

run cs18 dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests \
  -c Release -p:SkipClientBuild=true \
  --logger "trx;LogFileName=cs18.trx" --results-directory "$OUT/test-results"

run cs17 dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Umbraco17.Tests \
  -c Release -p:SkipClientBuild=true -p:UmbracoChannel=17 \
  --logger "trx;LogFileName=cs17.trx" --results-directory "$OUT/test-results"

run openai dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.AI.OpenAI.Tests \
  -c Release -p:SkipClientBuild=true \
  --logger "trx;LogFileName=openai.trx" --results-directory "$OUT/test-results"

run client-check npm run check --workspace @umbfy/umbraco-content-studio
run client-test npm run test --workspace @umbfy/umbraco-content-studio
run client-build npm run build --workspace @umbfy/umbraco-content-studio

run pack-cs dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio/UMBFY.Umbraco.ContentStudio.csproj \
  -c Release -p:SkipClientBuild=true -o artifacts/packages/ContentStudio
run pack-abs dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio.AI.Abstractions/UMBFY.Umbraco.ContentStudio.AI.Abstractions.csproj \
  -c Release -o artifacts/packages/ContentStudio.AI.Abstractions
run pack-openai dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio.AI.OpenAI/UMBFY.Umbraco.ContentStudio.AI.OpenAI.csproj \
  -c Release -o artifacts/packages/ContentStudio.AI.OpenAI

run arch dotnet test tests/UMBFY.Umbraco.Architecture.Tests \
  -c Release -p:SkipClientBuild=true \
  --logger "trx;LogFileName=arch.trx" --results-directory "$OUT/test-results"

if [[ -n "${CONTENT_STUDIO_SQLSERVER_CONNECTION:-}" ]]; then
  run sqlserver dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests \
    -c Release -p:SkipClientBuild=true --filter ContentStudioSqlServerSchemaTests \
    --logger "trx;LogFileName=sqlserver.trx" --results-directory "$OUT/test-results"
else
  echo "=== sqlserver SKIPPED (CONTENT_STUDIO_SQLSERVER_CONNECTION unset) ===" | tee "$OUT/logs/sqlserver.log"
fi

echo "M3.7 automated validation finished. See docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.7.md"
