# ADR-0009: Signed, offline-verifiable licences with a feature catalogue and host classes

- **Status:** Accepted
- **Date:** 2026-10-25 (recorded; Starter Kit 0.99, portal integration after)
- **Scope:** Shared, Hub, Starter Kit, Environment Manager, Content Guard, platform

## Context

Paid features must be enforceable on customer servers that may be offline, behind firewalls, or load balanced,
without a call home on every request, and without punishing local development or staging.

## Decision

- A licence is an **RS256-signed** payload (`SignedLicensePayload`) verified with public keys embedded in the package
  (`RsaSignedLicenseValidator`; Starter Kit keys in `Licensing/Keys/*.public.pem`, selected by key id).
- What a licence unlocks is a list of **stable feature keys** from the package's catalogue
  (Starter Kit: `Licensing/UmbfyFeatureCatalog.cs`; blocks, modules, looks, kits). Basics are always free so a site
  never loses its layout.
- Hosts are classified (`UmbfyLicenceHosts` / `UmbfyLicenseHosts`):
  production domain + `www.`; recognised one-label non-production subdomains (`staging.`, `uat.`, `test.`, …) and
  hosts named in the licence; development hosts (`localhost`, loopback, `*.localhost`, `*.local`, `*.test`) get every
  feature with no licence.
- Two sources, same keys: licence keys pasted on the site, and portal subscriptions delivered by the Hub (plan
  capabilities in `UmbfyLicenseInfo.Capabilities`, cached for offline use).
- Unlicensed content is **hidden, never deleted**: blocks disappear for visitors and come back when the plan includes
  them; the backoffice stops offering them.
- The platform's plan capabilities must match the package catalogue; a test regenerates the platform's copy.
- Owner-approved Inqivo V1 exception (INQ-09E.3): connected Hub subscription and perpetual entitlements only,
  including the existing bounded cache for usable licences. Downloadable offline keys are deferred. Catalogue
  presence does not imply signature verification support: issuance requires an explicit package allowlist.
  Inqivo null/empty capability lists grant Free, and active Pro plans must explicitly select all paid keys.

## Consequences

- Adding a licensed feature = new catalogue key + enforcement point + regenerated platform catalogue + docs.
- Changing a feature key breaks issued licences; keys are append-only.

## Enforced by

- `src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests/Sk099LicensingTests.cs`
  (`PortalCapabilityCatalog_MatchesThePackage`, regenerate with `UMBFY_UPDATE_GENERATED=1`)
- [docs/packages/StarterKit/LICENSING.md](../../packages/StarterKit/LICENSING.md),
  [docs/ecosystem/LICENSE-OFFLINE-POLICY.md](../../ecosystem/LICENSE-OFFLINE-POLICY.md)
