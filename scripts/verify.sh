#!/usr/bin/env bash
# Change-aware verification for UMBFY.Umbraco.Ecosystem.
#
# Works out what changed against a base branch, maps it to packages/areas (discovered from the folder layout, so new
# packages are covered automatically), and runs the matching checks:
#   hygiene (secrets, forbidden files, model ids, lock drift)  ->  clients (npm)  ->  .NET tests on Umbraco 18 and 17
#   ->  architecture tests  ->  noise left behind by the run.
# Writes a Markdown summary to artifacts/verify/summary.md (gitignored) and exits non-zero on any failure.
#
# Usage: scripts/verify.sh [--base <ref>] [--all] [--plan] [--quick] [--channels "18 17"] [--no-client]
#                          [--sdk-override]
#   --base <ref>     compare against this ref (default: the closest of origin/feature/starter-kit, origin/develop)
#   --all            check every area, not only the changed ones
#   --plan           print what would run, run nothing
#   --quick          hygiene + Umbraco 18 tests only (fast pre-commit / pre-push)
#   --channels       Umbraco channels to test (default "18 17")
#   --no-client      skip npm builds/lint/tests
#   --sdk-override   if global.json's SDK isn't installed, use the newest installed 10.0 SDK for this run
#                    (global.json is restored on exit)
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

BASE=""; ALL=0; PLAN=0; QUICK=0; CHANNELS="18 17"; CLIENT=1; SDK_OVERRIDE=0
while [[ $# -gt 0 ]]; do
  case "$1" in
    --base) BASE="$2"; shift 2 ;;
    --all) ALL=1; shift ;;
    --plan) PLAN=1; shift ;;
    --quick) QUICK=1; CHANNELS="18"; shift ;;
    --channels) CHANNELS="$2"; shift 2 ;;
    --no-client) CLIENT=0; shift ;;
    --sdk-override) SDK_OVERRIDE=1; shift ;;
    -h|--help) sed -n '2,22p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
done

OUT="$ROOT/artifacts/verify"; mkdir -p "$OUT"
SUMMARY="$OUT/summary.md"; : > "$SUMMARY"
FAILED=0; WARNED=0
note()  { echo "$*" | tee -a "$SUMMARY"; }
pass()  { note "- ✅ $*"; }
fail()  { note "- ❌ $*"; FAILED=1; }
warn()  { note "- ⚠️ $*"; WARNED=1; }

# ---------------------------------------------------------------- base and changed files
if [[ -z "$BASE" ]]; then
  best=""; bestCount=999999
  for cand in origin/feature/starter-kit origin/develop origin/main; do
    git rev-parse -q --verify "$cand" >/dev/null || continue
    n=$(git rev-list --count "$cand"..HEAD 2>/dev/null || echo 999999)
    if (( n < bestCount )); then best="$cand"; bestCount=$n; fi
  done
  BASE="${best:-HEAD}"
fi

CHANGED=$( { git diff --name-only "$BASE"...HEAD 2>/dev/null; git diff --name-only HEAD; git ls-files --others --exclude-standard; } | sort -u | sed '/^$/d')

# ---------------------------------------------------------------- map files to areas
declare -A PKG=() ; AREA_SHARED=0; AREA_ECOSYSTEM=0; AREA_PLATFORM=0; AREA_BUILD=0; AREA_CODE=0
ALL_PKGS=$(find src/Extensions -mindepth 1 -maxdepth 1 -type d -printf '%f\n' | sort)

while IFS= read -r f; do
  [[ -z "$f" ]] && continue
  case "$f" in
    *.cs|*.csproj|*.props|*.targets|*.cshtml|*.ts|*.js|*.json) AREA_CODE=1 ;;
  esac
  case "$f" in
    src/Extensions/*/*) p=${f#src/Extensions/}; p=${p%%/*}; [[ -d "src/Extensions/$p" ]] && PKG[$p]=1 ;;
    src/Shared/*) AREA_SHARED=1 ;;
    src/Ecosystem/*|tests/UMBFY.Ecosystem.*|tests/UMBFY.Umbraco.Hub.Ecosystem.Tests/*) AREA_ECOSYSTEM=1 ;;
    src/Platform/*|tests/UMBFY.Umbraco.Web.Tests/*|tests/UMBFY.Umbraco.Integration.Tests/*) AREA_PLATFORM=1 ;;
    Directory.Build.props|Directory.Build.targets|Directory.Packages.props|build/*|global.json|NuGet.config|package.json|package-lock.json) AREA_BUILD=1 ;;
  esac
done <<< "$CHANGED"

# Shared or build-level changes affect every package and the platform.
if (( ALL || AREA_SHARED || AREA_BUILD )); then
  for p in $ALL_PKGS; do PKG[$p]=1; done
  AREA_ECOSYSTEM=1; AREA_PLATFORM=1; AREA_CODE=1
fi
# The Hub is part of every package's install; a Hub change also checks the Hub ↔ platform contract.
[[ -n "${PKG[Hub]:-}" ]] && AREA_ECOSYSTEM=1

test_projects_for_pkg() { find "src/Extensions/$1/tests" -name '*.csproj' 2>/dev/null | sort; }
client_ws_for_pkg() {
  local pj; pj=$(ls src/Extensions/"$1"/UMBFY.Umbraco.*/Client/package.json 2>/dev/null | head -1)
  [[ -n "$pj" ]] && sed -n 's/.*"name": *"\([^"]*\)".*/\1/p' "$pj" | head -1
}
client_changed_for_pkg() { grep -q "^src/Extensions/$1/UMBFY.Umbraco.$1/Client/" <<< "$CHANGED"; }

PROJECTS=()
for p in "${!PKG[@]}"; do while IFS= read -r t; do [[ -n "$t" ]] && PROJECTS+=("$t"); done < <(test_projects_for_pkg "$p"); done
if (( AREA_ECOSYSTEM )); then
  while IFS= read -r t; do PROJECTS+=("$t"); done < <(find tests -maxdepth 2 \( -name 'UMBFY.Ecosystem.*.Tests.csproj' -o -name 'UMBFY.Umbraco.Hub.Ecosystem.Tests.csproj' \) | sort)
fi
if (( AREA_PLATFORM )); then
  [[ -f tests/UMBFY.Umbraco.Web.Tests/UMBFY.Umbraco.Web.Tests.csproj ]] && PROJECTS+=(tests/UMBFY.Umbraco.Web.Tests/UMBFY.Umbraco.Web.Tests.csproj)
fi
(( AREA_CODE )) && PROJECTS+=(tests/UMBFY.Umbraco.Architecture.Tests/UMBFY.Umbraco.Architecture.Tests.csproj)
mapfile -t PROJECTS < <(printf '%s\n' "${PROJECTS[@]}" | sed '/^$/d' | sort -u)

CLIENTS=()
if (( CLIENT )); then
  for p in "${!PKG[@]}"; do
    if (( ALL || AREA_SHARED || AREA_BUILD )) || client_changed_for_pkg "$p"; then
      ws=$(client_ws_for_pkg "$p"); [[ -n "$ws" ]] && CLIENTS+=("$ws")
    fi
  done
  if grep -q '^src/Shared/Backoffice/' <<< "$CHANGED" || (( ALL || AREA_BUILD )); then CLIENTS+=("@umbfy/umbraco-shared-backoffice"); fi
  mapfile -t CLIENTS < <(printf '%s\n' "${CLIENTS[@]}" | sed '/^$/d' | sort -u)
fi

note "# verify.sh"
note ""
note "- Base: \`$BASE\` · changed files: $(grep -c . <<< "$CHANGED" || true)"
PKGLIST=$(printf '%s ' "${!PKG[@]}" | xargs -n1 2>/dev/null | sort | xargs)
note "- Packages: ${PKGLIST:-none} · shared=$AREA_SHARED ecosystem=$AREA_ECOSYSTEM platform=$AREA_PLATFORM build=$AREA_BUILD"
note "- Channels: $CHANNELS · clients: ${CLIENTS[*]:-none}"
note "- Test projects:"
for t in "${PROJECTS[@]}"; do note "  - $t"; done
(( ${#PROJECTS[@]} )) || note "  - none (docs-only change)"
note ""
if (( PLAN )); then exit 0; fi

# ---------------------------------------------------------------- services the tests need
# These tests talk to a real Redis and a real SQL Server; without them they fail with connection errors that
# look like code defects. Say so up front instead. Nothing is skipped: the tests still run and still fail.
for t in "${PROJECTS[@]}"; do
  case "$t" in
    *Collaboration*)
      if ! (exec 3<>/dev/tcp/127.0.0.1/6379) 2>/dev/null; then
        warn "nothing is listening on 127.0.0.1:6379, so the Collaboration shared-store tests will fail; start one with \`redis-server --daemonize yes\`"
      fi ;;
    *Ecosystem.Infrastructure*)
      if ! (exec 3<>/dev/tcp/127.0.0.1/1433) 2>/dev/null; then
        warn "nothing is listening on 127.0.0.1:1433, so \`SqlServerPersistenceTests\` will fail; they need a SQL Server instance"
      fi ;;
  esac
done

# ---------------------------------------------------------------- hygiene (always)
note "## Hygiene"
STATUS_BEFORE=$(git status --porcelain)
bad=0
# The one private key allowed in git: the Site Transfer test licence key, never trusted in Production. Allowed at this
# path with this content only (git blob id), so another key, or another key put in its place, is still refused.
# Keep in step with scripts/guard-commit.sh.
TEST_KEY=src/Extensions/SiteTransfer/tests/UMBFY.Umbraco.SiteTransfer.Tests/Licensing/env14-test-private.pem
TEST_KEY_BLOB=aa7b43426aec115ccd7e2efcd81744f581dc41b8
TEST_KEY_SKIP=()
is_test_key() {
  local v
  [[ "$1" == "$TEST_KEY" ]] || return 1
  for v in "$(git hash-object -- "$1" 2>/dev/null)" "$(git rev-parse -q --verify ":$1")" "$(git rev-parse -q --verify "HEAD:$1")"; do
    [[ -z "$v" || "$v" == "$TEST_KEY_BLOB" ]] || return 1
  done
}
if is_test_key "$TEST_KEY"; then TEST_KEY_SKIP=(-- . ":(exclude)$TEST_KEY"); fi

while IFS= read -r f; do
  [[ -z "$f" ]] && continue
  case "$f" in
    deploy/docker/.env|deploy/docker/secrets/*) fail "forbidden file in change: \`$f\` (R-SEC-1)"; bad=1 ;;
    tests/UMBFY.Umbraco.Architecture.Tests/appsettings-schema.Umbraco.Cms.json|tests/UMBFY.Umbraco.Architecture.Tests/umbraco-package-schema.json)
      fail "regenerated schema JSON in change: \`$f\` (R-HYG-1; \`git checkout -- $f\`)"; bad=1 ;;
    src/Platform/UMBFY.Umbraco.Web/Views/Components/*|tests/*/Views/Components/*)
      fail "build-generated view in change: \`$f\` (R-HYG-1)"; bad=1 ;;
    global.json) warn "\`global.json\` changed: only commit it when the SDK pin itself is the change (R-HYG-1)" ;;
  esac
  if [[ -f "$f" && "$f" == *.pem ]] && ! is_test_key "$f" && grep -q "PRIVATE KEY" "$f"; then fail "private key in \`$f\` (R-SEC-1)"; bad=1; fi
done <<< "$CHANGED"

# Added lines only: secrets and model ids.
ADDED=$( { git diff -U0 "$BASE"...HEAD ${TEST_KEY_SKIP[@]+"${TEST_KEY_SKIP[@]}"} 2>/dev/null; git diff -U0 HEAD ${TEST_KEY_SKIP[@]+"${TEST_KEY_SKIP[@]}"}; } | grep -E '^\+[^+]' || true)
UNTRACKED=$(git ls-files --others --exclude-standard)
if [[ -n "$UNTRACKED" ]]; then ADDED+=$'\n'$(while IFS= read -r u; do [[ -f "$u" ]] && sed 's/^/+/' "$u"; done <<< "$UNTRACKED"); fi
SECRET_RE='-----BEGIN ([A-Z]+ )?PRIVATE KEY-----|AccountKey=[A-Za-z0-9+/=]{20,}|SharedAccessKey=[A-Za-z0-9+/=]{20,}|ghp_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,}|sk_live_[A-Za-z0-9]{16,}|xox[bap]-[A-Za-z0-9-]{20,}|AKIA[0-9A-Z]{16}'
if grep -Eq -- "$SECRET_RE" <<< "$ADDED"; then fail "possible secret in added lines (R-SEC-1): $(grep -Eo -- "$SECRET_RE" <<< "$ADDED" | head -1 | cut -c1-24)…"; bad=1; fi
if grep -Eiq 'claude-(opus|sonnet|haiku|fable)-[0-9]' <<< "$ADDED"; then fail "AI model id in added lines (R-HYG-2)"; bad=1; fi

# Lock-file drift: lock files changed but no project/props change.
if grep -q 'packages\.1[78]\.lock\.json$' <<< "$CHANGED" && ! grep -Eq '\.csproj$|Directory\.Packages\.props$|Directory\.Build\.props$' <<< "$CHANGED"; then
  warn "lock files changed without a dependency change; revert unless intended (R-HYG-1)"
fi
(( bad )) || pass "no secrets, forbidden files or model ids in the change"
if (( QUICK )) && (( FAILED )); then note ""; note "**Result: FAILED (hygiene)**"; exit 1; fi

# ---------------------------------------------------------------- SDK
GJ_BACKUP=""
restore_global_json() { if [[ -n "$GJ_BACKUP" ]]; then cp "$GJ_BACKUP" global.json; rm -f "$GJ_BACKUP"; fi; }
trap restore_global_json EXIT
if (( ${#PROJECTS[@]} )); then
  if ! dotnet --version >/dev/null 2>&1; then
    want=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' global.json | head -1)
    have=$(dotnet --list-sdks 2>/dev/null | awk '{print $1}' | grep '^10\.0\.' | sort -V | tail -1)
    if (( SDK_OVERRIDE )) && [[ -n "$have" ]]; then
      GJ_BACKUP=$(mktemp); cp global.json "$GJ_BACKUP"
      sed -i "s/\"version\": *\"[^\"]*\"/\"version\": \"$have\"/" global.json
      warn "global.json pins SDK $want (not installed); this run used $have. global.json is restored on exit."
    else
      fail "SDK from global.json (${want:-?}) not installed. Install it, or rerun with --sdk-override."
      note ""; note "**Result: FAILED**"; exit 1
    fi
  fi
fi

# ---------------------------------------------------------------- clients
if (( ${#CLIENTS[@]} )); then
  note ""; note "## Clients"
  if ! command -v npm >/dev/null; then warn "npm not found: client checks skipped"
  else
    [[ -d node_modules ]] || npm ci --no-audit --no-fund > "$OUT/npm-ci.log" 2>&1 || fail "npm ci (see artifacts/verify/npm-ci.log)"
    for ws in "${CLIENTS[@]}"; do
      log="$OUT/client-${ws//[@\/]/_}.log"; : > "$log"
      ok=1
      for s in build lint check test; do
        if ! npm run "$s" --workspace "$ws" --if-present >> "$log" 2>&1; then ok=0; fail "\`$ws\` npm run $s (see ${log#$ROOT/})"; break; fi
      done
      (( ok )) && pass "\`$ws\` build, lint, check, test"
    done
  fi
fi

# ---------------------------------------------------------------- .NET tests per channel
if (( ${#PROJECTS[@]} )); then
  for ch in $CHANNELS; do
    note ""; note "## .NET tests: Umbraco $ch"
    for proj in "${PROJECTS[@]}"; do
      name=$(basename "$proj" .csproj); log="$OUT/test-$ch-$name.log"
      dotnet test "$proj" -p:UmbracoChannel="$ch" --nologo -v q > "$log" 2>&1; rc=$?
      line=$(grep -E 'Passed!|Failed!' "$log" | tail -1 | sed -E 's/.*Failed: *([0-9]+), Passed: *([0-9]+), Skipped: *([0-9]+), Total: *([0-9]+).*/\2\/\4 passed, \1 failed, \3 skipped/')
      if (( rc == 0 )); then pass "$name: ${line:-ok}"
      else
        err=$(grep -E ' error |Failed ' "$log" | head -3 | sed 's/^ *//' | cut -c1-200 | tr '\n' ' ')
        fail "$name: ${line:-build failed} ${err:+— $err}(log: ${log#$ROOT/})"
      fi
    done
  done
fi

# ---------------------------------------------------------------- noise the run created
note ""; note "## Working tree after the run"
# Files the build/restore rewrites on its own. Restored when they were clean before the run; lock files only when the
# change has no dependency edits (otherwise the new lock file may be the intended result).
NOISE=(tests/UMBFY.Umbraco.Architecture.Tests/appsettings-schema.Umbraco.Cms.json tests/UMBFY.Umbraco.Architecture.Tests/umbraco-package-schema.json
       src/Platform/UMBFY.Umbraco.Web/appsettings-schema.Umbraco.Cms.json src/Platform/UMBFY.Umbraco.Web/umbraco-package-schema.json)
if ! grep -Eq '\.csproj$|Directory\.Packages\.props$|Directory\.Build\.props$|ChannelVersions\.props$' <<< "$CHANGED"; then
  while IFS= read -r l; do NOISE+=("$l"); done < <(git status --porcelain | awk '{print $2}' | grep -E 'packages\.1[78]\.lock\.json$')
fi
for n in "${NOISE[@]}"; do
  if ! grep -q " $n\$" <<< "$STATUS_BEFORE" && [[ -n "$(git status --porcelain -- "$n")" ]]; then
    git checkout -q -- "$n" 2>/dev/null && note "- restored build-regenerated \`$n\`"
  fi
done
restore_global_json; GJ_BACKUP=""
NEW=$(comm -13 <(sort <<< "$STATUS_BEFORE") <(git status --porcelain | sort))
if [[ -n "$NEW" ]]; then warn "the run left changes in the tree; review before committing:"; while IFS= read -r l; do note "  - \`$l\`"; done <<< "$NEW"
else pass "no new changes left by the run"; fi

note ""
if (( FAILED )); then note "**Result: FAILED**"; exit 1
elif (( WARNED )); then note "**Result: PASSED with warnings**"
else note "**Result: PASSED**"; fi
