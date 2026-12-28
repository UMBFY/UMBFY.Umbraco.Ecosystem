---
name: umbfy-licensing
description: How UMBFY licensing works and how to change it safely. Use when adding or gating a paid feature, changing plans/capabilities, touching licence keys, signing, verification, host rules, the Hub licence sync, or the platform's licence issuing (Admin/API, Azure Key Vault).
---

# UMBFY licensing (ADR-0009, ADR-0010)

## Model in one paragraph

A licence is an RS256-signed payload listing **feature keys** and **production domains**. Packages verify it offline
with embedded public keys. Hosts are production (domain + `www.`), non-production (recognised `staging.`, `uat.`,
`test.`… subdomains or hosts named in the licence), or development (`localhost`, loopback, `*.localhost`, `*.local`,
`*.test`: every feature, no licence). Licences arrive either as a pasted key or as a portal subscription synced by
the Hub. Unlicensed content is hidden from visitors and not offered in the backoffice, never deleted.

## Where things are

| Concern | Path |
| --- | --- |
| Shared verification | `src/Shared/UMBFY.Umbraco.Shared/Licensing/` (`Entitlements/RsaSignedLicenseValidator.cs`, `SignedLicensePayload.cs`, `UmbfyLicenseHosts.cs`, `UmbfyLicenseInfo.cs`) |
| Hub licence context (portal, offline cache) | `src/Extensions/Hub/UMBFY.Umbraco.Hub/Ecosystem/CachedUmbfyLicenseContext.cs` |
| Starter Kit catalogue | `src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Licensing/UmbfyFeatureCatalog.cs` |
| Starter Kit public keys | `…/StarterKit/UMBFY.Umbraco.StarterKit/Licensing/Keys/{keyId}.public.pem` (embedded) |
| Content Studio catalogue and plan check | `src/Extensions/ContentStudio/UMBFY.Umbraco.ContentStudio/Licensing/` (`ContentStudioFeatures.cs`, `PlanCheckedJobStore.cs`) |
| Site Transfer trust and domain rules | `src/Extensions/SiteTransfer/UMBFY.Umbraco.SiteTransfer/Licensing/SiteTransferTrustedKeys.cs`, `SiteTransferLicenceDomains.cs` (same host rules as `UmbfyLicenceHosts` in the Starter Kit; change both) |
| Platform signing | `src/Ecosystem/UMBFY.Ecosystem.Infrastructure/Licensing/LicenceSigning.cs` (Key Vault) |
| Docs | `docs/packages/StarterKit/LICENSING.md`, `docs/packages/ContentStudio/LICENSING.md`, `docs/ecosystem/LICENSE-OFFLINE-POLICY.md` |

## Add a licensed Starter Kit feature

1. Add the key to `UmbfyFeatureCatalog` (`Block(...)`, module, look or kit). Keys are append-only; never rename one.
2. Enforce it where it matters: block catalogue/backoffice offer, render (hide, keep content), import (kits/looks),
   API refusal. Basics (layout, Text, Hero, forms, Neutral look, Blank kit) are never gated.
3. Regenerate the platform's capability copy and commit it:
   `UMBFY_UPDATE_GENERATED=1 dotnet test src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter PortalCapabilityCatalog`
4. Update `LICENSING.md` (Features table) and the changelog.
5. Test on a development host (`*.test`: everything on) **and** a production-like host without a licence (Basics only).

## Keys and secrets

- Production keys are created and used in **Azure Key Vault**; the API's identity needs only *Key Vault Crypto User*.
- Development signing: `tools/SignTestLicense`, or the Starter Kit issuer with
  `UMBFY__StarterKit__Licensing__Issuer__PrivateKeyFile=<path outside the repo>`.
- Never commit a private key/PEM. Test public keys must never be trusted when `IsProduction()`; the production Docker
  image removes them and fails the build if any remain.
- Rotation: ship the new public key (new key id) in a package release first, then switch signing to it.

## Pitfalls

- Local hosts are development hosts, so everything looks licensed there. To see gating, use a non-dev host name or
  assert in tests with an explicit host.
- Output cache is cleared on licence change; if a test sees stale gating, it is likely a cached page.
