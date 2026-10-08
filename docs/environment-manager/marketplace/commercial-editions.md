# Commercial editions

UMBFY Environment Manager ships a capability-based entitlement matrix (`EnvironmentManagerEntitlementPolicy`, policy version `env-manager-entitlements-v1`). Editions are a proposed commercial structure, not an approved Marketplace pricing contract.

## Matrix

| Capability | Free | Professional | Agency | Enterprise |
| --- | --- | --- | --- | --- |
| Dashboard | ✓ | ✓ | ✓ | ✓ |
| Connection diagnostics | ✓ | ✓ | ✓ | ✓ |
| Snapshots | ✓ | ✓ | ✓ | ✓ |
| Compare | ✓ | ✓ | ✓ | ✓ |
| Drift (basic) | ✓ | ✓ | ✓ | ✓ |
| Promotion plan | | ✓ | ✓ | ✓ |
| Promotion execute | | ✓ | ✓ | ✓ |
| Bootstrap execute | | ✓ | ✓ | ✓ |
| Verification | | ✓ | ✓ | ✓ |
| Recovery execute | | ✓ | ✓ | ✓ |
| Multi-environment | | ✓ | ✓ | ✓ |
| Cluster advanced | | ✓ | ✓ | ✓ |
| Approval advanced | | ✓ | ✓ | ✓ |
| Governance advanced | | | ✓ | ✓ |
| Enterprise integration hooks | | | | ✓ |

## Enforcement rules

1. Free capabilities work when the package is installed — **Hub is not required**.
2. Paid capabilities require a valid **RS256 signed license** (or a usable Hub-reported license mapped to an edition).
3. Hub unavailable / unlicensed → **deny paid**; never invent entitlements.
4. Unknown edition names normalize to Free.
5. License credentials are separate from Environment API credentials.

## Marketplace license types

Umbraco Marketplace `LicenseTypes` lists `Free`, `Purchase`, and `Subscription`. Product editions (Free / Professional / Agency / Enterprise) map onto those commercial channels; see the package README and licensing docs for the capability matrix.
