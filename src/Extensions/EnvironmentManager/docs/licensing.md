# Licensing

Package: `UMBFY.Umbraco.EnvironmentManager`  
Policy version: `env-manager-entitlements-v1`

## Principles

1. **Free capabilities work without Hub.**
2. **Paid capabilities require a valid RS256 signed license** (or usable Hub-reported license with mapped edition).
3. **Hub unavailable never grants paid access.**
4. **Previously activated valid signed licenses work offline until expiry.**
5. **License credentials ≠ Environment API credentials.**
6. **Development hosts** (`localhost`, `*.localhost`, `*.local`, `*.test`) **need no licence** while the target is one too.
   Deploying, bootstrapping or recovering any other target needs a licence.
7. **Site counting uses logical environments**, not application nodes.

## Entitlement matrix

See [commercial editions](marketplace/commercial-editions.md) and `EnvironmentManagerEntitlementPolicy`.

### Capability keys

| Key | Edition floor |
| --- | --- |
| `EnvironmentManager.Dashboard` | Free |
| `EnvironmentManager.ConnectionDiagnostics` | Free |
| `EnvironmentManager.Snapshots` | Free |
| `EnvironmentManager.Compare` | Free |
| `EnvironmentManager.Drift.Basic` | Free |
| `Promotion.Plan.Create` | Professional |
| `Promotion.Execute` | Professional |
| `Bootstrap.Execute` | Professional |
| `Verification.Execute` | Professional |
| `Recovery.Execute` | Professional |
| `EnvironmentManager.MultiEnvironment` | Professional |
| `Approval.Advanced` | Professional |
| `Cluster.Advanced` | Professional |
| `Governance.Advanced` | Agency |
| `Enterprise.IntegrationHooks` | Enterprise |

## Activation

See [license activation](getting-started/license-activation.md).

## Offline & site counting

- [OFFLINE-POLICY.md](licensing/OFFLINE-POLICY.md)
- [SITE-COUNTING.md](licensing/SITE-COUNTING.md)

## Scope model

Entitlements gate **product capabilities**, not Umbraco backoffice section visibility alone. APIs and services evaluate `IUmbfyEntitlementService` before paid operations. Wrong product id, expired signature, or unknown edition → Free / deny paid.
