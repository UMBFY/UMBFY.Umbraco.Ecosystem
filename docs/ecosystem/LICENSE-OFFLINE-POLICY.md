# Hub license offline and startup policy

Central policy for UMBFY Hub packages that consume `IUmbfyLicenseContext`.
Do **not** re-implement offline rules inside individual packages.

## Startup safety

- Umbraco must boot even when the Ecosystem API is unreachable.
- `CachedUmbfyLicenseContext` never performs a synchronous remote call on a critical CMS boot path.
- License resolution uses local cache first, then asynchronous refresh.
- When authority cannot be verified and no usable cache remains, packages see `Unavailable` — not a fabricated `Active`.

## Offline window

Configured by `UmbfyEcosystemOptions.LicenseOfflineWindowHours` (default **72**, clamped 1–168).

| Condition | Package sees |
|---|---|
| Fresh successful validation within cache TTL | Mapped license state (`Active`, `Trial`, `Grace`, …) |
| Ecosystem unreachable, last success within offline window, license still usable | Same usable state with connectivity reason |
| Ecosystem unreachable and offline window elapsed | `Unavailable` (or `Expired` when `ValidUntil` already passed) |
| Never validated / no cache | `Unavailable` |

## Package contract

Packages call:

```csharp
var result = await licenseContext.GetAsync(packageId, cancellationToken);
if (!result.IsUsable) { /* soft-disable premium; do not crash */ }
```

Rules:

- UI hiding alone is insufficient for premium boundaries; enforce on the server.
- Expiration / unlicensed must never corrupt content.
- Unavailable Ecosystem must not prevent package registration or Umbraco startup.

## Plan capabilities (feature-limited plans)

A plan can include only some of a package's features (Admin › Commerce › Plans › **Features included**):

- **Every feature of the product** (default, and every plan created before this setting): the licence carries no
  capability list, and legacy unrestricted packages license everything. Inqivo is the exception: null/empty
  lists grant only Free; both active Pro billing types must specify all paid keys.
- **Only the ticked features:** the licence carries their keys:
  - `InstallationLicenseDto.Capabilities` in the portal API;
  - `UmbfyInstallationLicenseDto.Capabilities` in Shared;
  - `UmbfyLicenseInfo.Capabilities` for the package.
- **Who enforces it:** the package itself, on the server. The Hub only passes the list on and keeps it in its offline
  cache.
- **Plan editor tick list:** comes from `UMBFY.Ecosystem.Application/Catalog/{PackageId}.capabilities.json`, generated
  by the package. The Starter Kit's test suite fails if it drifts, and rewrites it with `UMBFY_UPDATE_GENERATED=1`.
  - **With a catalogue:** only its keys are accepted, and always-included features are not stored.
  - **Without one:** keys are typed one per line.
- **Starter kits:** a kit's catalogue entry lists the features it uses (`requires`); the plan editor warns when a
  ticked kit needs features the plan leaves out.
- **Customers:** `GET /api/portal/v1/products/{id}/plans` returns each plan's `capabilities` (every catalogue feature
  with `included`), which the portal shows on the plan cards and in its comparison table.
- **When changes apply:** installations pick changes up on their next licence refresh (the Hub caches licences for
  `UmbfyEcosystemOptions.LicenseCacheMinutes`, default **15**, clamped 5–360). Packages can ask for an immediate
  refresh through the optional `IUmbfyLicenseRefresher`. Existing licences need no re-issue.

## Numbers in the licence

The licence carries the plan's name and numbers, and no package or Hub release fixes them:

- `SiteAllowance`: how many sites it covers (none on a free plan: any number). The portal enforces it when a site is
  added; the Hub shows it.
- `Limits`: the plan's lifetime totals per website, e.g. `content-studio.pages`. The Hub reads them first: without a limit
  the work is allowed at once, also offline within the 72 hours, and nothing is sent. With a limit the portal counts.
- Signed offline keys carry the same (`licensedSiteAllowance`, `limits`), and Admin refuses a key for more domains than the
  plan covers. A free plan has no offline keys.

An outage of the portal is not read as "no licence": the last licence stays for the offline window, and the Hub asks again
after 5 minutes.

## Allowances (limited totals)

A plan can limit how many of something a website gets **in total**, not per month: Admin › Commerce › Plans ›
**Limits per website**, stored in `ProductPlan.AllowancesJson`. A key that is not listed is not limited.

- **Counted in the portal**, so clearing a website's database does not reset it. Installations of one account on the same
  domain (with or without `www.`) share one count.
- **Protocol** (installation credentials, under `/api/v1/installations/{id}/packages/{packageId}/allowances`):
  `GET` for what is left, then `POST {key}/reserve`, `/confirm` and `/release` with `{ "references": ["…"] }`.
  - Reserving is all or nothing, and repeating a reference costs nothing.
  - A failed or discarded piece of work is released. Units held without an answer are given back after 7 days.
  - On a plan without the limit, nothing is recorded.
- **What is sent:** the installation, the package id, the key and the package's own ids. Never titles, content or prompts.
- **No connection:** `IUmbfyAllowanceClient` answers `Unavailable`, which is not permission. The 72-hour window covers
  the licence, not new units of a limited plan. Plans without the limit do not need the connection.

## Offline licence keys

A capability catalogue does not itself authorize downloadable key issuance. The explicit allowlist
is Starter Kit, Site Transfer and Content Studio. Inqivo V1 is Hub-connected only (subscription
or perpetual), with the existing bounded Hub cache; it is not offered for downloadable key issuance
and direct issue requests are rejected.

Sites that cannot reach the Ecosystem API (air-gapped, or no portal subscription) use a signed, domain-bound key
issued in **UMBFY Admin › Licence keys**. The package validates the key locally against public keys it ships, so it
needs no network at all. Signing happens in Azure Key Vault (`Ecosystem:LicenceSigning`), and production refuses a
private key in configuration. See `docs/packages/StarterKit/LICENSING.md`.

## Operator notes

- Changing `LicenseOfflineWindowHours` is an Ecosystem Hub configuration change, not a per-package flag.
- After restoring Ecosystem connectivity, Hub refreshes licenses on the normal refresh / activation poll cycle — no Umbraco reinstall required.
- See also: `docs/runbooks/license-issuance-failure.md`.
