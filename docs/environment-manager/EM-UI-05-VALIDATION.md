# EM-UI-05 — Validation

## Frontend (Client)

```bash
cd src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Client
npm ci
npm run lint
npm run check
npm test
npm run build
```

Record results in EM-UI-06.

## Backend

Targeted Environment Manager tests recommended:

```bash
dotnet test src/Extensions/EnvironmentManager/tests/UMBFY.Umbraco.EnvironmentManager.Tests/UMBFY.Umbraco.EnvironmentManager.Tests.csproj -c Release
```

No intentional execution-engine changes in this branch.

## Browser

Disposable Umbraco 17/18 hosts via `scripts/Run-ValidationHost.ps1`.

Checklist:

- [ ] Section visible after ACL grant  
- [ ] Exactly four primary tabs + settings gear  
- [ ] Overview metrics from API  
- [ ] Add Environment modal  
- [ ] Sync & Deploy loads compare workflow  
- [ ] Legacy `/view/compare` redirects to sync-deploy  
- [ ] Activity lists deployments  
- [ ] Light / dark theme  
- [ ] 375 / 768 / 1440 / 1920 viewports  

Evidence directory (local, not committed): `/opt/cursor/artifacts/em-ui-refinement/`
