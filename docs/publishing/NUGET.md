# NuGet

Each extension packs independently. There is no ecosystem metapackage.

## Pack locally

```powershell
.\scripts\Pack-Extension.ps1 -Name MediaOrder
.\scripts\Pack-Extension.ps1 -Name MediaOrder -Version 0.1.0
```

Output:

```text
artifacts/packages/<Extension>/UMBFY.Umbraco.<Extension>.<version>.nupkg
```

The script builds the Vite client, builds Release, runs the extension unit tests, packs, and prints the package path.

Validate:

```powershell
.\scripts\Validate-Package.ps1 -Name MediaOrder
```

Manual equivalent:

```powershell
dotnet pack src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/UMBFY.Umbraco.MediaOrder.csproj -c Release -p:Version=0.1.0
```

## Publish to nuget.org

### CI (preferred) — Trusted Publishing (no long-lived API key)

Push a package-scoped tag from `main`:

```text
MediaOrder/v0.1.0
```

Workflow: `.github/workflows/release-package.yml`  
Guide: [RELEASING.md](RELEASING.md)

CI uses **NuGet Trusted Publishing**:

1. Job requests a GitHub OIDC token (`permissions.id-token: write`).
2. `NuGet/login@v1` exchanges it for a **temporary** nuget.org API key (~1 hour, single use).
3. `dotnet nuget push` uses that short-lived key.

**Required once on nuget.org** (organization owner):

| Field | Value |
| --- | --- |
| Policy owner | Your nuget.org **organization** (recommended) |
| Repository owner | `UMBFY` |
| Repository | `UMBFY.Umbraco.Ecosystem` |
| Workflow file | `release-package.yml` |
| Environment | *(empty unless you add one in GitHub Actions)* |

Workflow login user defaults to **`krishparmar`** (nuget.org profile username — not an API key), configured once as `NUGET_ORG_USERNAME` in `.github/workflows/release-package.yml` and overridable via repository variable `NUGET_USERNAME`. No `NUGET_API_KEY` or `NUGET_USER` secret is required for CI.

When creating the Trusted Publishing policy, set **policy owner** to your nuget.org **organization** if packages should be org-owned; you can still create the policy while signed in as `krishparmar`.

Docs: [Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)

### Local (optional)

Local machines cannot use GitHub OIDC. Use a short-lived personal API key only for manual publishes:

```powershell
$env:NUGET_API_KEY = '<your-key>'
.\scripts\Publish-Extension.ps1 -Name MediaOrder -Version 0.1.0
```

## Package contract

- Authors (all packages): `krishparmar`, `UMBFY` — set once in `Directory.Build.props`.
- Consumers install the nupkg into Umbraco 17 or 18 sites and do **not** need Node.js.
- Nuspec dependencies are `[17.0.0,19.0.0)` for `Umbraco.Cms.Core`, `Umbraco.Cms.Web.Common`, and `Umbraco.Cms.Infrastructure`.
- Marketplace listings use `VersionDependencyMode: SemVer` so that range is honoured.
- Consumer package README on nuget.org is packed from `src/Extensions/<Name>/README.md`, synced from the public [UMBFY-Packages/packages](https://github.com/UMBFY/UMBFY-Packages/tree/main/packages) sources (**Support / Feedback** → [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues); docs → docs.umbfy.com). Marketplace uses `IssueTrackerUrl` + `DocumentationUrl` in `umbraco-marketplace.json`. See [SUPPORT.md](SUPPORT.md).
