# CLAUDE.md: working in UMBFY.Umbraco.Ecosystem

Context for AI assistants (and a quick start for people). Loaded automatically at the start of a session. Details
live in the skills (`.claude/skills/`) and the ADRs (`docs/architecture/adr/`); this file is the index and the rules.

## What this is

The monorepo for **UMBFY**: a set of Umbraco 17/18 packages published independently to NuGet and the Umbraco
Marketplace, plus the commercial platform (API, customer Portal, operator Admin) that sells and licenses them. The
goal is fast, repeatable delivery of production-ready Umbraco sites for an agency + SaaS business.

- **Owner:** GitHub `harikrishna43` (owner of the UMBFY org). Default reviewer on every PR and the person who decides
  merges, releases, deployments and org settings. Commits are authored as
  `harikrishna43 <parmar.harikrishna43@gmail.com>`.
- **Audience assumption:** the owner is a senior Umbraco/.NET architect. Skip basics; give architecture-level,
  production-grade answers.

## Map

| Path | What |
| --- | --- |
| `src/Extensions/<Name>/UMBFY.Umbraco.<Name>` | Packages: **Hub**, **StarterKit**, **EnvironmentManager**, **ContentGuard**, **Collaboration**, **MediaOrder** (RCL + Lit/TS `Client/`) |
| `src/Shared/UMBFY.Umbraco.Shared` | Contracts every package uses (registry, licensing, config, diagnostics, feedback) |
| `src/Platform/UMBFY.Umbraco.Web` / `.Core` | Validation host (Umbraco 18 default, 17 via `-p:UmbracoChannel=17`) / host-only logic |
| `src/Ecosystem/UMBFY.Ecosystem.*` | Commercial platform: Domain, Application, Infrastructure, Api, Portal, Admin |
| `deploy/docker` | Hardened production Docker stack for a site |
| `tests/` | Architecture boundaries, platform tests, integration; package tests live in `src/Extensions/<Name>/tests` |
| `docs/` | Architecture, ADRs, package docs (`docs/packages/StarterKit/*` is the deepest), runbooks, publishing |

## Rules that always apply

1. **Boundaries** (ADR-0002): packages never reference Web, Core or each other; package code uses Shared contracts,
   never Hub types; the platform never references Umbraco packages. Architecture tests enforce it.
2. **Both Umbraco channels** (ADR-0003): public packages compile against Umbraco 17 APIs, range `[17.0.0,19.0.0)`;
   test every change on 18 (default) and 17 (`-p:UmbracoChannel=17`).
3. **Starter Kit schema is additive** (ADR-0011): fixed GUID keys, `EnsureMissingPropertiesAsync`,
   `RepointPropertyAsync`; nothing deleted on upgrade; schema steps re-run only when the stamp (schema constants +
   package `<Version>`) changes.
4. **Render paths never call third parties** (ADR-0015); background sync + local snapshots.
5. **Licences** (ADR-0009/0010): RS256, verified offline; feature keys append-only; signing key in Azure Key Vault;
   test keys never trusted in Production.
6. **No secrets in git:** no private keys/PEMs, connection strings, `deploy/docker/.env`, `deploy/docker/secrets/`.
   QA credentials come from the environment and are never printed.
7. **Git:** dedicated branch per change; Starter Kit work targets `feature/starter-kit`, everything else `develop`.
   Never commit to `main`/`develop`, never force-push or amend pushed commits, never change git config.
8. **PRs:** draft, reviewer `harikrishna43`, body = Summary / Package impact / Validation / Dependency boundaries.
   **Never** merge, auto-merge, tag, publish to NuGet, or deploy; those are the owner's actions.
9. **No AI model names** in commits, PR text, code or docs.
10. If a change contradicts an ADR, add a superseding ADR in the same PR.

## Commands (Linux/macOS; `scripts/*.ps1` are the Windows equivalents)

```bash
npm ci && npm run build:<package>            # e.g. build:starter-kit, build:hub
npm run lint && npm run check && npm test

dotnet test src/Extensions/<Name>/tests/UMBFY.Umbraco.<Name>.Tests                       # Umbraco 18
dotnet test src/Extensions/<Name>/tests/UMBFY.Umbraco.<Name>.Tests -p:UmbracoChannel=17  # Umbraco 17
dotnet test tests/UMBFY.Umbraco.Architecture.Tests
dotnet run --project src/Platform/UMBFY.Umbraco.Web                                      # validation host

# regenerate generated files (never hand-edit them)
UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter "VariantCatalog|PortalCapabilityCatalog"
```

Before committing, revert noise: `global.json` (if overridden for a local SDK), regenerated
`tests/UMBFY.Umbraco.Architecture.Tests/*schema*.json`, build-generated `Views/Components/*`, unrelated lock files.

## Skills (load the one that matches the task)

| Skill | Use for |
| --- | --- |
| `umbfy-architecture` | Where code belongs, cross-project changes, new packages |
| `starterkit-component` | Adding a Block Grid component or aligning one with the others (full checklist) |
| `starterkit-schema` | Any Starter Kit document/element/data type or composition change; upgrade safety |
| `umbfy-licensing` | Paid features, plans, licence keys, signing, host rules, Hub licence sync |
| `ecosystem-platform` | API/Portal/Admin work, EF migrations for both providers, payments, outbox |
| `validate-change` | Proving a change works: tests on both channels, generated files, real-host checks |
| `steward` | Commits, branches, PRs, reviews, CI handling |
| `docker-deploy` | Production Docker stack changes |

## Docs to read first

- [docs/architecture/ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md) and [ADR index](docs/architecture/adr/README.md)
- [docs/ecosystem/OVERVIEW.md](docs/ecosystem/OVERVIEW.md), [docs/development/DEVELOPMENT.md](docs/development/DEVELOPMENT.md)
- Starter Kit: [README](docs/packages/StarterKit/README.md), [SITE-BUILDER](docs/packages/StarterKit/SITE-BUILDER.md),
  [LICENSING](docs/packages/StarterKit/LICENSING.md), [STARTER-SITES](docs/packages/StarterKit/STARTER-SITES.md),
  [THEME-DESIGNER](docs/packages/StarterKit/THEME-DESIGNER.md); one doc per component family.
- Each package's `README.md` and `CHANGELOG.md` (what shipped when).

## Current state (verify before relying on it; update when it changes)

- Starter Kit is at `0.100.0` (Instagram Feed), not yet published to nuget.org; integration branch `feature/starter-kit`.
- Hub `1.0.0` is a dependency of every package; Shared `[1.1.0,2.0.0)`.
- GitHub Actions for the org has been billing-blocked (jobs fail in ~2 s with `runner_id: 0`). Local validation is
  the evidence; say so once on the PR (see `steward`).
- Known open issue: on fresh installs, Content Guard's Publish Guard can cancel the starter Home publish
  (IndexUnhealthy).
- Instagram snapshot storage is per server (file system); multi-server hosting needs shared storage.
