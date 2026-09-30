# UMBFY Environment Manager

Foundation package for comparing, planning, approving, promoting, verifying, and rolling back Umbraco environments.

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

## ENV-00 capabilities

ENV-00 is foundation only:

- Local environment registry (stable identity, type, endpoint metadata)
- Snapshot and comparison domain models
- Package-owned persistence for environment metadata
- Management API for listing/registering local metadata
- Backoffice section foundation (Overview, Environments, Compare, Deployments, History, Settings)
- Deny-by-default remote mutation safety gate
- Local Hub package discovery registration (no Hub server required)

**ENV-00 does not perform environment promotion, synchronization, or remote environment mutation.**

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
      "Enabled": true
    }
  }
}
```

Do not store credentials, API keys, tokens, or connection secrets in Environment Manager configuration or persistence during ENV-00.

## Identity

| Concern | Value |
| --- | --- |
| NuGet / Package ID | `UMBFY.Umbraco.EnvironmentManager` |
| Display name | UMBFY Environment Manager |
| Alias prefix | `UMBFY.EnvironmentManager.` |
| App_Plugins | `/App_Plugins/UMBFY.EnvironmentManager/` |
| Options section | `UMBFY:EnvironmentManager` |

## Licensing

Environment Manager is prepared to use the shared UMBFY licensing system in a later packaging phase. ENV-00 does not require the customer portal, Hub server, or a live licensing server.

## Roadmap

| Phase | Focus |
| --- | --- |
| ENV-00 | Foundation (this package baseline) |
| ENV-01 | Registration, secure connectivity & health |
| ENV-02 | Snapshots |
| ENV-03 | Comparison |
| ENV-04 | Drift |
| ENV-05 | Dependencies |
| ENV-06 | Impact |
| ENV-07 | Planning |
| ENV-08 | Approval |
| ENV-09 | Promotion |
| ENV-10 | Verification |
| ENV-11 | Rollback |
| ENV-12 | Backoffice UX |
| ENV-13 | Hardening |
| ENV-14 | Packaging |
| ENV-15 | Production proof |

## Support / Feedback

https://github.com/UMBFY/UMBFY-Packages/issues
