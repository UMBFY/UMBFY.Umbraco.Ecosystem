#!/usr/bin/env bash
# Bash mirror of Run-ContentStudio-Validation.ps1 automated suites (no pwsh required).
# Full PowerShell orchestrator remains scripts/Run-ContentStudio-Validation.ps1 for Windows.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

CHANNEL="${CONTENT_STUDIO_VALIDATION_CHANNEL:-18}"
DATABASE="${CONTENT_STUDIO_VALIDATION_DATABASE:-Sqlite}"
SKIP_PACK="${CONTENT_STUDIO_VALIDATION_SKIP_PACK:-0}"
SKIP_CLIENT="${CONTENT_STUDIO_VALIDATION_SKIP_CLIENT:-0}"
SKIP_HOST="${CONTENT_STUDIO_VALIDATION_SKIP_HOST:-1}"
SKIP_BROWSER="${CONTENT_STUDIO_VALIDATION_SKIP_BROWSER:-1}"
REUSE="${CONTENT_STUDIO_VALIDATION_REUSE:-1}"
OUT="${CONTENT_STUDIO_VALIDATION_EVIDENCE:-$ROOT/artifacts/m3.7b-validation/$(date +%Y%m%d-%H%M%S)}"
mkdir -p "$OUT/logs" "$OUT/test-results"

echo "Content Studio M3.7B validation (bash)"
echo "  Channel=$CHANNEL Database=$DATABASE FakeProvider=on RealOpenAi=off (default)"
echo "  EvidenceDir=$OUT"
echo "  Default does NOT call real OpenAI."

run() {
  local name="$1"; shift
  echo "=== $name ==="
  if "$@" 2>&1 | tee "$OUT/logs/${name}.log"; then
    echo "PASS $name" | tee -a "$OUT/SUMMARY.partial.txt"
  else
    echo "FAIL $name" | tee -a "$OUT/SUMMARY.partial.txt"
    return 1
  fi
}

if [[ "$DATABASE" == "SqlServer" || -n "${CONTENT_STUDIO_SQLSERVER_CONNECTION:-}" ]]; then
  if [[ -z "${CONTENT_STUDIO_SQLSERVER_CONNECTION:-}" ]]; then
    # shellcheck disable=SC1091
    if [[ "$REUSE" == "1" ]]; then
      source "$ROOT/scripts/content-studio-validation/Start-ContentStudioSqlServer.sh" --reuse || true
    else
      source "$ROOT/scripts/content-studio-validation/Start-ContentStudioSqlServer.sh" || true
    fi
  fi
fi

if [[ "$SKIP_PACK" != "1" ]]; then
  run pack-cs dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio/UMBFY.Umbraco.ContentStudio.csproj \
    -c Release -p:SkipClientBuild=true -o artifacts/packages/ContentStudio
  run pack-abs dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio.AI.Abstractions/UMBFY.Umbraco.ContentStudio.AI.Abstractions.csproj \
    -c Release -o artifacts/packages/ContentStudio.AI.Abstractions
  run pack-openai dotnet pack src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio.AI.OpenAI/UMBFY.Umbraco.ContentStudio.AI.OpenAI.csproj \
    -c Release -o artifacts/packages/ContentStudio.AI.OpenAI
  # Keep AI.Abstractions nuspec deps on 0.3.1 (AiProviderException) for Content Studio + OpenAI.
  CS_NUPKG=$(ls -1t artifacts/packages/ContentStudio/UMBFY.Umbraco.ContentStudio.*.nupkg 2>/dev/null | grep -v symbols | grep -v snupkg | head -1 || true)
  OAI_NUPKG=$(ls -1t artifacts/packages/ContentStudio.AI.OpenAI/UMBFY.Umbraco.ContentStudio.AI.OpenAI.*.nupkg 2>/dev/null | grep -v symbols | grep -v snupkg | head -1 || true)
  for pkg in "$CS_NUPKG" "$OAI_NUPKG"; do
    [[ -n "$pkg" && -f "$pkg" ]] || continue
    run "rewrite-$(basename "$pkg")" python3 "$ROOT/scripts/rewrite-nupkg-shared-range.py" \
      --dep "UMBFY.Umbraco.ContentStudio.AI.Abstractions=0.3.1" \
      '[1.1.0,2.0.0)' \
      "$pkg"
  done
fi

run cs18 dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests \
  -c Release -p:SkipClientBuild=true \
  --logger "trx;LogFileName=cs18.trx" --results-directory "$OUT/test-results"

run cs17 dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Umbraco17.Tests \
  -c Release -p:SkipClientBuild=true -p:UmbracoChannel=17 \
  --logger "trx;LogFileName=cs17.trx" --results-directory "$OUT/test-results"

# Main suite recompiled against channel 17 when supported
run cs-main-ch17 dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests \
  -c Release -p:SkipClientBuild=true -p:UmbracoChannel=17 \
  --logger "trx;LogFileName=cs-main-ch17.trx" --results-directory "$OUT/test-results" || true

# Real Umbraco site on SQLite, without Starter Kit
for channel in 18 17; do
  run "host$channel" dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.HostTests \
    -c Release -p:SkipClientBuild=true -p:UmbracoChannel=$channel \
    --logger "trx;LogFileName=host$channel.trx" --results-directory "$OUT/test-results"
done

run openai dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.AI.OpenAI.Tests \
  -c Release -p:SkipClientBuild=true \
  --logger "trx;LogFileName=openai.trx" --results-directory "$OUT/test-results"

if [[ "$SKIP_CLIENT" != "1" ]]; then
  run client-check npm run check --workspace @umbfy/umbraco-content-studio
  run client-test npm run test --workspace @umbfy/umbraco-content-studio
  run client-build npm run build --workspace @umbfy/umbraco-content-studio
fi

run arch dotnet test tests/UMBFY.Umbraco.Architecture.Tests \
  -c Release -p:SkipClientBuild=true \
  --logger "trx;LogFileName=arch.trx" --results-directory "$OUT/test-results"

if [[ -n "${CONTENT_STUDIO_SQLSERVER_CONNECTION:-}" ]]; then
  run sqlserver dotnet test src/Extensions/ContentStudio/tests/UMBFY.Umbraco.ContentStudio.Tests \
    -c Release -p:SkipClientBuild=true --filter ContentStudioSqlServerSchemaTests \
    --logger "trx;LogFileName=sqlserver.trx" --results-directory "$OUT/test-results"
else
  echo "=== sqlserver NOT RUN (CONTENT_STUDIO_SQLSERVER_CONNECTION unset) ===" | tee "$OUT/logs/sqlserver.log"
  echo "NOT RUN sqlserver" | tee -a "$OUT/SUMMARY.partial.txt"
fi

if [[ "$SKIP_HOST" != "1" ]]; then
  echo "Host: start separately with pwsh scripts/Run-ValidationHost.ps1 -Channel $CHANNEL (or document BLOCKED)." | tee "$OUT/logs/host.log"
  echo "NOT RUN validation-host" | tee -a "$OUT/SUMMARY.partial.txt"
fi

if [[ "$SKIP_BROWSER" != "1" && -n "${UMBFY_CI_BASE_URL:-}" && -n "${UMBFY_CI_EVIDENCE:-}" ]]; then
  (
    cd tests/ci/ui
    [[ -d node_modules ]] || npm ci
    run playwright npx playwright test --project=chromium-content-studio
  )
else
  echo "=== playwright NOT RUN (set UMBFY_CI_BASE_URL + UMBFY_CI_EVIDENCE, or SkipBrowser) ===" | tee "$OUT/logs/playwright.log"
  echo "NOT RUN playwright" | tee -a "$OUT/SUMMARY.partial.txt"
fi

{
  echo "# Content Studio M3.7B validation evidence summary (bash)"
  echo
  echo "Generated: $(date -Iseconds)"
  echo "Channel=$CHANNEL Database=$DATABASE FakeProvider=on RealOpenAi=off"
  echo
  echo "| Check | Status |"
  echo "| --- | --- |"
  if [[ -f "$OUT/SUMMARY.partial.txt" ]]; then
    while read -r status name; do
      echo "| $name | **$status** |"
    done < "$OUT/SUMMARY.partial.txt"
  fi
  echo
  echo "Default mode never calls real OpenAI. See docs/packages/ContentStudio/VALIDATION-EVIDENCE-M3.7B.md"
} > "$OUT/SUMMARY.md"

echo "Evidence summary: $OUT/SUMMARY.md"
