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
| `src/Extensions/<Name>/UMBFY.Umbraco.<Name>` | Packages: **Hub**, **StarterKit**, **SiteTransfer**, **ContentGuard**, **Collaboration**, **MediaOrder** (RCL + Lit/TS `Client/`) |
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
7. **Git:** dedicated branch per change; Starter Kit work targets `feature/starter-kit`; ContentStudio/AI Content Automation follows its owner-approved integration branch policy in `AGENTS.md`; Inqivo V1 branches from and targets `feature/inqivo` (task branch names such as `feature/inqivo-inq-00-foundation`); other work targets `develop`.
   Only the owner promotes completed, validated Inqivo V1 from `feature/inqivo` to `develop` via PR. Synchronize `develop` into `feature/inqivo` via reviewed PRs as needed.
   Never commit directly to `main`, `develop` or the Inqivo integration branch; never force-push or amend pushed commits, never change git config.
8. **PRs:** draft, reviewer `harikrishna43`, body = Summary / Package impact / Validation / Dependency boundaries.
   **Never** merge, auto-merge, tag, publish to NuGet, or deploy; those are the owner's actions.
9. **No AI model names** in commits, PR text, code or docs.
10. If a change contradicts an ADR, add a superseding ADR in the same PR.

## Commands (Linux/macOS; `scripts/*.ps1` are the Windows equivalents)

```bash
scripts/verify.sh                 # THE check before commit/PR: what changed → tests on Umbraco 18 + 17, architecture, hygiene
scripts/verify.sh --plan          # show what it would run;  --all  every area;  --quick  hygiene + Umbraco 18 only
                                  # --sdk-override  when global.json's SDK isn't installed (restored afterwards)

npm ci && npm run build:<package>            # e.g. build:starter-kit, build:hub
npm run lint && npm run check && npm test

dotnet test src/Extensions/<Name>/tests/UMBFY.Umbraco.<Name>.Tests                       # Umbraco 18
dotnet test src/Extensions/<Name>/tests/UMBFY.Umbraco.<Name>.Tests -p:UmbracoChannel=17  # Umbraco 17
dotnet test tests/UMBFY.Umbraco.Architecture.Tests
dotnet run --project src/Platform/UMBFY.Umbraco.Web                                      # validation host

# regenerate generated files (never hand-edit them)
UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter "VariantCatalog|PortalCapabilityCatalog"
```

`verify.sh` restores build noise it creates (regenerated schema JSON, unrelated lock files). A PreToolUse hook
(`scripts/guard-commit.sh`) blocks commits containing secrets, private keys, `deploy/docker` secrets, regenerated
schema JSON, build-generated views or model ids. Reviews apply [REVIEW.md](REVIEW.md).

## Skills (load the one that matches the task)

| Skill | Use for |
| --- | --- |
| `umbfy-architecture` | Where code belongs, cross-project changes |
| `pkg-hub`, `pkg-shared`, `pkg-starterkit`, `pkg-site-transfer`, `pkg-content-guard`, `pkg-collaboration`, `pkg-media-order` | Working inside that package: structure, invariants, tests |
| `pkg-content-studio` | ContentStudio schema inventory, scoring, proposals, Block Grid and backoffice implementation |\n| `content-studio-qa` | ContentStudio security, schema, UX and dual-channel QA |\n| `content-studio-delivery` | Ready-issue selection, bounded agent implementation and draft-PR handoff |\n| `new-package` | Starting a new package/product to the same standard |
| `umbfy-review` | Reviewing any change or PR against `REVIEW.md` |
| `starterkit-component` | Adding a Block Grid component or aligning one with the others (full checklist) |
| `starterkit-schema` | Any Starter Kit document/element/data type or composition change; upgrade safety |
| `umbfy-licensing` | Paid features, plans, licence keys, signing, host rules, Hub licence sync |
| `ecosystem-platform` | API/Portal/Admin work, EF migrations for both providers, payments, outbox |
| `validate-change` | Proving a change works: tests on both channels, generated files, real-host checks |
| `steward` | Commits, branches, PRs, reviews, CI handling |
| `docker-deploy` | Production Docker stack changes |

## Docs to read first

- [docs/architecture/ARCHITECTURE.md](docs/architecture/ARCHITECTURE.md) and [ADR index](docs/architecture/adr/README.md)
- [docs/ecosystem/OVERVIEW.md](docs/ecosystem/OVERVIEW.md), [docs/development/DEVELOPMENT.md](docs/development/DEVELOPMENT.md),
  [docs/development/ORG-STANDARDS.md](docs/development/ORG-STANDARDS.md) (how this whole system works and how to reuse it)
- Starter Kit: [README](docs/packages/StarterKit/README.md), [SITE-BUILDER](docs/packages/StarterKit/SITE-BUILDER.md),
  [LICENSING](docs/packages/StarterKit/LICENSING.md), [STARTER-SITES](docs/packages/StarterKit/STARTER-SITES.md),
  [THEME-DESIGNER](docs/packages/StarterKit/THEME-DESIGNER.md); one doc per component family.
- Each package's `README.md` and `CHANGELOG.md` (what shipped when).

- ContentStudio (proposed independent package): [architecture and delivery plan](docs/packages/ContentStudio/README.md); M0 package foundation in `src/Extensions/ContentStudio` (status dashboard only); ADR-0018 is still Proposed.\n\n## Current state (verify before relying on it; update when it changes)

- Starter Kit is at `1.0.0-rc.6` on develop (the last V1 release candidate, release PR prepared 2027-01-02; rc.1 to rc.5 are on nuget.org as pre-releases, rc.5 since 2026-12-30). rc.6 adds the Hero Slider, Card Background, the showcase's every-option pages, Design & Motion options acting on every component and Section style precedence (ADR-0034); next is 1.0.0. rc.3 to rc.6 require Hub 1.1.1, which shows the login images under `dotnet run`. Shared 1.2.0 and Hub 1.1.0 on nuget.org since 2026-12-28, Hub 1.1.1 since 2026-12-29; develop's Hub project is 1.2.0, unreleased, so pack the Starter Kit with `scripts/Pack-Extension.ps1`, which writes Hub `[1.1.1,2.0.0)`), integration branch `feature/starter-kit`. V1 checklist: `docs/packages/StarterKit/README.md#v1-release-checklist`.
- Hub is a dependency of every package (`[1.0.0,2.0.0)`; Starter Kit `[1.1.1,2.0.0)`, ContentStudio `[1.1.0,2.0.0)`); Shared `[1.1.0,2.0.0)`. Both are on nuget.org as of 2026-12-24
  (Shared 1.1.0 and Hub 1.0.0, published by `release-package.yml` with Trusted Publishing; the repository is public).
- **Actions runs that end in the same second with no job created are a workflow parse error, not a
  billing block.** `runner.*` is not available in job-level `env:` — GitHub rejects the whole file with
  "Unrecognized named-value: 'runner'". Put `DOTNET_INSTALL_DIR` on the `setup-dotnet` step instead.
  Fixed everywhere as of 2026-12-21: all twelve occurrences sit on the `setup-dotnet` step, and both
  `CI` and `Starter Kit QA` create jobs. If a run ever ends in the same second again, check with
  `gh api repos/UMBFY/UMBFY.Umbraco.Ecosystem/actions/workflows/<file>/dispatches -f ref=<branch>`, which
  returns the parse error rather than failing silently. Verified 2026-11-26: a corrected workflow ran a
  real job on the `MADNATX` self-hosted runner.
- **CI runs on GitHub-hosted runners as of 2026-12-24.** `ci`, CMS validation and Starter Kit QA run on
  `ubuntu-latest` (windows-latest had no Redis for `ci` and was 5x slower on CMS validation); the
  Site Transfer jobs and manual workflows on `windows-latest`. `scripts/ci` is cross-platform. Only
  `deploy-ecosystem.yml` and the two runner-diagnostic workflows still use the self-hosted machine. See
  `docs/ci/README.md`.
- Fixed 2026-12-21: on fresh installs Content Guard's Publish Guard cancelled the starter Home publish
  (IndexUnhealthy) because the dependency index had never been built yet. Publish Guard now initialises the index
  and waits (`PublishGuard:IndexInitializationWaitSeconds`, default 60, 0 to disable) before deciding. An index
  error or a rebuild that does not finish still refuses the publish. Not yet confirmed on a clean host.
- Instagram connections, tokens and snapshots are in the site database (key/value) as of 2026-12-21; multi-server
  hosting additionally needs a shared DataProtection key ring. `UMBFY:StarterKit:Instagram:Storage: FileSystem`
  keeps the old per-server files. Not yet confirmed on a real farm.
