#!/usr/bin/env bash
# Generates deploy/docker/secrets/* once. Values are never printed. Refuses to overwrite.
set -euo pipefail

DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/secrets"
if [[ -d "$DIR" && -n "$(ls -A "$DIR" 2>/dev/null)" && "${1:-}" != "--force" ]]; then
  echo "Refusing to overwrite $DIR. Pass --force to replace every secret." >&2
  exit 1
fi

mkdir -p "$DIR"
chmod 700 "$DIR"
python3 - "$DIR" "${DB_NAME:-umbfy}" "${DB_APP_LOGIN:-umbfy_app}" <<'PY'
import base64, os, secrets, sys

directory, db_name, app_login = sys.argv[1:4]

def password():
    # SQL Server and Umbraco both require upper, lower, digit and symbol.
    return secrets.token_urlsafe(24).replace("-", "x").replace("_", "y") + "aA1-"

app_password = password()
values = {
    "sql_sa_password": password(),
    "sql_app_password": app_password,
    "web_connection_string": (
        f"Server=sql,1433;Database={db_name};User Id={app_login};Password={app_password};"
        "Encrypt=True;TrustServerCertificate=True"
    ),
    "admin_password": password(),
    "imaging_hmac_key": base64.b64encode(os.urandom(64)).decode(),
    "em_remote_api_key": secrets.token_urlsafe(32),
}
for name, value in values.items():
    path = os.path.join(directory, name)
    with open(path, "w", encoding="utf-8") as handle:
        handle.write(value)
    # Readable by the container users (web runs as uid 1654, SQL as mssql); the directory itself is 700.
    os.chmod(path, 0o644)
PY
echo "Wrote $(ls "$DIR" | wc -l) secrets to $DIR. Values were not printed."
