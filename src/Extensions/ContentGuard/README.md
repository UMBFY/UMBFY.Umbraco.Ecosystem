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

## Features (Planned)

- **Dependency Explorer** — visualise content relationships

## Where Used

Open a content or media item in the backoffice and select the **Where Used** workspace view. Results are loaded from the dependency index (not a full tree scan), filtered by the current user's browse permissions, and include property path, culture, and publish state.

## Dependency Intelligence (Impact)

Open a content or media item and select the **Impact** workspace view. The Management API projects authorization-safe inbound dependents and outbound dependencies from the CG-02 index (default depth 1; optional depth 2 with hard max 2), enriches relationships with CG-05/CG-07 findings, and classifies deterministic Low/Medium/High/Indeterminate change risk. Restricted relationships may raise coarse `HasRestrictedImpact` / risk without disclosing identity or hidden counts. Truncated or unhealthy-index results are explicit (`IsTruncated` / Indeterminate).

## Safe Delete

Trash and permanent delete operations are evaluated against the dependency index on the server. Policy modes:

- `Warn` — allow deletion with impact information
- `RequireConfirmation` — require a server-issued confirmation tied to the current dependency fingerprint
- `Block` — refuse deletion while references exist

Unauthorized references still participate in enforcement but are never disclosed in the UI.

## Publish Guard

Publishing is evaluated against outbound indexed dependencies and target state (missing, trashed, unpublished content references). The same policy modes as Safe Delete apply, configured independently under `PublishGuard`. Confirmation tickets are operation-bound so a Safe Delete confirmation cannot authorize publish.

Server-side enforcement hooks `ContentPublishingNotification` and `ContentSendingToPublishNotification`. Scheduled publishing enters the ContentService publish pipeline via `PerformScheduledPublish`, which raises the same cancelable `ContentPublishingNotification` (no separate scheduled-publish notification exists in Umbraco 17/18). Culture lists are not exposed on that notification, so lifecycle evaluation uses all outbound indexed edges (fail-safe).

## Content Health

The Content Guard dashboard surfaces authorization-filtered dependency integrity findings from the CG-02 index using the CG-05 finding evaluator (missing, trashed, unpublished content references, unavailable media, unresolvable edges). Summary counts include only visible issues. Restricted findings may set `HasRestrictedFindings` without disclosing identity or hidden totals. An unhealthy or rebuilding index returns an indeterminate health status rather than a false healthy empty state.

## Compatibility

| Umbraco | Supported |
|---------|-----------|
| 17.x    | ✅        |
| 18.x    | ✅        |

## Installation

```bash
dotnet add package UMBFY.Umbraco.ContentGuard
```

## Multilingual Validation

Culture-variant edges are validated against target culture availability/publication using Umbraco `AvailableCultures` / `PublishedCultures` and optional language `FallbackIsoCode` chains. Invariant properties and invariant targets do not produce per-culture false positives. Disabling `MultilingualValidation` leaves Publish Guard and Content Health base behavior intact.

## Configuration

```json
{
  "UMBFY": {
    "ContentGuard": {
      "Enabled": true,
      "SafeDelete": {
        "Enabled": true,
        "Policy": "RequireConfirmation"
      },
      "PublishGuard": {
        "Enabled": true,
        "Policy": "RequireConfirmation"
      },
      "MultilingualValidation": {
        "Enabled": true,
        "RespectLanguageFallback": true
      }
    }
  }
}
```

## License

MIT — see [LICENSE](../../LICENSE).
