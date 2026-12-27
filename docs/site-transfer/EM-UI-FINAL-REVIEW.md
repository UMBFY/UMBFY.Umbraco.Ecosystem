# EM-UI Final Review

## Delivery

| Item | Value |
|------|-------|
| Branch | `feature/environment-manager-ui-refinement` |
| Starting SHA (iteration) | `9b69e99` (post PR #243) |
| Recommendation | **CONDITIONAL PASS** — UI/API/tests complete on Umbraco 18 locally; Umbraco 17 live matrix and org CI billing remain external blockers |

## Before → after

| Surface | Before | After |
|---------|--------|-------|
| Overview envs | Compact name/status list | Rich cards for **all** envs with snapshot/drift/warnings/actions |
| Environments | Stacked ~10 buttons + white space | Table + mobile cards + Details modal + action menu |
| Activity | Two sparse panels | One unified table + details modal |
| Setup | Full-page checklist | Sidebar wizard modal (server-derived steps) |
| Licensing | Raw capability IDs + JSON field | Friendly features + activate modal |
| Icon | Identical to Hub | Distinct navy hex + nodes SVG/PNG set |

## Modals implemented

EnvironmentForm, EnvironmentDetails, ActivityDetails, SetupWizard, LicenseActivate, Settings (enhanced).

## Known limitations

- Activity feed is dashboard aggregate + recent deployments (not full audit history).
- Sync & Deploy step chrome remains navigational over the compare workspace (server still authoritative).
- Bootstrap remains a routable advanced page (contextual entry from Settings); not inlined into every empty-target flow.
- Umbraco 17 browser evidence not re-captured in this iteration.
- GitHub Actions may still fail to start if org billing/spending limits are unresolved.

## Release blockers

1. Org GitHub Actions billing (jobs may not start).
2. Dual-channel (17+18) live validation in CI when billing restored.
3. Human review of icon at Marketplace/NuGet sizes.
