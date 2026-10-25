#!/usr/bin/env python3
"""Drive the disposable Local → Docker Environment Manager proof.

Reads tests/EnvironmentManager/Docker/.env. Writes redacted JSON under
artifacts/environment-manager/docker-e2e/. Does not print passwords, API keys,
cookies, or license envelopes.
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import json
import os
import secrets
import subprocess
import sys
import time
import urllib.parse
from pathlib import Path

import requests

ROOT = Path(__file__).resolve().parents[4]
DOCKER_DIR = ROOT / "tests" / "EnvironmentManager" / "Docker"
ENV_FILE = DOCKER_DIR / ".env"
EVIDENCE = ROOT / "artifacts" / "environment-manager" / "docker-e2e"
ENVELOPE = EVIDENCE / "professional-envelope.json"
API = "/umbraco/management/api/v1/umbfy/environment-manager"
MARKER = "d0c4e2e1-1111-4111-8111-11111111110"
DOC_ALIAS = "umbfyDockerE2eDoc"
DISPOSABLE_TOKENS = (
    DOC_ALIAS,
    "umbfyDockerE2eElement",
    "umbfyDockerE2eSeo",
    "umbfyDockerE2eTemplate",
    "UMBFY Docker E2E Text",
    "umbfy.docker.e2e.greeting",
    "sv-SE",
    "Swedish",
    MARKER,
)
SECRET_KEYS = {
    "apikey",
    "password",
    "envelopejson",
    "authorization",
    "cookie",
    "accesstoken",
    "refreshtoken",
    "codeverifier",
}
MUTABLE_STATES = {"Added", "Modified", "Removed", "Conflict"}


def load_env() -> dict[str, str]:
    if not ENV_FILE.exists():
        raise SystemExit(f"Missing {ENV_FILE}")
    values: dict[str, str] = {}
    for line in ENV_FILE.read_text(encoding="utf-8").splitlines():
        if not line or line.lstrip().startswith("#") or "=" not in line:
            continue
        name, value = line.split("=", 1)
        values[name.strip()] = value
    return values


def redact(value):
    if isinstance(value, dict):
        cleaned = {}
        for key, item in value.items():
            if key.lower().replace("_", "") in SECRET_KEYS:
                cleaned[key] = "[redacted]"
            else:
                cleaned[key] = redact(item)
        return cleaned
    if isinstance(value, list):
        return [redact(item) for item in value]
    return value


def save(name: str, payload) -> None:
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    path = EVIDENCE / name
    path.write_text(json.dumps(redact(payload), indent=2, default=str), encoding="utf-8")


def docker(*args: str) -> subprocess.CompletedProcess[str]:
    cmd = ["docker", *args]
    probe = subprocess.run(["docker", "info"], capture_output=True, text=True)
    if probe.returncode != 0:
        cmd = ["sudo", *cmd]
    return subprocess.run(cmd, capture_output=True, text=True)


def wait_run(base: str, timeout: int = 240) -> dict:
    deadline = time.time() + timeout
    last = ""
    url = base.rstrip("/") + "/umbraco/management/api/v1/server/status"
    while time.time() < deadline:
        try:
            response = requests.get(url, timeout=5)
            last = f"{response.status_code} {response.text[:200]}"
            if response.status_code == 200 and "Run" in response.text:
                return response.json()
        except requests.RequestException as exc:
            last = type(exc).__name__
        time.sleep(3)
    raise TimeoutError(f"{base} did not reach Run ({last})")


def b64url(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("ascii")


class Backoffice:
    def __init__(self, base: str, email: str, password: str):
        self.base = base.rstrip("/")
        self.email = email
        self.password = password
        self.session = requests.Session()
        self.token = ""

    def login(self) -> None:
        login = self.session.post(
            self.base + "/umbraco/management/api/v1/security/back-office/login",
            json={"username": self.email, "password": self.password},
            timeout=60,
        )
        if login.status_code != 200:
            raise RuntimeError(f"login failed: HTTP {login.status_code}")
        verifier = secrets.token_urlsafe(48)
        challenge = b64url(hashlib.sha256(verifier.encode("ascii")).digest())
        redirect = self.base + "/umbraco/oauth_complete"
        authorize = self.session.get(
            self.base + "/umbraco/management/api/v1/security/back-office/authorize",
            params={
                "response_type": "code",
                "client_id": "umbraco-back-office",
                "redirect_uri": redirect,
                "scope": "offline_access",
                "code_challenge": challenge,
                "code_challenge_method": "S256",
                "state": secrets.token_urlsafe(12),
            },
            allow_redirects=False,
            timeout=60,
        )
        if authorize.status_code not in (302, 303):
            raise RuntimeError(f"authorize failed: HTTP {authorize.status_code}")
        token = self.session.post(
            self.base + "/umbraco/management/api/v1/security/back-office/token",
            data={
                "grant_type": "authorization_code",
                "client_id": "umbraco-back-office",
                "code": "[redacted]",
                "code_verifier": verifier,
                "redirect_uri": redirect,
            },
            timeout=60,
        )
        if token.status_code != 200:
            raise RuntimeError(f"token failed: HTTP {token.status_code}")
        body = token.json()
        # Umbraco returns the literal placeholder access_token and stores the real
        # credential in the umbAccessToken cookie. Both must be sent together.
        access = body.get("access_token") or self.session.cookies.get("umbAccessToken") or ""
        if not access:
            raise RuntimeError("token response did not yield an access token")
        self.token = access

    def request(self, method: str, path: str, **kwargs):
        headers = kwargs.pop("headers", {})
        headers["Authorization"] = f"Bearer {self.token}"
        headers.setdefault("Accept", "application/json")
        return self.session.request(method, self.base + path, headers=headers, timeout=180, **kwargs)

    def json(self, method: str, path: str, **kwargs):
        response = self.request(method, path, **kwargs)
        payload = None
        if response.content:
            try:
                payload = response.json()
            except ValueError:
                payload = {"raw": response.text[:2000]}
        return response.status_code, payload


def asset_checks(base: str) -> list[dict]:
    paths = [
        "/umbraco",
        "/umbraco/login",
        "/App_Plugins/UMBFY.EnvironmentManager/umbraco-package.json",
        "/App_Plugins/UMBFY.EnvironmentManager/umbfy-environment-manager.js",
        "/App_Plugins/UMBFY.EnvironmentManager/assets/icons/environment-manager-icon.svg",
        "/App_Plugins/UMBFY.EnvironmentManager/assets/icons/environment-manager-icon-32.png",
    ]
    results = []
    for path in paths:
        response = requests.get(base.rstrip("/") + path, timeout=30, allow_redirects=False)
        results.append({"path": path, "status": response.status_code, "length": len(response.content)})
    return results


def remote_identity(base: str, api_key: str | None) -> dict:
    headers = {}
    if api_key:
        headers["X-UMBFY-EM-ApiKey"] = api_key
    response = requests.get(
        base.rstrip("/") + "/umbraco/umbfy/environment-manager/v1/identity",
        headers=headers,
        timeout=30,
    )
    body = None
    try:
        body = response.json()
    except ValueError:
        body = {"raw": response.text[:500]}
    return {"status": response.status_code, "body": body}


def differences(client: Backoffice, comparison_id: str) -> list[dict]:
    items: list[dict] = []
    skip = 0
    total = None
    while total is None or skip < total:
        status, page = client.json("GET", f"{API}/comparisons/{comparison_id}?skip={skip}&take=200")
        if status != 200 or not isinstance(page, dict):
            raise RuntimeError(f"comparison page failed: HTTP {status}")
        batch = page.get("differences") or []
        items.extend(batch)
        total = int(page.get("totalFiltered") or len(items))
        if not batch:
            break
        skip += len(batch)
    return items


def is_disposable(diff: dict) -> bool:
    if str(diff.get("state") or "") not in MUTABLE_STATES:
        return False
    blob = " ".join(
        str(diff.get(key) or "")
        for key in ("stableKey", "name", "logicalIdentity", "sourceIdentity", "targetIdentity", "summary", "kind")
    )
    lowered = blob.lower()
    if "en-us" in lowered and MARKER not in lowered and DOC_ALIAS.lower() not in lowered:
        return False
    return any(token.lower() in lowered for token in DISPOSABLE_TOKENS)


def slim_plan(payload) -> dict:
    if not isinstance(payload, dict):
        return {"payload": payload}
    summary = payload.get("summary") or {}
    steps = payload.get("steps") or []
    return {
        "id": payload.get("id"),
        "status": payload.get("status"),
        "planningReadiness": payload.get("planningReadiness"),
        "selectionMode": payload.get("selectionMode"),
        "summary": summary,
        "blockers": payload.get("blockers"),
        "warnings": payload.get("warnings"),
        "steps": [
            {
                "operation": step.get("operation"),
                "kind": step.get("kind"),
                "displayName": step.get("displayName"),
                "selectionReason": step.get("selectionReason"),
                "destructive": step.get("destructive"),
            }
            for step in steps
        ],
    }


def slim_deployment(payload) -> dict:
    if not isinstance(payload, dict):
        return {"payload": payload}
    return {
        "id": payload.get("id"),
        "status": payload.get("status"),
        "failureCode": payload.get("failureCode"),
        "failureMessage": payload.get("failureMessage"),
        "succeededSteps": payload.get("succeededSteps"),
        "failedSteps": payload.get("failedSteps"),
        "totalSteps": payload.get("totalSteps"),
        "steps": [
            {
                "sequence": step.get("sequence"),
                "operation": step.get("operation"),
                "kind": step.get("kind"),
                "displayName": step.get("displayName"),
                "status": step.get("status"),
                "failureCode": step.get("failureCode"),
                "failureMessage": step.get("failureMessage"),
            }
            for step in payload.get("steps") or []
        ],
    }


def create_plan(client: Backoffice, comparison_id: str, mode: str, keys: list[str] | None = None) -> tuple[int, dict]:
    selection: dict = {"mode": mode}
    if mode == "selected":
        selection["differenceIds"] = keys or []
    status, payload = client.json(
        "POST",
        f"{API}/comparisons/{comparison_id}/plans",
        json={"selection": selection},
    )
    return status, payload if isinstance(payload, dict) else {"payload": payload}


def approve(client: Backoffice, plan_id: str) -> tuple[int, dict, int, dict]:
    status, request = client.json("POST", f"{API}/plans/{plan_id}/approval-requests")
    if status != 200 or not isinstance(request, dict):
        return status, request if isinstance(request, dict) else {"payload": request}, 0, {}
    approve_status, approved = client.json(
        "POST",
        f"{API}/approval-requests/{request['id']}/approve",
        json={
            "comment": "Docker E2E approver",
            "destructiveAcknowledged": True,
            "criticalRiskAcknowledged": True,
        },
    )
    return status, request, approve_status, approved if isinstance(approved, dict) else {"payload": approved}


def execute(client: Backoffice, plan_id: str) -> tuple[int, dict]:
    status, payload = client.json(
        "POST",
        f"{API}/plans/{plan_id}/execute",
        json={"productionConfirmed": False},
    )
    return status, payload if isinstance(payload, dict) else {"payload": payload}


def capture(client: Backoffice, environment_id: str) -> dict:
    status, payload = client.json("POST", f"{API}/environments/{environment_id}/snapshots")
    if status not in (200, 201) or not isinstance(payload, dict):
        raise RuntimeError(f"snapshot failed: HTTP {status} {payload}")
    return payload


def compare(client: Backoffice, source_id: str, target_id: str) -> dict:
    status, payload = client.json(
        "POST",
        f"{API}/comparisons",
        json={
            "sourceEnvironmentId": source_id,
            "targetEnvironmentId": target_id,
            "useLatestSuccessfulSnapshots": True,
        },
    )
    if status not in (200, 201) or not isinstance(payload, dict):
        raise RuntimeError(f"compare failed: HTTP {status} {payload}")
    return payload


def register(client: Backoffice, body: dict) -> tuple[int, dict]:
    status, payload = client.json("POST", f"{API}/environments", json=body)
    return status, payload if isinstance(payload, dict) else {"payload": payload}


def find_environment(client: Backoffice, endpoint: str) -> dict | None:
    status, payload = client.json("GET", f"{API}/environments")
    if status != 200 or not isinstance(payload, dict):
        return None
    wanted = endpoint.rstrip("/")
    for item in payload.get("items") or []:
        current = str(item.get("endpoint") or "").rstrip("/")
        if current == wanted:
            return item
    return None


def control(base: str, key: str, path: str, body: dict | None = None) -> tuple[int, dict]:
    response = requests.request(
        "POST" if body is not None or path != "status" else "GET",
        base.rstrip("/") + "/umbraco/umbfy/docker-e2e/" + path,
        headers={"X-UMBFY-DockerE2E-Key": key, "Accept": "application/json"},
        json=body,
        timeout=120,
    )
    try:
        payload = response.json()
    except ValueError:
        payload = {"raw": response.text[:500]}
    return response.status_code, payload if isinstance(payload, dict) else {"payload": payload}


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--check-install", action="store_true")
    parser.add_argument("--include-bootstrap", action="store_true")
    args = parser.parse_args()
    env = load_env()
    source = env["SOURCE_URL"]
    staging = env["STAGING_URL"]
    evidence: dict = {"windowsHost": "NOT RUN", "sqlServer": "NOT RUN"}

    staging_status = wait_run(staging)
    evidence["stagingServer"] = staging_status
    evidence["assets"] = asset_checks(staging)
    evidence["remoteUnauthenticated"] = remote_identity(staging, None)
    evidence["remoteAuthenticated"] = remote_identity(staging, env["STAGING_REMOTE_API_KEY"])

    if args.check_install:
        restarted = docker("restart", "umbfy-env-staging")
        evidence["restartExit"] = restarted.returncode
        evidence["stagingAfterRestart"] = wait_run(staging, timeout=300)
        evidence["remoteAfterRestart"] = remote_identity(staging, env["STAGING_REMOTE_API_KEY"])
        keys = docker("exec", "umbfy-env-staging", "sh", "-c", "ls -l /data/keys; ls -l /data/db")
        evidence["persistentFiles"] = keys.stdout
        save("install.json", evidence)
        failed = [item for item in evidence["assets"] if item["status"] != 200]
        identity = evidence["remoteAuthenticated"]
        ok = (
            not failed
            and evidence["remoteUnauthenticated"]["status"] == 401
            and identity["status"] == 200
            and (identity.get("body") or {}).get("identity") == env["STAGING_IDENTITY"]
        )
        print("install", "PASS" if ok else "FAIL")
        return 0 if ok else 1

    source_status = wait_run(source)
    evidence["sourceServer"] = source_status
    admin = Backoffice(source, env["ADMIN_EMAIL"], env["ADMIN_PASSWORD"])
    admin.login()
    if not ENVELOPE.exists():
        raise SystemExit(f"Missing license envelope at {ENVELOPE}")
    envelope = ENVELOPE.read_text(encoding="utf-8")
    lic_status, lic_body = admin.json("POST", f"{API}/licensing/activate", json={"envelopeJson": envelope})
    evidence["licenseActivation"] = {"status": lic_status, "body": lic_body}
    status_code, license_status = admin.json("GET", f"{API}/licensing/status")
    evidence["licenseStatus"] = {"status": status_code, "body": license_status}

    seed_status, seed_body = control(source, env["LOCAL_CONTROL_KEY"], "seed", {})
    evidence["seed"] = {"status": seed_status, "body": seed_body}
    approver_status, approver_body = control(
        source,
        env["LOCAL_CONTROL_KEY"],
        "ensure-approver",
        {
            "email": env["APPROVER_EMAIL"],
            "userName": env["APPROVER_USERNAME"],
            "name": "Docker Approver",
            "password": env["APPROVER_PASSWORD"],
        },
    )
    evidence["ensureApprover"] = {"status": approver_status, "created": approver_body.get("email") == env["APPROVER_EMAIL"] or approver_status == 200}

    local_status, local_env = admin.json("POST", f"{API}/environments/ensure-local")
    evidence["ensureLocal"] = {"status": local_status, "id": (local_env or {}).get("id"), "type": (local_env or {}).get("type")}
    if local_status not in (200, 201) or not isinstance(local_env, dict):
        save("connection.json", evidence)
        print("ensure-local failed")
        return 1

    wrong_body = {
        "name": "Docker Staging",
        "type": "Staging",
        "endpoint": staging.rstrip("/") + "/",
        "isEnabled": True,
        "authenticationType": "ApiKey",
        "expectedRemoteIdentity": "ENV-WRONG-IDENTITY",
        "apiKey": env["STAGING_REMOTE_API_KEY"],
    }
    wrong_status, wrong_env = register(admin, wrong_body)
    if wrong_status == 409:
        wrong_env = find_environment(admin, staging) or {}
        wrong_status = 200 if wrong_env else 409
    evidence["wrongRegistration"] = {"status": wrong_status, "id": wrong_env.get("id")}
    if wrong_env.get("id"):
        # An existing registration may already have the correct identity. Put the mismatch first.
        put_wrong_status, _ = admin.json("PUT", f"{API}/environments/{wrong_env['id']}", json=wrong_body)
        evidence["wrongRegistration"]["put"] = put_wrong_status
        probe_status, probe = admin.json("POST", f"{API}/environments/{wrong_env['id']}/test-connection")
        evidence["wrongIdentityProbe"] = {"status": probe_status, "body": probe}
        corrected = dict(wrong_body)
        corrected["expectedRemoteIdentity"] = env["STAGING_IDENTITY"]
        put_status, put_body = admin.json("PUT", f"{API}/environments/{wrong_env['id']}", json=corrected)
        evidence["correctedRegistration"] = {"status": put_status, "id": (put_body or {}).get("id") if isinstance(put_body, dict) else None}
        staging_env = put_body if isinstance(put_body, dict) and put_body.get("id") else wrong_env
    else:
        good_body = dict(wrong_body)
        good_body["expectedRemoteIdentity"] = env["STAGING_IDENTITY"]
        good_status, staging_env = register(admin, good_body)
        evidence["correctedRegistration"] = {"status": good_status, "id": staging_env.get("id")}
    if not staging_env.get("id"):
        save("connection.json", evidence)
        print("staging registration failed")
        return 1
    good_probe_status, good_probe = admin.json("POST", f"{API}/environments/{staging_env['id']}/test-connection")
    evidence["connection"] = {"status": good_probe_status, "body": good_probe}
    save("connection.json", evidence)

    source_snapshot = capture(admin, local_env["id"])
    target_snapshot = capture(admin, staging_env["id"])
    evidence["snapshots"] = {
        "source": {"id": source_snapshot.get("snapshotId") or source_snapshot.get("id"), "itemCount": source_snapshot.get("itemCount")},
        "target": {"id": target_snapshot.get("snapshotId") or target_snapshot.get("id"), "itemCount": target_snapshot.get("itemCount")},
    }
    comparison = compare(admin, local_env["id"], staging_env["id"])
    comparison_id = comparison["id"]
    diffs = differences(admin, comparison_id)
    disposable = [item for item in diffs if is_disposable(item)]
    evidence["comparison"] = {"id": comparison_id, "total": comparison.get("total"), "added": comparison.get("added"), "disposable": len(disposable)}

    all_status, all_plan = create_plan(admin, comparison_id, "all")
    evidence["fullPlanNotExecuted"] = {"status": all_status, "plan": slim_plan(all_plan), "executed": False}
    doc_keys = [
        item["stableKey"]
        for item in disposable
        if item.get("kind") == "DocumentType" and DOC_ALIAS in " ".join(
            str(item.get(key) or "") for key in ("name", "logicalIdentity", "stableKey")
        )
    ]
    doc_status, doc_plan = create_plan(admin, comparison_id, "selected", doc_keys[:1] or doc_keys)
    evidence["documentTypeOnlyPlan"] = {"status": doc_status, "plan": slim_plan(doc_plan), "executed": False}
    selected_keys = [item["stableKey"] for item in disposable]
    plan_status, plan = create_plan(admin, comparison_id, "selected", selected_keys)
    evidence["disposablePlan"] = {"status": plan_status, "plan": slim_plan(plan)}
    if plan_status != 200 or not isinstance(plan, dict) or not plan.get("id"):
        save("transfer.json", evidence)
        print("disposable plan was not created")
        return 1

    self_request_status, self_request, self_approve_status, self_approve = approve(admin, plan["id"])
    evidence["selfApproval"] = {
        "requestStatus": self_request_status,
        "approveStatus": self_approve_status,
        "body": self_approve,
    }
    approver = Backoffice(source, env["APPROVER_EMAIL"], env["APPROVER_PASSWORD"])
    approver.login()
    request_id = self_request.get("id") if isinstance(self_request, dict) else None
    if self_approve_status == 200:
        evidence["approver"] = {"skipped": True, "reason": "self-approval unexpectedly succeeded"}
    else:
        if not request_id or str((self_approve or {}).get("status", "")).lower() in {"rejected", "cancelled"}:
            request_status, fresh = admin.json("POST", f"{API}/plans/{plan['id']}/approval-requests")
            request_id = fresh.get("id") if isinstance(fresh, dict) else None
            evidence["freshApprovalRequest"] = request_status
        approve_status, approved = approver.json(
            "POST",
            f"{API}/approval-requests/{request_id}/approve",
            json={
                "comment": "Docker E2E second approver",
                "destructiveAcknowledged": True,
                "criticalRiskAcknowledged": True,
            },
        )
        evidence["approver"] = {"status": approve_status, "body": approved}

    anonymous = requests.post(
        source.rstrip("/") + f"{API}/plans/{plan['id']}/execute",
        json={"productionConfirmed": False},
        timeout=30,
    )
    evidence["anonymousExecute"] = {"status": anonymous.status_code}
    exec_status, deployment = execute(admin, plan["id"])
    evidence["execute"] = {"status": exec_status, "deployment": slim_deployment(deployment)}
    deployment_id = deployment.get("id") if isinstance(deployment, dict) else None
    if deployment_id and deployment.get("status") == "Succeeded":
        verify_status, verification = admin.json("POST", f"{API}/deployments/{deployment_id}/verify")
        evidence["verification"] = {
            "status": verify_status,
            "body": {
                "status": (verification or {}).get("status") if isinstance(verification, dict) else None,
                "summary": (verification or {}).get("summary") if isinstance(verification, dict) else None,
                "unexpectedChanges": (verification or {}).get("unexpectedChanges") if isinstance(verification, dict) else None,
                "findings": (verification or {}).get("findings") if isinstance(verification, dict) else None,
                "steps": [
                    {
                        "kind": step.get("kind"),
                        "displayName": step.get("displayName"),
                        "status": step.get("status"),
                        "differences": step.get("differences"),
                    }
                    for step in ((verification or {}).get("steps") or [])
                ] if isinstance(verification, dict) else [],
            },
        }
        history_status, history = admin.json("GET", f"{API}/deployments")
        evidence["deploymentHistory"] = {"status": history_status, "count": len((history or {}).get("items") or []) if isinstance(history, dict) else None}
        recovery_status, recovery = admin.json("POST", f"{API}/deployments/{deployment_id}/recovery/assess")
        evidence["recovery"] = {
            "status": recovery_status,
            "body": {key: (recovery or {}).get(key) for key in ("status", "summary", "failureCode", "failureMessage")}
            if isinstance(recovery, dict) else recovery,
        }

        mutate_status, mutate_body = control(source, env["LOCAL_CONTROL_KEY"], "mutate", {})
        evidence["mutate"] = {"status": mutate_status, "titleIsMandatory": mutate_body.get("titleIsMandatory")}
        capture(admin, local_env["id"])
        capture(admin, staging_env["id"])
        update_comparison = compare(admin, local_env["id"], staging_env["id"])
        update_diffs = [item for item in differences(admin, update_comparison["id"]) if is_disposable(item)]
        update_keys = [item["stableKey"] for item in update_diffs]
        update_plan_status, update_plan = create_plan(admin, update_comparison["id"], "selected", update_keys)
        evidence["updatePlan"] = {"status": update_plan_status, "selected": len(update_keys), "plan": slim_plan(update_plan)}
        if update_plan_status == 200 and isinstance(update_plan, dict) and update_plan.get("id"):
            req_status, req_body = admin.json("POST", f"{API}/plans/{update_plan['id']}/approval-requests")
            update_approve_status = 0
            if req_status == 200 and isinstance(req_body, dict):
                update_approve_status, _ = approver.json(
                    "POST",
                    f"{API}/approval-requests/{req_body['id']}/approve",
                    json={"comment": "update approval", "destructiveAcknowledged": True, "criticalRiskAcknowledged": True},
                )
            evidence["updateApproval"] = {"request": req_status, "approve": update_approve_status}
            control(source, env["LOCAL_CONTROL_KEY"], "mutate", {})
            # Freshness compares the latest successful snapshot, not the live database.
            capture(admin, local_env["id"])
            stale_status, stale = execute(admin, update_plan["id"])
            evidence["staleExecute"] = {"status": stale_status, "deployment": slim_deployment(stale)}
            control(source, env["LOCAL_CONTROL_KEY"], "mutate", {})
            capture(admin, local_env["id"])
            capture(admin, staging_env["id"])
            restored = compare(admin, local_env["id"], staging_env["id"])
            restored_keys = [item["stableKey"] for item in differences(admin, restored["id"]) if is_disposable(item)]
            restored_status, restored_plan = create_plan(admin, restored["id"], "selected", restored_keys)
            evidence["restoredPlan"] = {"status": restored_status, "selected": len(restored_keys), "plan": slim_plan(restored_plan)}
            if restored_status == 200 and isinstance(restored_plan, dict) and restored_plan.get("id") and restored_keys:
                req_status, req_body = admin.json("POST", f"{API}/plans/{restored_plan['id']}/approval-requests")
                if req_status == 200 and isinstance(req_body, dict):
                    approver.json(
                        "POST",
                        f"{API}/approval-requests/{req_body['id']}/approve",
                        json={"comment": "restored update", "destructiveAcknowledged": True, "criticalRiskAcknowledged": True},
                    )
                restored_exec_status, restored_exec = execute(admin, restored_plan["id"])
                evidence["updateExecute"] = {"status": restored_exec_status, "deployment": slim_deployment(restored_exec)}
                if restored_exec.get("id") and restored_exec.get("status") == "Succeeded":
                    update_verify_status, update_verification = admin.json(
                        "POST", f"{API}/deployments/{restored_exec['id']}/verify"
                    )
                    evidence["updateVerification"] = {
                        "status": update_verify_status,
                        "body": {
                            "status": (update_verification or {}).get("status") if isinstance(update_verification, dict) else None,
                            "summary": (update_verification or {}).get("summary") if isinstance(update_verification, dict) else None,
                            "findings": (update_verification or {}).get("findings") if isinstance(update_verification, dict) else None,
                        },
                    }

        remove_status, remove_body = control(source, env["LOCAL_CONTROL_KEY"], "remove-document-type", {})
        evidence["removeDocumentType"] = {"status": remove_status, "body": {k: remove_body.get(k) for k in ("documentType", "titleIsMandatory")}}
        capture(admin, local_env["id"])
        capture(admin, staging_env["id"])
        delete_comparison = compare(admin, local_env["id"], staging_env["id"])
        delete_keys = [
            item["stableKey"]
            for item in differences(admin, delete_comparison["id"])
            if item.get("kind") == "DocumentType" and DOC_ALIAS in json.dumps(item)
        ]
        delete_status, delete_plan = create_plan(admin, delete_comparison["id"], "selected", delete_keys)
        evidence["deletePlanNotExecuted"] = {
            "status": delete_status,
            "selected": delete_keys,
            "plan": slim_plan(delete_plan),
            "approved": False,
            "executed": False,
        }

    if args.include_bootstrap:
        evidence["bootstrap"] = "REQUESTED"
    else:
        evidence["bootstrap"] = "NOT RUN"

    save("transfer.json", evidence)
    execute_body = evidence.get("execute", {}).get("deployment", {})
    verification_body = (evidence.get("verification") or {}).get("body") or {}
    passed = (
        evidence.get("wrongIdentityProbe", {}).get("body", {}).get("status") == "IdentityMismatch"
        and evidence.get("connection", {}).get("body", {}).get("status") in {"Healthy", "Degraded"}
        and evidence.get("anonymousExecute", {}).get("status") in {401, 403}
        and evidence.get("selfApproval", {}).get("approveStatus") == 400
        and (evidence.get("disposablePlan") or {}).get("plan", {}).get("summary", {}).get("creates", 0) >= 8
        and execute_body.get("status") == "Succeeded"
        and verification_body.get("status") in {"Verified", "VerifiedWithWarnings"}
        and evidence.get("staleExecute", {}).get("deployment", {}).get("status") != "Succeeded"
        and evidence.get("updateExecute", {}).get("deployment", {}).get("status") == "Succeeded"
        and (evidence.get("updateVerification") or {}).get("body", {}).get("status") in {"Verified", "VerifiedWithWarnings"}
        and evidence.get("deletePlanNotExecuted", {}).get("executed") is False
    )
    print("transfer", "PASS" if passed else "CONDITIONAL", "execute", execute_body.get("status"), "verification", verification_body.get("status"))
    return 0 if passed else 2


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        save("error.json", {"error": str(exc)})
        print(f"e2e error: {exc}", file=sys.stderr)
        raise
