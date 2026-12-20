# Starter Kit V1 release gates: measured evidence

Evidence for the V1 release gates ([#268](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/268) security,
accessibility, SEO and performance; [#265](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues/265)
release-candidate audit). Every figure here was produced by a command recorded next to it, so it can be re-run
and disagreed with. A gate with no measurement says so; nothing is marked passed on inference.

## 1. Dependency security

**Gate:** no vulnerable package reaches a site because of this package.

### Method

```bash
# what a site actually has
UmbracoChannel=18 dotnet list src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj \
  package --vulnerable --include-transitive
UmbracoChannel=17 dotnet list src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj \
  package --vulnerable --include-transitive
```

```bash
# what the packed library declares, restored at the floor of its range
dotnet list src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/UMBFY.Umbraco.StarterKit.csproj \
  package --vulnerable --include-transitive
```

The floor matters because the package's range is `[17.0.0,19.0.0)` (ADR-0003) and the library restores the
lowest version that satisfies it, so this is the worst case a consumer can pin themselves to. To separate
Umbraco's graph from UMBFY's, the same audit was run on a bare consumer project that references **only** the
four `Umbraco.Cms.*` packages, at four versions.

### Result, measured 2026-12-20 on `feature/sk-theme-color-sets` @ `f2525e12`

| Graph | Vulnerable packages | Advisories |
| --- | --- | --- |
| Validation host, Umbraco 18.4.0 | **none** | 0 |
| Validation host, Umbraco 17.9.0 | **none** | 0 |
| Packed library at its range floor (Umbraco 17.0.0) | 7 | 32 |
| Bare consumer, Umbraco 17.0.0 | 5 | — |
| Bare consumer, Umbraco 17.5.0 | 3 | — |
| Bare consumer, Umbraco 17.9.0 | 1 | 1 |
| Bare consumer, Umbraco 18.4.0 | 1 | 1 |
| Bare consumer, Umbraco 18.4.0 + the `Microsoft.Bcl.Cryptography` pin | **none** | 0 |

**Nothing is attributable to this package.** It declares four dependencies, all `Umbraco.Cms.*`. Every advisory
arrives through Umbraco's own graph, traced from `obj/<channel>/project.assets.json`:

| Vulnerable package | Chain |
| --- | --- |
| `MailKit` 4.14.0 | `Umbraco.Cms.Infrastructure` → `MailKit` |
| `MimeKit` 4.14.0 | `Umbraco.Cms.Infrastructure` → `MailKit` → `MimeKit` |
| `System.Security.Cryptography.Pkcs` 8.0.1 | `MimeKit` → `Pkcs`, and `Crypto.Xml` → `Pkcs` |
| `System.Security.Cryptography.Xml` 8.0.0 | `Microsoft.AspNetCore.DataProtection` → `Crypto.Xml` |
| `MessagePack` 3.1.4 | `Umbraco.Cms.PublishedCache.HybridCache` → `MessagePack` |
| `Microsoft.Extensions.Identity.Core` 10.0.0 | `Umbraco.Cms.Core` → `Identity.Core` |
| `Microsoft.OpenApi` 2.3.0 | `Swashbuckle.AspNetCore.Swagger` → `Microsoft.OpenApi` |
| `Microsoft.Bcl.Cryptography` 10.0.2 | Umbraco 17.9.0 / 18.4.0, [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) |

### What this means for the release

- **Pass, with one documented host prerequisite.** A site on a current Umbraco patch needs
  `<PackageReference Include="Microsoft.Bcl.Cryptography" Version="10.0.16" />` of its own; with it, a bare
  consumer audits clean. This is in [README.md](./README.md#security-prerequisite-for-a-site-v1-issue-268) and
  the validation host already carries it.
- **No transitive pin is added to the packed package.** Pinning a transitive in a library forces that version on
  every consumer, including sites on a framework servicing level where the advisory does not apply. That is the
  host's decision, and ADR-0003 keeps the range wide deliberately.
- **The range floor stays 17.0.0, with a documented recommendation to run a current patch.** Raising the floor to
  17.9.0 would cut off sites the package otherwise supports; the measured table above is what a site owner needs
  to make that call. Raising it is an owner decision, not a defect.

## 2. Accessibility, SEO and performance

**Not yet measured.** These gates need a running host with a starter site imported, which is tracked separately;
no figure is recorded here until the commands that produced it are.
