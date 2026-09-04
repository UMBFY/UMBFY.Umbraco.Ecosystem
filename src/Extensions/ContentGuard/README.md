# UMBFY Content Guard for Umbraco

Know what depends on your content before you publish, change, unpublish, or delete it.

**Content Guard** adds dependency tracking, safe delete, publish guards, content health monitoring, and dependency impact intelligence to the Umbraco backoffice.

## Features

- **Dependency Intelligence** — inbound/outbound impact projection with bounded traversal and deterministic risk (CG-08)
- **Content Health** — authorization-aware dashboard of dependency integrity findings (CG-06)
- **Multilingual Validation** — culture/variant-aware dependency integrity for Publish Guard and Content Health (CG-07)
- **Publish Guard** — block or confirm publishing when outbound dependencies are missing, trashed, or unpublished (CG-05)
- **Safe Delete** — prevent accidental deletion/recycling of referenced content and media (CG-04)
- **Where Used** — see which content or media references the active item (CG-03)
- **Dependency Index** — durable reverse lookup of content dependencies (CG-02)
- **Dependency Engine** — scanner-based discovery for pickers, blocks, and structured rich text (CG-01)

## Compatibility

| Umbraco | Supported |
|---------|-----------|
| 17.x    | ✅        |
| 18.x    | ✅        |

## Installation

```bash
dotnet add package UMBFY.Umbraco.ContentGuard
```

On first startup the package migration creates the dependency index tables. Content and media saves update the index incrementally. A full rebuild is available through the index service when diagnostics report an incomplete or interrupted rebuild.

No manual file copying is required — Management APIs, composers, migrations, and backoffice assets ship in the NuGet package.

## Configuration

```json
{
  "UMBFY": {
    "ContentGuard": {
      "Enabled": true,
      "SafeDelete": {
        "Enabled": true,
        "Policy": "RequireConfirmation",
        "ConfirmationTtlSeconds": 300,
        "VisibleTake": 25
      },
      "PublishGuard": {
        "Enabled": true,
        "Policy": "RequireConfirmation",
        "ConfirmationTtlSeconds": 300,
        "VisibleTake": 25
      },
      "MultilingualValidation": {
        "Enabled": true,
        "RespectLanguageFallback": true
      }
    }
  }
}
```

Defaults are safe for production. Invalid policy values, TTL outside 30–3600 seconds, or visible take outside 1–100 fail options validation at startup. Feature switches are independent — you can disable Safe Delete without disabling Publish Guard (and vice versa).

### Policy modes

- `Warn` — allow the operation and surface impact/findings
- `RequireConfirmation` — require a single-use, fingerprint-bound confirmation ticket
- `Block` — refuse the operation while protected conditions remain

## Feature guides

### Where Used

Open a content or media item and select the **Where Used** workspace view. Results come from the dependency index (not a full tree scan), are filtered by browse permissions, and include property path, culture, and publish state.

### Dependency Intelligence (Impact)

Open **Impact** on a content or media item to see inbound dependents and outbound dependencies. Default depth is 1; depth 2 is optional with a hard maximum of 2. Results are authorization-safe, findings-enriched, and risk-classified (`Low` / `Medium` / `High` / `Indeterminate`). Truncation and unhealthy index states are explicit.

### Safe Delete

Trash and permanent delete are evaluated against inbound indexed references. Unauthorized references still affect policy without revealing identity.

### Publish Guard

Publishing is evaluated against outbound indexed dependencies and target state (including multilingual culture findings when enabled). Confirmation tickets are operation-bound — a Safe Delete ticket cannot authorize publish.

### Content Health

The Content Guard dashboard lists authorization-filtered integrity findings. Restricted findings may set a coarse flag without disclosing identity or hidden totals. Unhealthy/rebuilding indexes return indeterminate status.

### Multilingual Validation

Culture-variant edges are validated against target culture availability/publication and optional language fallback chains. Invariant properties/targets do not produce per-culture false positives.

## Operations

### Index health

| Status | Meaning |
|--------|---------|
| Healthy | Index is usable for queries and guards |
| Rebuilding | A rebuild is in progress — treat results as indeterminate |
| Unhealthy | Last rebuild/index operation reported failures |
| Unavailable | Diagnostics/store could not be read |

Failed or cancelled rebuilds never advertise Healthy. An interrupted rebuild flag left after process restart is cleared and marked unhealthy (`RebuildInterrupted`) so the index cannot appear “rebuilding forever”.

### Rebuild behavior

- Rebuilds are serialized (one at a time)
- Source failures are isolated; other sources continue
- Cancellation clears the in-progress flag and records `RebuildCancelled`
- Partial failures record `RebuildIncomplete` and keep the index unhealthy until a clean rebuild succeeds

### Troubleshooting

| Symptom | Likely cause | Action |
|---------|--------------|--------|
| Guards/health show Indeterminate | Index unhealthy/rebuilding/unavailable | Inspect diagnostics; run a clean rebuild |
| Impact risk Indeterminate with truncation | Relationship cap reached | Narrow filters/direction; investigate highly connected hubs |
| Confirmation rejected (409) | Expired, replayed, wrong user/operation, or stale fingerprint | Re-evaluate and confirm again |
| Empty Where Used / Impact but restricted banner | Unauthorized related items exist | Expected — no identity leak |

Logs use structured categories (rebuild started/completed/failed/cancelled, guard evaluation failures, impact truncation). Restricted names, paths, property values, and confirmation ticket contents are not logged.

## Security semantics

- All Management APIs require backoffice authentication
- Unauthorized roots do not reveal whether an item exists
- Restricted relationship identities (keys, names, paths, cultures, counts) are never disclosed
- Coarse booleans such as `HasRestrictedDependencies` / `HasRestrictedFindings` / `HasRestrictedImpact` may still influence policy/risk
- Confirmation tickets are single-use, user-bound, operation-bound, fingerprint-bound, and TTL-limited

## Support

Issues and contributions: [UMBFY.Umbraco.Ecosystem](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem).

## License

MIT — see [LICENSE](../../LICENSE).
