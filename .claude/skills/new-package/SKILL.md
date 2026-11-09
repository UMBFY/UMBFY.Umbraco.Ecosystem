---
name: new-package
description: Create a new UMBFY Umbraco package (extension) in this monorepo end to end, to the same standard as the existing ones: scaffold, Hub/Shared integration, licensing hook-up, tests on both Umbraco channels, docs, marketplace metadata, AI context (package skill, ADR if needed) and verification. Use when asked to start a new package/product/extension.
---

# New UMBFY package

Decide first (write the answers into the PR description):

- **Name** (`<Name>`, PascalCase folder) and NuGet id `UMBFY.Umbraco.<Name>`; Marketplace title.
- **Free vs paid capabilities** and their feature keys (if paid: `umbfy-licensing`).
- **Data**: package migrations? (keep idempotent, run once, ADR-0011 style keys if it installs schema).
- **Runtime shape**: backoffice only, front end, background work (multi-node rules), external calls (ADR-0015).
- Does any of it belong in Shared (needed by 2+ packages)? Default: no.

## 1. Scaffold

```powershell
./scripts/New-Extension.ps1 -Name <Name>     # RCL + Lit/Vite client + xUnit tests + README/CHANGELOG/marketplace + sln + Web reference
```

The scaffold does **not** add the following; add them by mirroring Media Order (the smallest complete package,
`src/Extensions/MediaOrder`):

- [ ] `PackageReference` to `UMBFY.Umbraco.Shared` `[1.1.0,2.0.0)` and `UMBFY.Umbraco.Hub` `[1.0.0,2.0.0)` (Hub as a
      NuGet dependency only; no Hub types in code). Umbraco references with `[17.0.0,19.0.0)`.
- [ ] `HubRegistration/<Name>UmbfyPackage.cs` implementing `IUmbfyPackage`; `HubConfiguration/` provider
      (`IUmbfyPackageConfigurationProvider`) if it has settings; `HubDiagnostics/` provider.
- [ ] A stand-in licence context implementing `IUmbfyFallbackLicenseContext` if any capability is paid.
- [ ] Config section `UMBFY:<Name>` with options validation; static assets under `/App_Plugins/UMBFY.<Name>/`.
- [ ] Test projects: `UMBFY.Umbraco.<Name>.Umbraco17.Tests` (copy Media Order's) and, for larger packages,
      `UMBFY.Umbraco.<Name>.ArchitectureTests`.
- [ ] Root `package.json` script `build:<kebab-name>` for the client workspace.
- [ ] `umbraco-marketplace.json`: `IssueTrackerUrl` → `https://github.com/UMBFY/UMBFY-Packages/issues`, `DocumentationUrl` → docs.umbfy.com.

## 2. Wire into the organisation

- [ ] `docs/packages/README.md`, `docs/README.md`, `docs/ecosystem/OVERVIEW.md` package tables.
- [ ] `.claude/skills/pkg-<kebab-name>/SKILL.md`: purpose, structure, invariants, tests (copy the shape of `pkg-media-order`).
- [ ] Add the skill to the table in `CLAUDE.md`.
- [ ] An ADR if the package introduces a new architectural decision (new storage, new external dependency, new
      cross-package contract); otherwise none.
- [ ] Platform catalogue: if sold through the portal, add the product/plans and feature keys (`ecosystem-platform`).
- [ ] Release workflow needs nothing new: tags `<Name>/vX.Y.Z` are picked up by `release-package.yml`.

`scripts/verify.sh` discovers the package from `src/Extensions/<Name>` automatically; no script change is needed.

## 3. Prove it

```bash
scripts/verify.sh --all                     # or --base <base>; both channels, architecture tests, hygiene
```

Then boot the validation host, confirm the package appears in the UMBFY section (Hub registry), its backoffice UI
loads, and (for paid features) gating works on a non-dev host name. Pack and validate:
`scripts/Pack-Extension.ps1 -Name <Name>` and `scripts/Validate-Package.ps1 -Name <Name>`.

Open the PR per `steward`, reviewed per `umbfy-review`.
