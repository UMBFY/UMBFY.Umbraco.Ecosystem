# EM-UI Modal Reference

All modals use `@umbraco-cms/backoffice/modal` (`UmbModalToken` + `umbOpenModal`).

| Alias | Type/size | Purpose | Entry points |
|-------|-----------|---------|--------------|
| `UMBFY.SiteTransfer.Modal.EnvironmentForm` | sidebar / medium | Create/edit environment + connection test | Overview Add, Environments Add/Edit |
| `UMBFY.SiteTransfer.Modal.EnvironmentDetails` | sidebar / large | Overview / connection / snapshots / drift / diagnostics | Environments Details, Overview Details |
| `UMBFY.SiteTransfer.Modal.ActivityDetails` | sidebar / large | Deployment timeline/progress (API fields only) | Activity Details |
| `UMBFY.SiteTransfer.Modal.SetupWizard` | sidebar / large | Guided setup with server-derived completion | Overview setup, Settings gear modal |
| `UMBFY.SiteTransfer.Modal.LicenseActivate` | sidebar / medium | Paste signed license envelope | Licensing Activate |
| `UMBFY.SiteTransfer.Modal.Settings` | sidebar / large | Help + links + open setup wizard | Section gear, Overview settings |

## Accessibility expectations

- Focus trapped by Umbraco modal host
- Escape / Cancel rejects without save
- Primary actions disabled while busy
- Server errors surfaced in-dialog
- Long-running capture/deploy continues after dialog close
