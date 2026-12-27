#!/usr/bin/env bash
# Disposable local Docker harness for Platform Web + Environment Manager.
# Secrets stay in tests/EnvironmentManager/Docker/.env and are never printed.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../../.." && pwd)"
DOCKER_DIR="$ROOT/tests/EnvironmentManager/Docker"
ENV_FILE="$DOCKER_DIR/.env"
EVIDENCE="$ROOT/artifacts/environment-manager/docker-e2e"
LOCAL_DATA="$ROOT/artifacts/environment-manager/local-data"
LOCAL_KEYS="$ROOT/artifacts/environment-manager/local-keys"
PUBLISHED="$EVIDENCE/published-local"
LOCAL_PID="$EVIDENCE/local-source.pid"
LOCAL_LOG="$EVIDENCE/local-source.log"
IMAGE="umbfy-platform-web:17.6.2"
NOCLEAN_IMAGE="umbfy-platform-web:17.6.2-noclean"

docker_cmd() {
  if docker info >/dev/null 2>&1; then
    docker "$@"
  else
    sudo docker "$@"
  fi
}

load_env() {
  if [[ ! -f "$ENV_FILE" ]]; then
    echo "Missing $ENV_FILE. Run: $0 new-env" >&2
    exit 1
  fi
  set -a
  # shellcheck disable=SC1090
  source "$ENV_FILE"
  set +a
}

new_env() {
  local force="${1:-}"
  if [[ -f "$ENV_FILE" && "$force" != "--force" ]]; then
    echo "Refusing to overwrite $ENV_FILE. Pass --force to replace it." >&2
    exit 1
  fi
  python3 - "$ENV_FILE" <<'PY'
import secrets, sys
path = sys.argv[1]
def token():
    return "UmbFy-" + secrets.token_urlsafe(18) + "aA1!"
def key():
    return secrets.token_urlsafe(32)
text = f"""ADMIN_EMAIL=docker-admin@local.test
ADMIN_USERNAME=Administrator
ADMIN_PASSWORD={token()}
LOCAL_IDENTITY=ENV-LOCAL
STAGING_IDENTITY=ENV-DOCKER-STAGING
BOOTSTRAP_IDENTITY=ENV-DOCKER-BOOTSTRAP
LOCAL_GLOBAL_ID=8f0b2c44-6a1e-4d7b-9c31-7e2a6b9d1002
STAGING_GLOBAL_ID=8f0b2c44-6a1e-4d7b-9c31-7e2a6b9d1001
BOOTSTRAP_GLOBAL_ID=8f0b2c44-6a1e-4d7b-9c31-7e2a6b9d1003
SOURCE_URL=http://127.0.0.1:44373
STAGING_URL=http://127.0.0.1:8085
BOOTSTRAP_URL=http://127.0.0.1:8086
STAGING_REMOTE_API_KEY={key()}
LOCAL_REMOTE_API_KEY={key()}
LOCAL_CONTROL_KEY={key()}
BOOTSTRAP_REMOTE_API_KEY={key()}
APPROVER_EMAIL=docker-approver@local.test
APPROVER_USERNAME=docker-approver@local.test
APPROVER_PASSWORD={token()}
SQL_SA_PASSWORD=
"""
with open(path, "w", encoding="utf-8") as handle:
    handle.write(text)
PY
  chmod 600 "$ENV_FILE"
  echo "Wrote $ENV_FILE (mode 600). Values were not printed."
}

build_image() {
  local variant="${1:-clean}"
  local tag="$IMAGE"
  local include_clean="true"
  if [[ "$variant" == "noclean" ]]; then
    tag="$NOCLEAN_IMAGE"
    include_clean="false"
  fi
  docker_cmd build \
    -f "$DOCKER_DIR/Dockerfile" \
    --build-arg UmbracoChannel=17 \
    --build-arg UmbracoHostVersion=17.6.2 \
    --build-arg Configuration=Release \
    --build-arg INCLUDE_CLEAN="$include_clean" \
    -t "$tag" \
    "$ROOT"
  docker_cmd image inspect "$tag" --format 'id={{.Id}} size={{.Size}}'
}

compose() {
  load_env
  docker_cmd compose --env-file "$ENV_FILE" -f "$DOCKER_DIR/compose.yaml" "$@"
}

start_staging() {
  compose up -d staging
}

stop_staging() {
  compose stop staging
}

logs_staging() {
  compose logs --tail 200 staging
}

reset_staging() {
  local confirm="${1:-}"
  local include_bootstrap="${2:-}"
  if [[ "$confirm" != "ResetDisposableDockerE2E" ]]; then
    echo "Reset refused. Re-run with confirmation token ResetDisposableDockerE2E." >&2
    exit 1
  fi
  compose rm -sf staging || true
  docker_cmd volume rm -f \
    umbfy-environment-manager_umbfy-staging-db \
    umbfy-environment-manager_umbfy-staging-media \
    umbfy-environment-manager_umbfy-staging-keys \
    umbfy-environment-manager_umbfy-staging-umbraco \
    || true
  if [[ "$include_bootstrap" == "--include-bootstrap" ]]; then
    compose --profile bootstrap rm -sf bootstrap || true
    docker_cmd volume rm -f \
      umbfy-environment-manager_umbfy-bootstrap-db \
      umbfy-environment-manager_umbfy-bootstrap-media \
      umbfy-environment-manager_umbfy-bootstrap-keys \
      umbfy-environment-manager_umbfy-bootstrap-umbraco \
      || true
  fi
  echo "Removed disposable staging containers and named volumes."
}

ensure_published_local() {
  if [[ ! -f "$PUBLISHED/UMBFY.Umbraco.Web.dll" ]]; then
    mkdir -p "$PUBLISHED"
    local cid
    cid="$(docker_cmd create "$IMAGE")"
    docker_cmd cp "$cid:/app/." "$PUBLISHED"
    docker_cmd rm "$cid" >/dev/null
  fi
  if [[ "$(id -u)" -ne 0 && ! -w "$PUBLISHED/wwwroot" ]]; then
    sudo chown -R "$(id -u):$(id -g)" "$PUBLISHED"
  fi
}

start_local() {
  load_env
  ensure_published_local
  mkdir -p "$EVIDENCE" "$LOCAL_DATA" "$LOCAL_KEYS"
  if [[ -f "$LOCAL_PID" ]] && kill -0 "$(cat "$LOCAL_PID")" 2>/dev/null; then
    echo "Local source already running (pid $(cat "$LOCAL_PID"))."
    return
  fi
  export PATH="${HOME}/.dotnet:${PATH}"
  export ASPNETCORE_ENVIRONMENT=Development
  export ASPNETCORE_URLS="http://127.0.0.1:44373"
  export Umbraco__CMS__Global__UseHttps=false
  export Umbraco__CMS__Global__Id="${LOCAL_GLOBAL_ID}"
  export Umbraco__CMS__Global__InstallMissingDatabase=true
  export Umbraco__CMS__Unattended__InstallUnattended=true
  export Umbraco__CMS__Unattended__UpgradeUnattended=true
  export Umbraco__CMS__Unattended__PackageMigrationsUnattended=true
  export Umbraco__CMS__Unattended__UnattendedUserName="${ADMIN_USERNAME}"
  export Umbraco__CMS__Unattended__UnattendedUserEmail="${ADMIN_EMAIL}"
  export Umbraco__CMS__Unattended__UnattendedUserPassword="${ADMIN_PASSWORD}"
  export Umbraco__CMS__WebRouting__UmbracoApplicationUrl="http://127.0.0.1:44373/"
  export ConnectionStrings__umbracoDbDSN="Data Source=${LOCAL_DATA}/Umbraco.sqlite.db;Cache=Shared;Foreign Keys=True;Pooling=True"
  export ConnectionStrings__umbracoDbDSN_ProviderName="Microsoft.Data.Sqlite"
  export UMBFY__EnvironmentManager__Enabled=true
  export UMBFY__EnvironmentManager__LocalIdentity="${LOCAL_IDENTITY}"
  export UMBFY__EnvironmentManager__LocalEnvironmentType=Local
  export UMBFY__EnvironmentManager__RemoteApiKey="${LOCAL_REMOTE_API_KEY}"
  export UMBFY__EnvironmentManager__AllowInboundDeployments=true
  # The proof needs a second approver, which Staging and Testing do not ask for by default.
  export UMBFY__EnvironmentManager__DeploymentRules__Staging=Approval
  export UMBFY__EnvironmentManager__DeploymentRules__Testing=Approval
  export UMBFY__EnvironmentManager__AllowHttpForLocalhost=true
  export UMBFY__EnvironmentManager__AllowUnauthenticatedRemoteReads=false
  export UMBFY__EnvironmentManager__AllowPrivateNetworkEndpoints=false
  export UMBFY__EnvironmentManager__LiveValidation__Enabled=false
  export UMBFY__DockerE2E__Enabled=true
  export UMBFY__DockerE2E__ControlKey="${LOCAL_CONTROL_KEY}"
  export UMBFY__DockerE2E__SeedOnStartup=true
  export UMBFY__DataProtection__KeysPath="${LOCAL_KEYS}"
  (
    cd "$PUBLISHED"
    nohup dotnet UMBFY.Umbraco.Web.dll >>"$LOCAL_LOG" 2>&1 &
    echo $! >"$LOCAL_PID"
  )
  echo "Started local source pid $(cat "$LOCAL_PID"). Log: $LOCAL_LOG"
}

stop_local() {
  if [[ -f "$LOCAL_PID" ]]; then
    local pid
    pid="$(cat "$LOCAL_PID")"
    if kill -0 "$pid" 2>/dev/null; then
      kill "$pid" || true
      wait "$pid" 2>/dev/null || true
    fi
    rm -f "$LOCAL_PID"
    echo "Stopped local source."
  fi
}

export_evidence() {
  mkdir -p "$EVIDENCE"
  {
    echo "exportedUtc=$(date -u +%Y-%m-%dT%H:%M:%SZ)"
    docker_cmd image inspect "$IMAGE" --format 'imageId={{.Id}} size={{.Size}}' || true
    docker_cmd ps -a --filter name=umbfy-env-staging --format 'container={{.ID}} status={{.Status}}' || true
  } >"$EVIDENCE/export.txt"
  if docker_cmd ps -a --format '{{.Names}}' | grep -qx umbfy-env-staging; then
    docker_cmd logs umbfy-env-staging >"$EVIDENCE/staging.log" 2>&1 || true
  fi
  echo "Evidence directory: $EVIDENCE"
}

cmd="${1:-}"
shift || true
case "$cmd" in
  new-env) new_env "${1:-}" ;;
  build) build_image "${1:-clean}" ;;
  start) start_staging ;;
  stop) stop_staging ;;
  logs) logs_staging ;;
  reset) reset_staging "${1:-}" "${2:-}" ;;
  export) export_evidence ;;
  start-local) start_local ;;
  stop-local) stop_local ;;
  *)
    echo "Usage: $0 {new-env|build [noclean]|start|stop|logs|reset ResetDisposableDockerE2E [--include-bootstrap]|export|start-local|stop-local}" >&2
    exit 2
    ;;
esac
