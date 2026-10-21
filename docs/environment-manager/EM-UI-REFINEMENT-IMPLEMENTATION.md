# EM-UI Refinement Implementation

**Branch:** `feature/environment-manager-ui-refinement`  
**Base:** `develop` (includes merged PR #243)

## Summary

Operational refinement of Environment Manager UI on the existing four-destination navigation:

1. **Overview** — full environment cards (all configured envs) with snapshot/drift/readiness + setup wizard modal entry.
2. **Environments** — compact desktop table + mobile cards; actions via Details modal + action menu.
3. **Activity** — unified history table + deployment details modal.
4. **Setup / Licensing** — guided setup wizard modal; friendly licensing + protected activate modal.
5. **Icon** — new UMBFY-branded SVG + multi-size PNGs (distinct from Hub).
6. **Defects** — Local trusted display status on Environments API; baseline guidance; bootstrap same-source UX; free-license note on Sync & Deploy.

## Backend changes

| Change | Files |
|--------|-------|
| Shared display helper for Local+None auth | `Domain/Connection/ConnectionDisplayStatus.cs` |
| Environments API uses display status | `Api/EnvironmentMapper.cs` |
| Dashboard items enriched (snapshot/drift/warnings) | `DashboardEnvironmentItem`, `EnvironmentDashboardService`, `DashboardMapper`, response models |

## Frontend changes

| Area | Key files |
|------|-----------|
| Overview cards | `components/overview.element.ts` |
| Environments table | `components/environments.element.ts` |
| Activity unify | `components/activity.element.ts` |
| Licensing UX | `components/licensing.element.ts` |
| Modals | `modals/environment-details.*`, `activity-details.*`, `setup-wizard.*`, `license-activate.*` |
| Capability labels | `ui/capability-labels.ts` |
| Manifests | `manifests.ts` |

## Icon assets

- SVG: `assets/icons/environment-manager-icon.svg`, `environment-manager-icon-sm.svg`
- PNG sizes: 16, 24, 32, 48, 128, 256, 512 under `assets/icons/` and `Client/public/assets/icons/`
- Package: `icon.png` (NuGet `PackageIcon`)
- Runtime: `/App_Plugins/UMBFY.EnvironmentManager/assets/environment-manager-icon.png`

## Tests

```bash
cd src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Client
npm ci && npm run lint && npm run check && npm test && npm run build

dotnet test src/Extensions/EnvironmentManager/tests/UMBFY.Umbraco.EnvironmentManager.Tests/UMBFY.Umbraco.EnvironmentManager.Tests.csproj \
  -c Debug --property UmbracoChannel=18 \
  --filter "FullyQualifiedName~DashboardAggregation|FullyQualifiedName~ConnectionDisplayStatus"
```
