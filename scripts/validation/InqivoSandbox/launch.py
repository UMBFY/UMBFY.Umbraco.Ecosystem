"""Local, operator-run Stripe Sandbox platform for Inqivo acceptance (no external actions)."""
from __future__ import annotations

import argparse
import getpass
import os
from pathlib import Path
import re
import secrets
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request
import warnings

API_HTTP = "http://127.0.0.1:15088"
API_HTTPS = "https://localhost:15089"
PORTAL = "https://localhost:15175"
ADMIN = "https://localhost:15195"
PORTS = (15088, 15089, 15175, 15195)
ROLES = ("Api", "Portal", "Admin")
REPO = Path(__file__).resolve().parents[3]

# Preserve the OS, SDK lookup and the operator's development certificate store.
# Do not inherit application configuration, credentials, proxies, or MSBuild overrides.
OS_VARIABLES = {
    "PATH", "PATHEXT", "SYSTEMROOT", "SYSTEMDRIVE", "WINDIR", "COMSPEC",
    "HOME", "USERPROFILE", "LOCALAPPDATA", "APPDATA", "PROGRAMFILES",
    "PROGRAMFILES(X86)", "PROGRAMW6432", "PROGRAMDATA", "COMMONPROGRAMFILES",
    "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT_X86", "DOTNET_ROOT(X86)",
    "DOTNET_CLI_HOME", "LANG", "LC_ALL", "TMP", "TEMP", "TMPDIR",
}


class SetupError(Exception):
    """Safe, constant operator diagnostic."""


def base_environment(source: dict[str, str]) -> dict[str, str]:
    return {key: value for key, value in source.items() if key.upper() in OS_VARIABLES}


def test_credentials(secret_key: str, webhook_secret: str, publishable_key: str) -> None:
    # The application requires a full test secret key for Sandbox purchases.
    # Reject whitespace, control characters, redacted values and definitely not live keys.
    for value, pattern in (
        (secret_key, r"sk_test_[A-Za-z0-9]{12,}"),
        (webhook_secret, r"whsec_[A-Za-z0-9]{12,}"),
        (publishable_key, r"pk_test_[A-Za-z0-9]{12,}"),
    ):
        if re.fullmatch(pattern, value) is None:
            raise SetupError("Only actual-format Stripe test credentials are accepted.")


def child_environment(
    role: str, source: dict[str, str], run_root: Path,
    *, stripe: tuple[str, str, str] | None = None, admin_password: str | None = None,
) -> dict[str, str]:
    if role not in ROLES:
        raise SetupError("Unknown local service.")
    env = base_environment(source)
    temp = str(run_root / "temp")
    env.update({
        "TMP": temp, "TEMP": temp, "TMPDIR": temp,
        "DOTNET_ENVIRONMENT": "Staging", "ASPNETCORE_ENVIRONMENT": "Staging",
        "Logging__LogLevel__Default": "Warning",
        "Logging__LogLevel__Microsoft.AspNetCore": "Warning",
    })
    if role == "Api":
        if stripe is None or admin_password is None or len(admin_password) < 16:
            raise SetupError("Provide test credentials and a new 16-character-minimum admin password.")
        test_credentials(*stripe)
        secret_key, webhook_secret, publishable_key = stripe
        env.update({
            "ASPNETCORE_URLS": f"{API_HTTP};{API_HTTPS}",
            "AllowedHosts": "localhost;127.0.0.1",
            "ConnectionStrings__Default": "Data Source=Data/inqivo-sandbox.db",
            "Ecosystem__Database__Provider": "Sqlite",
            "Ecosystem__Database__ApplyMigrationsOnStartup": "true",
            "Ecosystem__Database__SqliteBackupDirectory": "Data/backups",
            "Ecosystem__AttachmentsPath": "Data/attachments",
            "Ecosystem__Hosting__ApplyMigrationsOnStartup": "true",
            "Ecosystem__Hosting__BackupDirectory": "Data/backups",
            "Ecosystem__Hosting__PublicApiOrigin": API_HTTPS,
            "Ecosystem__Hosting__PublicPortalOrigin": PORTAL,
            "Ecosystem__Hosting__PublicAdminOrigin": ADMIN,
            "Ecosystem__Hosting__CommerceEnabled": "true",
            "Ecosystem__Email__Provider": "Development",
            "Ecosystem__Email__FromAddress": "sandbox@example.invalid",
            "Ecosystem__Portal__JwtSigningKey": secrets.token_urlsafe(48),
            "Ecosystem__Portal__PublicPortalBaseUrl": PORTAL,
            "Ecosystem__Portal__EnableDemoSeed": "false",
            "Ecosystem__Admin__JwtSigningKey": secrets.token_urlsafe(48),
            "Ecosystem__Admin__EnableDemoOperatorSeed": "false",
            "Ecosystem__Admin__BootstrapOperatorEmail": "sandbox-admin@example.invalid",
            "Ecosystem__Admin__BootstrapOperatorDisplayName": "Inqivo Sandbox Admin",
            "Ecosystem__Admin__BootstrapOperatorPassword": admin_password,
            "Ecosystem__Commerce__Provider": "Stripe",
            "Ecosystem__Commerce__StripeSecretKey": secret_key,
            "Ecosystem__Commerce__StripeWebhookSecret": webhook_secret,
            "Ecosystem__Commerce__StripePublishableKey": publishable_key,
            "Ecosystem__Commerce__PublicApiBaseUrl": API_HTTPS,
            "Ecosystem__Commerce__PublicPortalBaseUrl": PORTAL,
            "Ecosystem__Commerce__EnableDemoCatalogSeed": "false",
            "Ecosystem__Releases__EnableDemoReleaseSeed": "false",
        })
    else:
        env.update({
            "ASPNETCORE_URLS": PORTAL if role == "Portal" else ADMIN,
            "AllowedHosts": "localhost",
            f"UMBFY__{role}__ApiBaseUrl": API_HTTPS + "/",
        })
    return env


def project_path(repo: Path, role: str) -> Path:
    name = f"UMBFY.Ecosystem.{role}"
    return repo / "src" / "Ecosystem" / name / f"{name}.csproj"


def check_ports() -> None:
    for port in PORTS:
        # localhost endpoints also bind IPv6 where available.
        addresses = [(socket.AF_INET, "127.0.0.1")]
        if socket.has_ipv6 and port != PORTS[0]:
            addresses.append((socket.AF_INET6, "::1"))
        for family, address in addresses:
            try:
                with socket.socket(family, socket.SOCK_STREAM) as sock:
                    if family == socket.AF_INET6:
                        sock.setsockopt(socket.IPPROTO_IPV6, socket.IPV6_V6ONLY, 1)
                    sock.bind((address, port))
            except OSError as exc:
                if family == socket.AF_INET6 and exc.errno in (97, 99, 10047, 10049):
                    continue  # no local IPv6 interface
                raise SetupError(f"Sandbox loopback port {port} is unavailable; stop the conflicting test service.") from None


def preflight(repo: Path) -> str:
    if not (repo / "global.json").is_file() or not all(project_path(repo, r).is_file() for r in ROLES):
        raise SetupError("Use a full checkout of the Inqivo integration branch.")
    dotnet = shutil.which("dotnet")
    if dotnet is None:
        raise SetupError("Install the .NET SDK pinned in global.json.")
    for args, diagnostic in (
        (["--version"], "The pinned .NET SDK is not available."),
        (["dev-certs", "https", "--check"], "Create and trust a local ASP.NET Core HTTPS development certificate first."),
    ):
        result = subprocess.run([dotnet, *args], cwd=repo, env=base_environment(dict(os.environ)),
                                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                timeout=45, check=False)
        if result.returncode != 0:
            raise SetupError(diagnostic)
    check_ports()
    return dotnet


def create_run_root(repo: Path) -> Path:
    root = Path(tempfile.mkdtemp(prefix="umbfy-inqivo-sandbox-")).resolve()
    if root.is_relative_to(repo.resolve()):
        # The newly created empty directory is ours; do not place data in the checkout.
        root.rmdir()
        raise SetupError("Choose an OS temporary directory outside the checkout.")
    (root / "temp").mkdir()
    return root


def publish_local(dotnet: str, repo: Path, root: Path, role: str) -> Path:
    output = root / role
    output.mkdir()
    result = subprocess.run(
        [dotnet, "publish", str(project_path(repo, role)), "-c", "Release", "-o", str(output)],
        cwd=repo, env=base_environment(dict(os.environ)),
        stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=900, check=False,
    )
    if result.returncode != 0:
        raise SetupError(f"Local {role} build failed; inspect a separate local build privately.")
    # Never load a copied (possibly untracked) developer or server configuration.
    for config in output.glob("appsettings*.json"):
        if config.is_file() or config.is_symlink():
            config.unlink()
    (output / "appsettings.json").write_text("{}\n", encoding="utf-8")
    if role == "Api":
        (output / "Data").mkdir(exist_ok=False)
    return output


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


def wait_ready(process: subprocess.Popen, origin: str, role: str) -> None:
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())
    deadline = time.monotonic() + 180
    while time.monotonic() < deadline:
        if process.poll() is not None:
            raise SetupError(f"{role} exited during startup.")
        try:
            with opener.open(origin + "/health/ready", timeout=3) as response:
                if response.status == 200 and process.poll() is None:
                    return
        except (OSError, urllib.error.URLError):
            pass
        time.sleep(1)
    raise SetupError(f"{role} readiness did not pass; check the local HTTPS certificate and service startup.")


def prompt_secrets() -> tuple[tuple[str, str, str], str]:
    if not sys.stdin.isatty() or not sys.stderr.isatty():
        raise SetupError("Use a private interactive terminal; no credentials on command lines or redirected input.")
    with warnings.catch_warnings():
        warnings.simplefilter("error", getpass.GetPassWarning)
        stripe = (
            getpass.getpass("Stripe Sandbox secret key: "),
            getpass.getpass("Stripe CLI forwarding signing secret: "),
            getpass.getpass("Stripe Sandbox publishable key: "),
        )
        test_credentials(*stripe)
        password = getpass.getpass("New disposable admin password (at least 16 characters): ")
        if len(password) < 16 or password != getpass.getpass("Confirm disposable admin password: "):
            raise SetupError("Admin password is too short or confirmation does not match.")
    return stripe, password


def run(dotnet: str, repo: Path) -> None:
    # Build without any Stripe/bootstrap secrets. Only the API child gets them.
    root = create_run_root(repo)
    processes: list[subprocess.Popen] = []
    print(f"Private disposable runtime directory: {root}", flush=True)
    try:
        outputs = {}
        for role in ROLES:
            print(f"Building local {role}...", flush=True)
            outputs[role] = publish_local(dotnet, repo, root, role)
        stripe, password = prompt_secrets()
        check_ports()
        for role, origin in (("Api", API_HTTPS), ("Portal", PORTAL), ("Admin", ADMIN)):
            env = child_environment(role, dict(os.environ), root,
                                    stripe=stripe if role == "Api" else None,
                                    admin_password=password if role == "Api" else None)
            process = subprocess.Popen(
                [dotnet, str(outputs[role] / f"UMBFY.Ecosystem.{role}.dll")],
                cwd=outputs[role], env=env, stdin=subprocess.DEVNULL,
                stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
            )
            processes.append(process)
            del env
            if role == "Api":
                del stripe, password
            wait_ready(process, origin, role)
            if role == "Api":
                wait_ready(process, API_HTTP, "API webhook")
            print(f"{role} ready: {origin}", flush=True)
        print(f"Webhook forward target: {API_HTTP}/api/ecosystem/v1/payments/webhook", flush=True)
        print("Admin: sandbox-admin@example.invalid. Check Stripe Test status before checkout.", flush=True)
        print(f"Private email sink directory: {root / 'temp'}", flush=True)
        print("Local readiness only; Sandbox acceptance has NOT run. Ctrl+C stops these processes.", flush=True)
        while all(p.poll() is None for p in processes):
            time.sleep(1)
        raise SetupError("A Sandbox service stopped; end the test and investigate privately.")
    finally:
        for process in reversed(processes):
            if process.poll() is None:
                process.terminate()
        for process in reversed(processes):
            try:
                process.wait(timeout=10)
            except subprocess.TimeoutExpired:
                process.kill()
                process.wait(timeout=10)
        print("Sandbox processes stopped; private runtime files retained for operator review.", flush=True)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--run", action="store_true", help="Explicitly launch disposable local services; default is preflight only.")
    args = parser.parse_args()
    try:
        dotnet = preflight(REPO)
        print("Local preflight passed (SDK, certificate presence, loopback ports). No Stripe connection tested.")
        if args.run:
            run(dotnet, REPO)
        return 0
    except KeyboardInterrupt:
        print("Stopped by operator.")
        return 130
    except SetupError as exc:
        print(f"Sandbox setup stopped: {exc}", file=sys.stderr)
        return 1
    except (OSError, subprocess.SubprocessError, getpass.GetPassWarning, EOFError):
        # Do not output raw command, provider response, configuration, or exception text.
        print("Sandbox setup stopped: local runtime or private input unavailable.", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
