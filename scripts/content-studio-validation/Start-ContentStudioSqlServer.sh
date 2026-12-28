#!/usr/bin/env bash
# Bash wrapper for disposable Content Studio validation SQL Server.
# Prefers docker; falls back to sudo docker. Password from env only.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
COMPOSE="$ROOT/docker-compose.content-studio-validation.yml"
CONTAINER="${CONTENT_STUDIO_SQL_CONTAINER:-umbfy-cs-validation-sql}"
PORT="${CONTENT_STUDIO_SQL_HOST_PORT:-14333}"
REUSE=0
CLEANUP=0

usage() {
  cat <<'EOF'
Usage: Start-ContentStudioSqlServer.sh [--reuse] [--cleanup] [--port N] [--name NAME]
  Requires MSSQL_SA_PASSWORD or CONTENT_STUDIO_SQL_SA_PASSWORD in the environment.
  On success exports CONTENT_STUDIO_SQLSERVER_CONNECTION for the current shell when sourced:
    source scripts/content-studio-validation/Start-ContentStudioSqlServer.sh --reuse
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --reuse|-ReuseEnvironment) REUSE=1; shift ;;
    --cleanup|-Cleanup) CLEANUP=1; shift ;;
    --port) PORT="$2"; shift 2 ;;
    --name) CONTAINER="$2"; shift 2 ;;
    -h|--help) usage; exit 0 ;;
    *) echo "Unknown arg: $1" >&2; usage; exit 2 ;;
  esac
done

docker_cmd() {
  if docker info >/dev/null 2>&1; then
    docker "$@"
  elif sudo docker info >/dev/null 2>&1; then
    echo "Using 'sudo docker' (user not in docker group)." >&2
    sudo docker "$@"
  else
    echo "Neither docker nor sudo docker can talk to the daemon." >&2
    exit 1
  fi
}

PASSWORD="${MSSQL_SA_PASSWORD:-${CONTENT_STUDIO_SQL_SA_PASSWORD:-}}"
if [[ -z "$PASSWORD" ]]; then
  echo "Set MSSQL_SA_PASSWORD or CONTENT_STUDIO_SQL_SA_PASSWORD (do not commit)." >&2
  exit 1
fi
export MSSQL_SA_PASSWORD="$PASSWORD"
export CONTENT_STUDIO_SQL_HOST_PORT="$PORT"

is_running() {
  local name="$1"
  docker_cmd ps --filter "name=^/${name}$" --format '{{.Names}}' | head -n1
}

if [[ "$CLEANUP" -eq 1 ]]; then
  for name in "$CONTAINER" umbfy-cs-m37b-sql; do
    if [[ -n "$(is_running "$name" || true)" ]]; then
      echo "Stopping/removing $name"
      docker_cmd rm -f "$name" || true
    fi
  done
  echo "Cleanup complete."
  exit 0
fi

EXISTING=""
if [[ "$REUSE" -eq 1 ]]; then
  for name in "$CONTAINER" umbfy-cs-m37b-sql; do
    hit="$(is_running "$name" || true)"
    if [[ -n "$hit" ]]; then
      EXISTING="$hit"
      echo "Reusing running container: $EXISTING"
      break
    fi
  done
fi

if [[ -z "$EXISTING" ]]; then
  if docker_cmd compose -f "$COMPOSE" up -d --wait; then
    :
  else
    echo "Compose --wait failed; falling back to up -d"
    docker_cmd compose -f "$COMPOSE" up -d
    sleep 25
  fi
  EXISTING="$CONTAINER"
fi

CATALOG="${CONTENT_STUDIO_SQL_CATALOG:-master}"
TEMPLATE="${CONTENT_STUDIO_SQLSERVER_CONNECTION_TEMPLATE:-Server=127.0.0.1,${PORT};User Id=sa;Password={PASSWORD};TrustServerCertificate=True;Encrypt=False;Initial Catalog=${CATALOG}}"
export CONTENT_STUDIO_SQLSERVER_CONNECTION="${TEMPLATE//\{PASSWORD\}/$PASSWORD}"
echo "CONTENT_STUDIO_SQLSERVER_CONNECTION set (password redacted in logs)."
echo "SQL Server ready on 127.0.0.1:${PORT} (container=${EXISTING})."
