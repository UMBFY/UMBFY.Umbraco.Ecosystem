# EM-UI-05 — Validation

## Frontend (Client)

```bash
cd src/Extensions/SiteTransfer/UMBFY.Umbraco.SiteTransfer/Client
npm ci
npm run lint
npm run check
npm test
npm run build
```

Record results in EM-UI-06.

## Backend

Targeted Site Transfer tests recommended:

```bash
dotnet test src/Extensions/SiteTransfer/tests/UMBFY.Umbraco.SiteTransfer.Tests/UMBFY.Umbraco.SiteTransfer.Tests.csproj -c Release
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
