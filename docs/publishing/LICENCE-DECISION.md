# The licence decision, before the first publication

**Status:** DECIDED 2026-12-21 — **option C**, at the owner's direction, and applied. What follows is kept as the
reasoning, with the outcome recorded at the end.

This was written as a release gate before first publication. Distribution through NuGet is not the
only way a licence grant can arise: source previously made available under MIT (including Git history,
forks, archives and other distribution channels) may already carry valid permissions. A later licence
change does not cancel those permissions. Review earlier source versions, releases, contributions and
distribution terms before asserting rights in previously licensed material.

## What the code did before the 2026-12-21 decision

Every UMBFY package declares `MIT`, from `Directory.Build.props`, and the repository root carries the MIT text.
At the same time, ADR-0009/0010 gate paid features behind RS256-signed licences, and **the gating code sits inside
the MIT-licensed assemblies**:

| Package | Licensing code | What it gates |
| --- | --- | --- |
| **StarterKit** | 9 files | 36 feature keys: 26 blocks, 5 looks, 5 starter kits. 6 basics (layout, Text, Hero, forms, Site Map, Neutral look) are never gated |
| **ContentGuard** | 6 files | Capabilities behind `ContentGuardLicenseGate` / `ContentGuardEntitlementPolicy` |
| **EnvironmentManager** | 5 files | Capabilities behind `EnvironmentManagerEntitlementPolicy`, with its own trusted-key rules |
| Hub | 1 file | Nothing of its own — it syncs and caches the licence for the others |
| Shared | verification only | Nothing — `RsaSignedLicenseValidator`, host rules, payload types |
| Collaboration, MediaOrder, PropertyRules | none | Nothing |

So for three packages, MIT grants every recipient the right to delete `UmbfyLicenceEnforcement.cs` (or
`ContentGuardLicenseGate.cs`, or the entitlement policy), rebuild, and redistribute the result — commercially, under
their own name, with no obligation beyond keeping the copyright notice. That is not a loophole in MIT; it is what MIT
is for. The signing key in Key Vault protects against *forged licences*, not against *a build with no check in it*.

The Marketplace listings also say `"LicenseType": "Free"`, which is accurate for what an installer gets today and
inconsistent with selling plans.

## The options

### A. Stay MIT everywhere; stop selling features

Sell delivery, hosting, support and the SaaS platform instead; keep the entitlement code as a soft upsell or remove
it. **Cost:** the plan tiers in `UmbfyFeatureCatalog` and the portal's capability catalogue stop being a revenue
mechanism. **Benefit:** maximum adoption, no licence friction, nothing to enforce, and the agency business is
unaffected. Honest and simple if the money is in delivery rather than in the packages.

### B. Split free and paid into separate packages

`UMBFY.Umbraco.StarterKit` stays MIT with the basics; the gated blocks, looks and kits move to a commercial package.
Same for the two others. **Cost:** a real package split — new projects, new schema ownership boundaries, a second
artifact per product to build, validate, document and publish; the component registry and schema installer would
have to accept contributions from a package that may be absent. ADR-0002 and ADR-0019 already permit it, but this is
weeks, not days, and it lands after V1. **Benefit:** the Umbraco-ecosystem norm, and the free tier is genuinely free.

### C. Relicence the three gated packages; keep the plumbing MIT  ← CHOSEN

`Shared`, `Hub`, `Collaboration`, `MediaOrder` and `PropertyRules` keep `MIT`: they gate nothing, every package
depends on Shared and Hub, and MIT there is what makes them safe for anyone to take a dependency on.
`StarterKit`, `ContentGuard` and `EnvironmentManager` ship under a commercial EULA instead — `PackageLicenseFile`
pointing at a `LICENSE-COMMERCIAL.txt` in each package, with the free tier expressed as *terms* ("you may use the
Basics on any number of sites at no charge") rather than as a licence that permits removing the check.

**Cost:** one property per csproj, one licence text, the Marketplace `LicenseType` changed from `Free` to
`Freemium`/`Commercial` on those three, a note in each README, and the root `LICENSE` scoped to what remains MIT.
A day's work, no code change, no schema change, no package split. It also needs a real EULA — the one thing here
that wants a lawyer rather than an architect.

**Benefit:** the entitlement system means what it says. It costs nothing today and cannot be done cheaply after the
first publication.

### D. Dual licence (MIT for development, commercial for production)

Appealing and best avoided: "MIT except…" is not MIT, the SPDX expression no longer describes it, NuGet and the
Marketplace have no way to say it, and every consumer has to read the fine print to know what they hold.

## What is blocked on this

- Gate 11 of `docs/packages/StarterKit/RELEASE-GATES.md` — the listing says Free.
- The first publication to nuget.org (`FIRST-PUBLICATION.md`), for **Shared and Hub too**: if the split in option C
  is taken, their MIT grant is deliberate and permanent, which is the right answer but should be chosen, not
  inherited from a template.

## If option C is chosen, the change is

1. Move `<PackageLicenseExpression>MIT</PackageLicenseExpression>` out of `Directory.Build.props` and set it
   per package, so the choice is explicit in each one rather than defaulted.
2. Add `LICENSE-COMMERCIAL.txt` to StarterKit, ContentGuard and EnvironmentManager; pack it with
   `<PackageLicenseFile>` and `<None Include="…" Pack="true" PackagePath="\" />`.
3. Scope the root `LICENSE` to the MIT packages and say which they are.
4. `"LicenseType"` in those three `umbraco-marketplace.json` files, and a line in each README.
5. A test that every packable project declares one or the other deliberately, so a new package cannot inherit a
   licence by accident.

Steps 1–5 are mechanical and can be done in one change once the EULA text exists.

---

## What was done, 2026-12-21

Option C, as set out above, with one correction found on the way.

| Package | Declares | Marketplace `LicenseTypes` |
| --- | --- | --- |
| StarterKit, ContentGuard, EnvironmentManager | `PackageLicenseFile` → `LICENSE-COMMERCIAL.txt`, `PackageRequireLicenseAcceptance=true` | `["Free", "Subscription"]` |
| Shared, Hub, Collaboration, MediaOrder, PropertyRules | `PackageLicenseExpression` → `MIT` | `["Free"]` (Shared has no listing) |

- `Directory.Build.props` no longer carries a licence at all, so nothing is inherited: every packable project states
  its own, and `LicenceDeclarationTests` (20 tests) fails the build if one declares none, declares two, or a gated
  package drifts back to MIT.
- `LICENSE-COMMERCIAL.txt` is at the repository root and packed into the three. It grants unlimited use of the
  Basics on production sites including client work, unlimited development use, and licensed use of everything else;
  it explicitly preserves the right to read, debug, extend and keep what you build; and it forbids removing the
  licence check and redistributing that build. **It has not been reviewed by a lawyer and says so at the top.**
- The root `LICENSE` now opens by naming which packages the MIT text covers and which it does not.

### The correction

The first attempt set `"LicenseType": "Freemium"` and added a `LicenseUrl`. Fetching the published schema
(`marketplace.umbraco.com/umbraco-marketplace-schema.json`) showed both were wrong: `LicenseType` is **deprecated**
in favour of `LicenseTypes`, its enum is only `Free | Purchase | Subscription` — there is no `Freemium` — and
`LicenseUrl` is not a property at all. All seven listings were then rewritten to `LicenseTypes` and validated
against the schema: no unknown keys, no invalid values. ContentGuard and EnvironmentManager had carried **no**
licence field at all.

### Evidence

- All eight packages pack. The nuspecs were read back: three carry `<license type="file">LICENSE-COMMERCIAL.txt</license>`
  with `requireLicenseAcceptance=true` and the file inside the nupkg; five carry `<license type="expression">MIT</license>`.
- Architecture **82/82** (62 + the 20 new). Starter Kit **2177/2177**. ContentGuard **517/517**, Environment Manager
  **397/397**, Collaboration **132/132**, Hub **98/98**, Media Order **137/137**, Property Rules **228/228** —
  each on **both** Umbraco channels.
- ContentGuard's own `PackageMetadata_IsReleaseReady` caught the change and was updated to assert the commercial
  licence rather than MIT; it now also refuses a stray `PackageLicenseExpression`.

### Still to do before publishing

1. **Legal review of `LICENSE-COMMERCIAL.txt`.** The notice at the top of the file must be removed by whoever
   signs it off, not by whoever drafted it.
2. The original package metadata changes were completed and pinned by tests. Recheck these on future releases.

---

## Public repository scope clarification — 2026-12-24 (proposed for owner review)

The root [licensing notice](../../LICENSE) now explicitly scopes MIT to the five designated
packages, points the three gated packages to the existing commercial licence, and reserves
rights in other UMBFY-owned material unless separately licensed. This preserves option C
and does not change any of the eight package licence declarations, existing free/development
grants, entitlements or Marketplace metadata.

A public GitHub repository remains viewable and forkable under
[GitHub's Terms of Service](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service).
Licence restrictions govern reuse beyond the relevant permissions; they are not a technical
mechanism to prevent copying. Prior valid grants (including from formerly MIT-licensed source)
and third-party rights are preserved. Do not infer that a lack of a NuGet release means no
such grant exists.

Before an additional package is published, the owner must explicitly approve a licence,
scope its source and distribution notices, declare the corresponding NuGet licence and
acceptance setting (if applicable), align Marketplace metadata, and extend the existing
licence declaration tests. This applies to future packages such as ContentStudio without
prejudging their eventual licence or changing their current architecture decisions.

Outstanding:
- Confirm UMBFY's ownership/authority for the material and review earlier MIT grants,
  third-party notices and contributions with qualified legal counsel.
- Obtain legal review of LICENSE-COMMERCIAL.txt and the repository licence scope, including
  any releases already distributed, before further commercial publication.
- Evaluate moving sensitive commercial platform/implementation source to private repositories
  in a separate owner-approved architecture change. Public source cannot be made confidential
  by licensing; signing secrets must remain outside Git under ADR-0010.

## ContentStudio: proposed, waits for the owner

The branch that adds plans to Content Studio also declares the commercial licence for `UMBFY.Umbraco.ContentStudio`, for the same
reason as the first three: its licence check would otherwise be in an MIT assembly. The packages
`UMBFY.Umbraco.ContentStudio.AI.*` contain no check and stay MIT.

This is a **proposal in code, not an approval**. Before it is merged or published the owner decides on:

- the licence itself, with the legal review that is outstanding above;
- section 2(b) of `LICENSE-COMMERCIAL.txt`: it grants the Basic Features "without a Licence Key" on any production host. In
  Content Studio only reading, checking and reviewing work without a plan. Work with AI needs at least the free plan and a
  connected account, so the text should say that;
- earlier versions of this source, which carried MIT. Those grants stay valid.

## Package links and freemium labelling — 2026-12-25

At the owner's direction:

- Every package links to **https://www.umbfy.com**: `PackageProjectUrl`, and every URL in the Marketplace listings
  (author, contributors, issue tracker, documentation). The Hub registrations' documentation links and the Hub logo
  link use it too. GitHub-hosted Marketplace screenshots and avatar images were removed; they can return once they
  are hosted on www.umbfy.com.
- No GitHub URL is written into a package: no `RepositoryUrl`, `PublishRepositoryUrl=false`, Source Link off. Sources
  are embedded in the symbol package (`EmbedAllSources`), so debugging still works.
- The packed READMEs are kept as written (the owner's choice); they still contain GitHub links.
- The four paid packages (StarterKit, ContentGuard, EnvironmentManager, ContentStudio) say they are **freemium**:
  the `freemium` tag and a sentence in the NuGet description and the Marketplace listing, with `LicenseTypes`
  `["Free", "Subscription"]` (the Marketplace schema has no Freemium value). They keep the commercial licence file.
- `PackageLinkTests` (architecture tests) pin all of this.
