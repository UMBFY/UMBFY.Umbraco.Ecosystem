# Starter Kit CleanHost tests

CMS installation validation for SK-00.1 lives in PowerShell scripts (real Umbraco boot), not in-process xUnit hosts:

| Script | Purpose |
| --- | --- |
| `scripts/Initialize-StarterKitTestDb.ps1` | Allocate an isolated run directory + SQLite path |
| `scripts/Run-StarterKitCleanHost.ps1` | Materialize and run a vanilla or installed clean host |
| `scripts/Validate-StarterKitCmsInstall.ps1` | Full U17/U18 vanilla + NuGet CMS validation |
| `scripts/Validate-StarterKit-CleanInstall.ps1` | Lightweight NuGet smoke (DI + static web assets) |

Hosts are generated **outside** the monorepo so `Directory.Build.props` / CPM do not leak into consumers. Databases and reports are written under `artifacts/starter-kit/` (gitignored).

Do not add solution projects here unless a future phase needs compile-time fixtures.
