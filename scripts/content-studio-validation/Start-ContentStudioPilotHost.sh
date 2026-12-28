#!/usr/bin/env bash
# Start the disposable Content Studio OpenAI pilot host (Umbraco 18 + SQLite + durable DP keys).
# Does NOT call OpenAI. Does NOT print admin passwords.
# Usage: ./scripts/content-studio-validation/Start-ContentStudioPilotHost.sh [--foreground] [--fake-ai]
# Fake AI: -FakeAi / --fake-ai / CONTENT_STUDIO_PILOT_FAKE_AI=1 registers PilotFakeAiProvider (TrustedLocalEndpoint).
set -euo pipefail
set +H 2>/dev/null || true

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$ROOT"

TMUX_CONF="/exec-daemon/tmux.portal.conf"
SESSION="${CONTENT_STUDIO_PILOT_TMUX_SESSION:-cs-pilot-host}"
CHANNEL="${CONTENT_STUDIO_PILOT_CHANNEL:-18}"
SQLITE_PATH="${CONTENT_STUDIO_PILOT_SQLITE:-/tmp/umbfy-cs-pilot-18.sqlite.db}"
KEYS_PATH="${CONTENT_STUDIO_PILOT_KEYS:-/tmp/umbfy-cs-pilot-keys}"
APP_NAME="${CONTENT_STUDIO_PILOT_APP_NAME:-umbfy-content-studio-pilot}"
HTTPS_URL="${CONTENT_STUDIO_PILOT_HTTPS:-https://127.0.0.1:44372}"
HTTP_URL="${CONTENT_STUDIO_PILOT_HTTP:-http://127.0.0.1:39829}"
LOG_PATH="${CONTENT_STUDIO_PILOT_LOG:-/tmp/umbfy-cs-pilot-host.log}"
RUNNER="${CONTENT_STUDIO_PILOT_RUNNER:-/tmp/start-cs-pilot-host.sh}"
FOREGROUND=0
FAKE_AI="${CONTENT_STUDIO_PILOT_FAKE_AI:-0}"

for arg in "$@"; do
  case "$arg" in
    --foreground|-f) FOREGROUND=1 ;;
    --fake-ai|-FakeAi|--FakeAi) FAKE_AI=1 ;;
    --help|-h)
      echo "Usage: $0 [--foreground] [--fake-ai|-FakeAi]"
      echo "  Env: CONTENT_STUDIO_PILOT_SQLITE, CONTENT_STUDIO_PILOT_KEYS,"
      echo "       CONTENT_STUDIO_PILOT_REUSE_DB=1, CONTENT_STUDIO_PILOT_FAKE_AI=1,"
      echo "       UMBFY_ENV021_ADMIN_PASSWORD (same as Run-ValidationHost -Unattended disposable default)"
      exit 0
      ;;
  esac
done

if [[ "$FAKE_AI" == "1" || "$FAKE_AI" == "true" || "$FAKE_AI" == "TRUE" || "$FAKE_AI" == "yes" ]]; then
  FAKE_AI=1
else
  FAKE_AI=0
fi

mkdir -p "$KEYS_PATH"
if [[ "${CONTENT_STUDIO_PILOT_REUSE_DB:-0}" != "1" ]]; then
  rm -f "$SQLITE_PATH" "${SQLITE_PATH}-shm" "${SQLITE_PATH}-wal"
fi

for sess in cs-validation-host "$SESSION"; do
  if command -v tmux >/dev/null 2>&1; then
    if [[ -f "$TMUX_CONF" ]]; then
      tmux -f "$TMUX_CONF" has-session -t "=$sess" 2>/dev/null && tmux -f "$TMUX_CONF" kill-session -t "$sess" || true
    else
      tmux has-session -t "=$sess" 2>/dev/null && tmux kill-session -t "$sess" || true
    fi
  fi
done

if command -v fuser >/dev/null 2>&1; then
  fuser -k 44372/tcp 2>/dev/null || true
  fuser -k 39829/tcp 2>/dev/null || true
fi

ADMIN_PASSWORD="${UMBFY_ENV021_ADMIN_PASSWORD:-${Umbraco__CMS__Unattended__UnattendedUserPassword:-Env02_Val!dation_P@ss1}}"
# The Umbraco 18 pin from build/ChannelVersions.props, not a copy that drifts from it.
HOST_VERSION="$(sed -n 's:.*<Umbraco18HostVersion>\(.*\)</Umbraco18HostVersion>.*:\1:p' "$ROOT/build/ChannelVersions.props")"
[ -n "$HOST_VERSION" ] || { echo "Umbraco18HostVersion is missing from build/ChannelVersions.props" >&2; exit 1; }
PROJECT="$ROOT/src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj"
NUGET="$ROOT/NuGet.config"

# Materialize a disposable runner (password lives only on disk under /tmp, never in git).
umask 077
cat >"$RUNNER" <<EOF
#!/usr/bin/env bash
set -euo pipefail
set +H 2>/dev/null || true
export SSL_CERT_DIR="\${HOME}/.aspnet/dev-certs/trust:/usr/lib/ssl/certs\${SSL_CERT_DIR:+:\$SSL_CERT_DIR}"
export ASPNETCORE_ENVIRONMENT=Development
export ASPNETCORE_URLS='${HTTPS_URL};${HTTP_URL}'
export ConnectionStrings__umbracoDbDSN="Data Source=${SQLITE_PATH};Cache=Shared;Foreign Keys=True;Pooling=True"
export ConnectionStrings__umbracoDbDSN_ProviderName='Microsoft.Data.Sqlite'
export Umbraco__CMS__Unattended__InstallUnattended=true
export Umbraco__CMS__Unattended__UpgradeUnattended=true
export Umbraco__CMS__Global__InstallMissingDatabase=true
export Umbraco__CMS__Unattended__UnattendedUserName=Administrator
export Umbraco__CMS__Unattended__UnattendedUserEmail=admin@local.test
export Umbraco__CMS__Unattended__UnattendedUserPassword='${ADMIN_PASSWORD//\'/\'\\\'\'}'
export Umbraco__CMS__Unattended__UnattendedTelemetryLevel=Minimal
export UMBFY_UMBRACO_CHANNEL='${CHANNEL}'
export UMBFY__DataProtection__KeysPath='${KEYS_PATH}'
export UMBFY__DataProtection__ApplicationName='${APP_NAME}'
export UMBFY__ContentStudio__Ai__DurableKeyRingAttested=true
export UMBFY__ContentStudio__Ai__ApplicationName='${APP_NAME}'
export UMBFY__ContentStudio__Ai__AllowedOutboundHosts__0=api.openai.com
export UMBFY__ContentStudio__Ai__Jobs__Enabled=true
export UMBFY__ContentStudio__Ai__Jobs__WorkerEnabled=true
export UMBFY__ContentStudio__Ai__Jobs__MaxConcurrentJobs=1
export UMBFY__ContentStudio__Ai__Jobs__MaxQueuedJobs=10
export UMBFY__ContentStudio__Ai__Jobs__MaxRunningJobs=2
# Raised for repeated unpaid BI/generation E2E re-runs on a reused pilot DB (product default is 50/200).
export UMBFY__ContentStudio__Ai__Jobs__MaxJobsPerUserPerDay=100
export UMBFY__ContentStudio__Ai__Jobs__MaxJobsPerSitePerDay=200
export UMBFY__ContentStudio__Ai__Jobs__PollIntervalSeconds=5
export UMBFY__ContentStudio__Ai__Jobs__LeaseDurationSeconds=120
export UMBFY__ContentStudio__Ai__Jobs__RequestTimeoutSeconds=60
EOF

if [[ "$FAKE_AI" == "1" ]]; then
  cat >>"$RUNNER" <<EOF
export CONTENT_STUDIO_PILOT_FAKE_AI=1
# TrustedLocalEndpoint sentinel for PilotFakeAiProvider (no outbound call; allowlist + loopback gate only).
export UMBFY__ContentStudio__Ai__AllowLocalOllamaEndpoints=true
export UMBFY__ContentStudio__Ai__AllowedOutboundHosts__1=127.0.0.1:9
EOF
fi

cat >>"$RUNNER" <<EOF
cd '${ROOT}'
exec dotnet run \\
  --project '${PROJECT}' \\
  --property:UmbracoChannel=${CHANNEL} \\
  --property:UmbracoHostVersion=${HOST_VERSION} \\
  --property:IncludeContentStudioOpenAi=true \\
  --no-launch-profile \\
  --no-restore \\
  --urls '${HTTPS_URL};${HTTP_URL}'
EOF
chmod 700 "$RUNNER"

echo "Content Studio pilot host"
echo "  Channel=$CHANNEL SQLite=$SQLITE_PATH Keys=$KEYS_PATH AppName=$APP_NAME"
echo "  URLs=${HTTPS_URL};${HTTP_URL}"
echo "  OpenAI package: IncludeContentStudioOpenAi=true (Web host only)"
echo "  Fake AI: FAKE_AI=$FAKE_AI (CONTENT_STUDIO_PILOT_FAKE_AI)"
echo "  Admin password: from UnattendedUserPassword env / Run-ValidationHost default disposable (not printed)"
echo "  Log: $LOG_PATH"

dotnet restore "$PROJECT" --configfile "$NUGET" \
  --property:"UmbracoChannel=$CHANNEL" \
  --property:"UmbracoHostVersion=$HOST_VERSION" \
  --force-evaluate

if [[ "$FOREGROUND" == "1" ]]; then
  exec "$RUNNER"
fi

if ! command -v tmux >/dev/null 2>&1; then
  echo "tmux not found; re-run with --foreground" >&2
  exit 1
fi

TMUX_ARGS=()
[[ -f "$TMUX_CONF" ]] && TMUX_ARGS+=(-f "$TMUX_CONF")

rm -f "$LOG_PATH"
tmux "${TMUX_ARGS[@]}" new-session -d -s "$SESSION" -c "$ROOT" -- \
  bash -c "'$RUNNER' 2>&1 | tee '$LOG_PATH'"

echo "Started tmux session: $SESSION"
echo "  Attach: tmux ${TMUX_CONF:+-f $TMUX_CONF }attach -t $SESSION"
echo "  Wait for HTTPS: curl -k -o /dev/null -w '%{http_code}' $HTTPS_URL/umbraco"
