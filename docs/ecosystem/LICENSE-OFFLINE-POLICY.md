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

## Operator notes

- Changing `LicenseOfflineWindowHours` is an Ecosystem Hub configuration change, not a per-package flag.
- After restoring Ecosystem connectivity, Hub refreshes licenses on the normal refresh / activation poll cycle — no Umbraco reinstall required.
- See also: `docs/runbooks/license-issuance-failure.md`.
