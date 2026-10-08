# UMBFY Environment Manager

Package for comparing, planning, approving, promoting, verifying, and rolling back Umbraco environments.

Publisher: **UMBFY** · NuGet: `UMBFY.Umbraco.EnvironmentManager` · License: MIT

**Documentation:** https://docs.umbfy.com/environment-manager/  
**Issues / feedback:** https://github.com/UMBFY/UMBFY-Packages/issues

## Supported Umbraco versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

NuGet dependency range: `[17.0.0,19.0.0)`.

## Install

```bash
dotnet add package UMBFY.Umbraco.EnvironmentManager
```

Consumers do not need Node.js.

## Current phase: ENV-01

ENV-01 adds secure **read-only** connectivity on top of the ENV-00 foundation:

- Register / update / delete local environment registrations
- Configure API-key authentication with DataProtection-protected secrets
- Test connection, verify remote identity, discover capabilities, evaluate health
- Read-only remote protocol API (`/umbraco/umbfy/environment-manager/v1/*`)
- Backoffice Environments management UI

**ENV-01 remote communication is read-only. Environment Manager cannot modify a remote Umbraco environment in this phase.**

See `docs/ENV-01.md` for connection, identity, SSRF, and TLS details.

## Safety model

Remote mutation starts denied. The future execution pipeline is:

```text
Compare → Plan → Approve → Execute → Verify
```

There is no shortcut from Compare to mutating Production. Production is an explicit environment type so later phases can enforce stronger safeguards.

## Configuration

```json
{
  "UMBFY": {
    "EnvironmentManager": {
      "Enabled": true,
      "LocalIdentity": "ENV-LOCAL-001",
      "LocalEnvironmentType": "Local",
      "RemoteApiKey": "<user-secrets or environment variable>",
      "AllowHttpForLocalhost": true,
      "ConnectionTimeoutSeconds": 15
    }
  }
}
```

Outbound API keys for registered environments are stored as DataProtection payloads, never as plaintext columns. Incoming `RemoteApiKey` belongs in configuration / user-secrets / environment variables.

## Identity

| Concern | Value |
| --- | --- |
| NuGet / Package ID | `UMBFY.Umbraco.EnvironmentManager` |
| Display name | UMBFY Environment Manager |
| Alias prefix | `UMBFY.EnvironmentManager.` |
| App_Plugins | `/App_Plugins/UMBFY.EnvironmentManager/` |
| Options section | `UMBFY:EnvironmentManager` |
| Protocol version | `1` |

## Licensing

Environment Manager is prepared to use the shared UMBFY licensing system in a later packaging phase. ENV-01 does not require the customer portal, Hub server, or a live licensing server.

## Roadmap

| Phase | Focus |
| --- | --- |
| ENV-00 | Foundation |
| ENV-01 | Registration, secure connectivity & health (current) |
| ENV-02 | Snapshots |
| ENV-03 | Comparison |
| ENV-04 | Drift |
| ENV-05 | Dependencies |
| ENV-06 | Impact |
| ENV-07 | Planning |
| ENV-08 | Approval |
| ENV-09 | Promotion |
| ENV-10 | Verification |
| ENV-11 | Recovery |
| ENV-12 | Backoffice UX |
| ENV-13 | Hardening |
| ENV-14 | Packaging |
| ENV-15 | Production proof |

## Support / Feedback

https://github.com/UMBFY/UMBFY-Packages/issues
