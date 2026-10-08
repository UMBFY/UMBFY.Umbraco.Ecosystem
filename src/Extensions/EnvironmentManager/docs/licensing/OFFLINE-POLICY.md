# Offline license policy

## Summary

| Situation | Free capabilities | Paid capabilities |
| --- | --- | --- |
| No license, Hub down | Allowed | **Denied** |
| No license, Hub up but unlicensed | Allowed | **Denied** |
| Valid signed license activated, Hub down | Allowed | **Allowed until `expiresUtc`** |
| Valid Hub-usable license, no local envelope | Allowed | Allowed while Hub reports usable |
| Expired / invalid signed license, Hub down | Allowed | **Denied** |
| Hub outage alone | Allowed | Does **not** grant paid |

## Rules

1. Prefer locally activated signed license (offline-capable RS256 validation with trusted public keys).
2. If no valid local envelope, consult Hub license context.
3. If Hub is unavailable and no valid offline license exists → deny paid with an explicit reason.
4. Never embed private signing keys in the NuGet package.
5. Expiry is absolute — offline use does not extend `expiresUtc`.

## Operator guidance

- Activate the signed license on each logical environment that must perform paid operations while offline.
- Monitor `ExpiresUtc` on `GET …/licensing/status`.
- Treat Hub as optional enrichment, not a hard dependency for Free features.
