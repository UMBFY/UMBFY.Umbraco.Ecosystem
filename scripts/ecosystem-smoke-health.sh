#!/usr/bin/env bash
# Smoke-check Ecosystem host liveness and readiness probes.
# Defaults match local launchSettings ports (API 5088, Portal 5175, Admin 5195).
set -euo pipefail

API_BASE_URL="${ECOSYSTEM_API_BASE_URL:-http://localhost:5088}"
PORTAL_BASE_URL="${ECOSYSTEM_PORTAL_BASE_URL:-http://localhost:5175}"
ADMIN_BASE_URL="${ECOSYSTEM_ADMIN_BASE_URL:-http://localhost:5195}"

fail=0

check() {
  local name="$1"
  local url="$2"
  local expect_code="${3:-200}"
  local code
  code="$(curl -sS -o /tmp/ecosystem-smoke-body.$$ -w "%{http_code}" "$url" || true)"
  if [[ "$code" == "$expect_code" ]]; then
    echo "OK  $name ($code) $url"
  else
    echo "FAIL $name (got $code, expected $expect_code) $url"
    if [[ -f /tmp/ecosystem-smoke-body.$$ ]]; then
      head -c 400 /tmp/ecosystem-smoke-body.$$ || true
      echo
    fi
    fail=1
  fi
  rm -f /tmp/ecosystem-smoke-body.$$
}

echo "Ecosystem health smoke"
echo "  API_BASE_URL=$API_BASE_URL"
echo "  PORTAL_BASE_URL=$PORTAL_BASE_URL"
echo "  ADMIN_BASE_URL=$ADMIN_BASE_URL"

check "API live"    "${API_BASE_URL%/}/health/live"
check "API ready"   "${API_BASE_URL%/}/health/ready"
check "Portal live" "${PORTAL_BASE_URL%/}/health/live"
check "Portal ready" "${PORTAL_BASE_URL%/}/health/ready"
check "Admin live"  "${ADMIN_BASE_URL%/}/health/live"
check "Admin ready" "${ADMIN_BASE_URL%/}/health/ready"

if [[ "$fail" -ne 0 ]]; then
  echo "Smoke health checks failed."
  exit 1
fi

echo "All smoke health checks passed."
