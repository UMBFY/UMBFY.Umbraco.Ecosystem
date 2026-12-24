# UMBFY.Umbraco.Ecosystem

One repository for development and ecosystem validation; independently installable NuGet and Umbraco Marketplace packages for distribution.

This monorepo contains:

- `UMBFY.Umbraco.Web` — the real Umbraco validation host (18 by default; `-p:UmbracoChannel=17` for 17)
- `UMBFY.Umbraco.Core` — host-only business logic
- `UMBFY.Umbraco.Shared` — small shared .NET helpers
- `@umbfy/umbraco-shared-backoffice` — small shared Lit/TypeScript helpers
- Independently packable extensions under `src/Extensions`

There is no ecosystem NuGet package. Each extension publishes on its own.

## Source availability and licensing

This public repository is **mixed-licence, not entirely open source**. Public visibility
is for transparency and collaboration; it is not permission to reuse all UMBFY source code.

| Material | Licence |
| --- | --- |
| Shared, Hub, Collaboration, Media Order, Property Rules | [MIT](LICENSE) — as scoped in the root licence |
| Starter Kit, Content Guard, Environment Manager | [UMBFY commercial licence](LICENSE-COMMERCIAL.txt) — permitted development/basic use and licensed premium features |
| Other UMBFY-owned material (including the platform, internal tooling and unclassified packages) | Rights reserved, unless expressly licensed otherwise |

See [LICENSE](LICENSE) for the precise scope, GitHub public-repository rights, third-party
licences and preservation of earlier licence grants. The commercial licence remains
subject to legal review. Contact [UMBFY](https://umbfy.com) for licensing enquiries.

The development quick start below is for UMBFY maintainers or otherwise authorized use;
it does not itself grant permission to run or distribute proprietary repository material.

## Requirements

- .NET SDK 10 (see `global.json`)
- Node.js 22+
- PowerShell 7+

## Quick start

```powershell
npm ci
npm run build
dotnet restore
dotnet build UMBFY.Umbraco.Ecosystem.sln -c Release
dotnet test UMBFY.Umbraco.Ecosystem.sln -c Release
.\scripts\Run-ValidationHost.ps1
.\scripts\Run-ValidationHost.ps1 -Channel 17
```

Unattended install credentials belong in .NET user secrets, not in source:

```powershell
dotnet user-secrets set "Umbraco:CMS:Unattended:InstallUnattended" "true" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserName" "Administrator" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserEmail" "admin@local.test" --project src/Platform/UMBFY.Umbraco.Web
dotnet user-secrets set "Umbraco:CMS:Unattended:UnattendedUserPassword" "<local-only-password>" --project src/Platform/UMBFY.Umbraco.Web
```

## Packages

| Package | Marketplace title | Path | Docs |
| --- | --- | --- | --- |
| `UMBFY.Umbraco.Hub` | UMBFY Hub for Umbraco | `src/Extensions/Hub` | [package README](src/Extensions/Hub/README.md) |
| `UMBFY.Umbraco.MediaOrder` | Media Order for Umbraco | `src/Extensions/MediaOrder` | [docs/packages/MediaOrder](docs/packages/MediaOrder/README.md) |
| `UMBFY.Umbraco.Collaboration` | UMBFY Collaboration for Umbraco | `src/Extensions/Collaboration` | [package README](src/Extensions/Collaboration/README.md) |
| `UMBFY.Umbraco.ContentGuard` | UMBFY Content Guard | `src/Extensions/ContentGuard` | [package README](src/Extensions/ContentGuard/README.md) |
| `UMBFY.Umbraco.EnvironmentManager` | UMBFY Environment Manager | `src/Extensions/EnvironmentManager` | [package README](src/Extensions/EnvironmentManager/README.md) |
| `UMBFY.Umbraco.StarterKit` | UMBFY Starter Kit for Umbraco | `src/Extensions/StarterKit` | [docs/packages/StarterKit](docs/packages/StarterKit/README.md) |

Package index and install guidance: [docs/packages/README.md](docs/packages/README.md).

```powershell
.\scripts\Pack-Extension.ps1 -Name MediaOrder
.\scripts\Validate-Package.ps1 -Name MediaOrder
```

### Issues / bugs / suggestions

Product feedback for published packages (NuGet + Marketplace):

**https://github.com/UMBFY/UMBFY-Packages/issues**

This monorepo is for development and validation. See [docs/publishing/SUPPORT.md](docs/publishing/SUPPORT.md).

Do not publish from feature branches. Public NuGet publishing originates from `main` via package-scoped tags:

```text
MediaOrder/v0.1.0
```

See [docs/publishing/RELEASING.md](docs/publishing/RELEASING.md).

## Layout

```text
src/Platform     Validation host and host-only logic
src/Shared       Shared .NET and backoffice helpers
src/Extensions   Independently packable Umbraco packages
docs             UMBFY Ecosystem / Enterprise documentation
tests            Architecture, integration, and host tests
scripts          Ecosystem build, test, pack, and scaffold tools
```

Start with [docs/README.md](docs/README.md). Also see `docs/architecture/ARCHITECTURE.md` and `CONTRIBUTING.md`.
