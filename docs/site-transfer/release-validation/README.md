# ENV-15 Release Validation

**Base SHA:** `4f6d51f3671380e8066dcd79b321eb216f9ec9d0` (PR #132 / ENV-14 merge)  
**Working branch:** `env-15/production-validation`  
**Package:** `UMBFY.Umbraco.EnvironmentManager` `1.0.0-rc.1`

## Purpose

Evidence-based production validation of Environment Manager against real disposable Umbraco installations. Merged ENV-00–ENV-14 code is necessary but not sufficient for GO.

## Inventory (initial)

| Area | State | Evidence |
| --- | --- | --- |
| ENV-00…13 live proofs | Automated via `Validate-EnvironmentManager-Live.ps1` | Dual SQLite hosts |
| ENV-14 licensing | Unit tests PASS; live proof added in ENV-15 | `proof/licensing` |
| Clean NuGet install | Script exists | `Validate-EnvironmentManager-CleanInstall.ps1` |
| Dual-host bootstrap **execute** | Gap → ENV-15 | `proof/bootstrap-execute` |
| True multi-process shared-DB cluster | Gap → ENV-15 | production validation script |
| Cloud hosting (Azure/AWS/GCP/…) | Architecture only | NOT CERTIFIED |
| Live 1000/5000 artifact scale | Unit engines only | Performance doc |
| Marketplace verification screenshot | Still missing from ENV-14 | Known limitation |
| uSync | Not a dependency | Independence tests + docs |

## How to run

```powershell
# Pack RC (if needed)
pwsh ./scripts/Pack-Extension.ps1 -Name EnvironmentManager

# Clean NuGet restore/build (U17+U18)
pwsh ./scripts/Validate-EnvironmentManager-CleanInstall.ps1 -UmbracoMajor Both

# Full disposable live proofs (ENV-02…15)
pwsh ./scripts/Validate-EnvironmentManager-Production.ps1 -Channel 18

# Optional: keep hosts for UI walkthrough
pwsh ./scripts/Validate-EnvironmentManager-Production.ps1 -Channel 18 -KeepHosts
```

## Documents

| File | Content |
| --- | --- |
| [installation.md](installation.md) | Clean NuGet installation |
| [bootstrap.md](bootstrap.md) | Fresh environment bootstrap |
| [usync-independence.md](usync-independence.md) | No uSync dependency |
| [promotion.md](promotion.md) | DEV→STAGING→PROD workflow |
| [verification.md](verification.md) | Independent verification |
| [recovery.md](recovery.md) | Rollback / recovery |
| [load-balancing.md](load-balancing.md) | Multi-node / fencing |
| [licensing.md](licensing.md) | Commercial entitlements |
| [security.md](security.md) | Negative security tests |
| [compatibility.md](compatibility.md) | Umbraco + hosting matrix |
| [performance.md](performance.md) | Measured timings |
| [mutation-coverage.md](mutation-coverage.md) | Artifact CUD matrix |
| [known-limitations.md](known-limitations.md) | Explicit non-goals / gaps |
| [release-decision.md](release-decision.md) | GO / CONDITIONAL / NO-GO |
