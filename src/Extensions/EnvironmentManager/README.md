# UMBFY Environment Manager

Compare, plan, approve, promote, verify, and recover Umbraco schema, content and media across environments — with deny-by-default mutation, logical-environment licensing, and multi-node awareness.

Publisher: **UMBFY** · NuGet: `UMBFY.Umbraco.EnvironmentManager` · Version: **1.0.0-rc.1** · Licence: [commercial](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/LICENSE-COMMERCIAL.txt)

**Documentation:** https://docs.umbfy.com/environment-manager/  
**Issues / feedback:** https://github.com/UMBFY/UMBFY-Packages/issues

> Release candidate packaging (ENV-14). This package is not claiming Marketplace approval, public NuGet publication, or live cloud certification.

## What it does

- Push and pull pages, media and document types from their menu ([how it works](docs/operations/content.md))
- Register Local / Dev / Staging / Production peers and test secure connectivity
- Capture schema snapshots and compare environments
- Detect drift, map dependencies, and assess promotion impact
- Build immutable promotion plans with approval gates
- Execute controlled schema promotion (Document Types, Element Types, Data Types, Templates, Dictionary, Languages)
- Verify destination state independently after promotion
- Assess and execute recovery for supported managed schema
- Bootstrap near-empty targets from a source snapshot
- Dashboard, setup wizard, diagnostics, and cluster awareness for load-balanced sites

## Non-goals (V1)

Environment Manager does **not**:

- Deploy application binaries or NuGet packages
- Perform full database restore / backup restore
- Require UMBFY Hub for Free edition capabilities

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install

```bash
dotnet add package UMBFY.Umbraco.EnvironmentManager --version 1.0.0-rc.1
```

Consumers do not need Node.js. Restart the site after install so package migrations can run.

### No configuration file required

Install, restart, open **Environment Manager → Settings**. Identity, environment type, transport
policy, timeouts, retention, and promotion routes are editable from the backoffice and apply
immediately — no restart, no JSON editing. Setup suggests an identity for a new install.

Everything the backoffice owns can still be pinned in configuration for infrastructure-as-code.
Precedence is **configuration → backoffice (database) → package default**: a pinned key shows as
read-only with its source named, and a backoffice save that would change it is rejected rather
than silently ignored.

```json
{
  "UMBFY": {
    "EnvironmentManager": {
      "Enabled": true,
      "LocalIdentity": "PROD",
      "LocalEnvironmentType": "Production"
    }
  }
}
```

Inbound API keys never need to be in configuration: generate or rotate one in Settings, or let a
pairing code create one. Stored keys are protected at rest and accepted alongside a configured
`RemoteApiKey`. A compare key only reads; a deploy key can also change this site while **Accept deployments**
is on, which it is not by default. Keep `AllowUnauthenticatedRemoteReads`, `TrustTestLicenseKey` and `LiveValidation`
out of anything but a developer machine.

### Connect two environments with one paste

On the environment to be read: **Settings → Share this environment → Generate code**.
On the managing environment: **Environments → Connect environment**, paste, done — the peer is
registered and the connection is probed in the same action. The code carries base URL, identity,
type, protocol version, and inbound key, so treat it like a password; it expires (60 minutes by
default), re-sharing reuses the existing key so paired sites keep working, and the SSRF endpoint
policy still applies on redeem. The full manual form is still there for sites that cannot issue a
code.

### Readiness checks instead of guesswork

**Setup → Check readiness** (also on the Overview banner, in Settings, and at
`GET …/umbfy/environment-manager/setup/readiness`) reports identity, inbound access, peer
connectivity and transport, promotion routes, baseline snapshots, cluster topology confidence,
licence state, and any development-only switch left enabled — each with the fix next to the
finding and a link to the screen that applies it.

## Editions

| Edition | Capabilities |
| --- | --- |
| **Free** | Dashboard, connection diagnostics, snapshots, compare, basic drift |
| **Professional** | Free + promotion plan/execute, bootstrap, verification, recovery, multi-environment, advanced cluster, advanced approvals |
| **Agency** | Professional + advanced governance |
| **Enterprise** | Agency + enterprise integration hooks |

[UMBFY Commercial Software Licence](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/LICENSE-COMMERCIAL.txt). The Basics are free on any number of production sites, including client work; the other features need a licence key. You may always read, debug and extend the source, and anything you build with it is yours. The one thing the licence does not permit is removing the licence check and redistributing that build.

Free capabilities work **without Hub**. Paid capabilities require a valid **RS256 signed license** (or a usable Hub-reported license mapped to an edition). Hub unavailability never grants paid access.

See [commercial editions](docs/marketplace/commercial-editions.md) and [licensing](docs/licensing.md).

## License activation

1. Open **Environment Manager → Settings → Licensing** (or call `GET …/licensing/status`).
2. As a backoffice **administrator**, paste the signed license envelope JSON.
3. Activate via the UI or `POST …/licensing/activate`.
4. Confirm edition and granted capabilities on the status response.

A previously activated valid signed license continues to work **offline until expiry**. Clearing the license returns the site to Free.

### License credentials ≠ Environment API credentials

| Credential | Purpose |
| --- | --- |
| **Signed license / Hub license** | Commercial entitlement (which product features are allowed) |
| **Environment API key** | Authenticate Environment Manager protocol calls between Umbraco peers |

These are never interchangeable. Activating a license does not configure remote access; rotating an API key does not change entitlements.

### Site counting

Licenses count **logical environments** (`LocalIdentity`), not application nodes behind a load balancer. See [SITE-COUNTING.md](docs/licensing/SITE-COUNTING.md).

### Offline policy

See [OFFLINE-POLICY.md](docs/licensing/OFFLINE-POLICY.md). Summary: valid activated signed licenses work offline until `expiresUtc`; Hub outage does not invent paid entitlements.

## Safety model

Remote mutation is deny-by-default. The only mutation path is:

```text
Compare → Plan → Approve → Execute → Verify → (Recover)
```

**Sync & Deploy** runs these steps for you. A rule per type of target decides whether a person has to confirm or approve
first; Production needs approval unless you change that rule. The target decides whether it accepts deployments at all.
 Production is an explicit environment type with stronger acknowledgements.

## Compatibility

| Area | Status |
| --- | --- |
| Umbraco 17 / 18 | Supported (`[17.0.0,19.0.0)`) |
| Single-node | Supported |
| Multi-node (shared DB + fencing) | Architecturally supported; Docker disposable live proof exercised in ENV-13 |
| Azure / AWS / GCP / IIS ARR / NGINX / K8s | Architectural compatibility documented; live cloud certification not claimed |
| Shared hosting | Partial / often blocked for multi-node |

Details: [compatibility](docs/compatibility.md), [hosting](docs/hosting/).

## Identity

| Concern | Value |
| --- | --- |
| NuGet / Package ID | `UMBFY.Umbraco.EnvironmentManager` |
| Display name | UMBFY Environment Manager |
| Alias prefix | `UMBFY.EnvironmentManager.` |
| App_Plugins | `/App_Plugins/UMBFY.EnvironmentManager/` |
| Options section | `UMBFY:EnvironmentManager` |
| Management API prefix | `umbfy/environment-manager` |
| Remote protocol | `/umbraco/umbfy/environment-manager/v1/*` |
| Protocol version | `1` |

## Documentation

| Topic | Path |
| --- | --- |
| Overview | [docs/Overview.md](docs/Overview.md) |
| Getting started | [docs/getting-started/](docs/getting-started/) |
| Environments | [docs/environments/](docs/environments/) |
| Operations | [docs/operations/](docs/operations/) |
| Licensing | [docs/licensing.md](docs/licensing.md) |
| Security | [docs/security.md](docs/security.md) |
| Troubleshooting | [docs/troubleshooting.md](docs/troubleshooting.md) |
| API reference | [docs/api-reference.md](docs/api-reference.md) |
| Upgrade guide | [docs/upgrade-guide.md](docs/upgrade-guide.md) |
| Release notes | [docs/release-notes.md](docs/release-notes.md) |

Public mirror: https://docs.umbfy.com/environment-manager/

## Support / Feedback

https://github.com/UMBFY/UMBFY-Packages/issues
