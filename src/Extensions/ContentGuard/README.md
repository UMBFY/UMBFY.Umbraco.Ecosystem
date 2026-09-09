# UMBFY Content Guard

Protect your Umbraco content relationships before they break.

UMBFY Content Guard helps editors and administrators understand where content is referenced, prevent unsafe deletion and publishing, monitor dependency health, validate multilingual references, and understand downstream impact — on both new and existing Umbraco sites.

## Why use Content Guard?

- Know where content and media are used before changing them
- Prevent accidental deletion of referenced items
- Catch dependency issues before publishing
- Review site-wide content integrity
- Understand downstream change impact
- Protect multilingual content relationships
- Index existing content automatically after install (no manual re-save)

## Features

### Where Used

See which content and media items reference the current item, with friendly names, property context, path, culture/segment, and authorization-aware navigation.

### Safe Delete

Prevent accidental deletion of referenced content and media. Policy modes: Warn, RequireConfirmation, or Block. Server-side lifecycle enforcement — incomplete indexes never silently permit deletion.

### Publish Guard

Detect missing, trashed, unpublished, or unhealthy dependencies before content is published (including multilingual culture issues). Confirmation tickets are single-use and fingerprint-bound.

### Content Health

Review site-wide dependency integrity from a centralized dashboard with status alerts, metrics, filters, paging, and explicit index states (Initializing / Rebuilding / Ready / Unhealthy).

### Multilingual Validation

Validate dependency integrity across cultures and language fallback rules (missing culture, unpublished culture, unavailable fallback, cycle safety).

### Dependency Impact

Understand inbound and outbound relationships with bounded depth, risk classification (Low / Medium / High / Indeterminate), and authorization-aware disclosure.

### Existing-Site Bootstrap

On first install into a populated site, Content Guard automatically rebuilds its durable dependency index. Existing content does **not** need to be re-saved.

### Realtime Refresh

Where Used, Impact, Content Health, and open guard dialogs refresh after relevant index mutations and rebuild completion via a dedicated Content Guard SignalR hub. Realtime is UX synchronization only — Management APIs remain authoritative. This package does not configure multi-node SignalR scale-out.

## Supported Reference Types

- Content Picker
- Media references
- Multi URL Picker internal content links
- Rich Text Editor internal content links
- Block Grid nested Content Picker / Multi URL Picker / RTE (where Umbraco storage exposes them)
- Nested supported editors (Block List and related supported structures)
- Culture-specific reference values

External URLs are **not** treated as internal dependencies.

Third-party custom editors require dedicated scanner support and are not claimed in V1.

## Security

Content Guard respects Umbraco Backoffice permissions. Restricted dependencies can still influence Safe Delete / Publish Guard / risk without exposing restricted content details to unauthorized editors.

## Supported Versions

- Umbraco CMS **17.x**
- Umbraco CMS **18.x**

Package dependency range: `[17.0.0, 19.0.0)`

## Installation

```bash
dotnet add package UMBFY.Umbraco.ContentGuard --version 1.0.0
```

### First install behavior

1. Package migration creates dependency index tables
2. Content Guard detects a never-initialized index and starts an initial rebuild
3. Health / guards may show **Initializing** / **Rebuilding** until the index is Ready
4. Existing content is indexed automatically — no manual re-save required
5. Incremental Content/Media saves keep the index up to date afterward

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

Defaults are safe for production. Invalid policy values, TTL outside 30–3600 seconds, or visible take outside 1–100 fail options validation at startup. Feature switches are independent.

### Policy modes

| Mode | Behavior |
| --- | --- |
| `Warn` | Allow the operation and surface findings |
| `RequireConfirmation` | Require a single-use, fingerprint-bound confirmation ticket |
| `Block` | Refuse the operation while protected conditions remain |

## Operations

### Index purpose

The durable dependency index (CG-02) powers Where Used, Safe Delete, Publish Guard, Content Health, and Impact. Queries do not scan the full content tree per request.

### Index states

| State | Meaning |
| --- | --- |
| Initializing / never bootstrapped | Index not Ready — **not Healthy** |
| Rebuilding | Rebuild in progress — guards fail closed |
| Ready / Healthy | Trusted for decisions |
| Unhealthy / Failed | Last error recorded — guards fail closed |

While incomplete or unhealthy:

- Safe Delete must not claim Safe based on incomplete data
- Publish Guard must not claim dependency safety
- Content Health must not claim Healthy
- Impact reports Indeterminate where completeness matters

### Rebuild

A full rebuild is available through the index service when diagnostics report an incomplete, interrupted, or failed rebuild. Successful restart does not unnecessarily rebuild an already Ready index.

### Realtime limitations

Content Guard SignalR invalidation is process-local unless the host configures SignalR scale-out. API state remains correct regardless of realtime delivery.

## Using Content Guard

### Where Used

Open a content or media item and select the **Where Used** workspace view.

### Dependency Impact

Open **Impact** on a content or media item to inspect inbound and outbound relationships.

### Safe Delete / Publish Guard

Trash, permanent delete, and publish flows are evaluated against the dependency index according to configured policy.

### Content Health

Open the **Content Guard** section to review authorization-filtered integrity findings.

## Support / Feedback

Report bugs, compatibility problems, and feature suggestions on the shared UMBFY packages tracker:

- Issues / bugs / suggestions: [UMBFY-Packages issues](https://github.com/UMBFY/UMBFY-Packages/issues)
- Source repository: [UMBFY.Umbraco.Ecosystem](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem)
- Package docs: [Content Guard folder](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/tree/main/src/Extensions/ContentGuard)

## License

MIT — see [LICENSE](../../LICENSE).
