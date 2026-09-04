# UMBFY Content Guard

Protect your Umbraco content relationships before they break.

UMBFY Content Guard helps editors and administrators understand where content is referenced, prevent unsafe deletion and publishing, monitor dependency health, validate multilingual references, and analyze downstream impact.

## Features

### Where Used

See which content and media items reference the current item.

### Safe Delete

Prevent accidental deletion of referenced content and media.

### Publish Guard

Detect invalid, missing, trashed, unpublished, or unhealthy dependencies before content is published.

### Content Health

Review site-wide dependency integrity from a centralized dashboard.

### Multilingual Validation

Validate dependency integrity across cultures and language fallback rules.

### Dependency Impact

Understand what could be affected if content changes, moves, unpublishes, or is removed.

### Reference Coverage

Content Guard detects references from supported Umbraco editors including:

- Content Picker
- Multi URL Picker
- Rich Text Editor internal links
- Block Grid nested references
- Media references
- Nested supported editors

## Security

Results are authorization-aware. Restricted content can still affect protection decisions without exposing details the current user is not permitted to view.

## Supported Versions

- Umbraco 17
- Umbraco 18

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

## Documentation

- Package source and guides: [Content Guard in UMBFY.Umbraco.Ecosystem](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/tree/main/src/Extensions/ContentGuard)
- Changelog: [CHANGELOG.md](CHANGELOG.md)

### Where Used

Open a content or media item and select the **Where Used** workspace view.

### Dependency Impact

Open **Impact** on a content or media item to inspect inbound and outbound relationships.

### Safe Delete / Publish Guard

Trash, permanent delete, and publish flows are evaluated against the dependency index according to configured policy.

### Content Health

Open the **Content Guard** section to review authorization-filtered integrity findings.

## Support / Feedback

- Issues: [UMBFY.Umbraco.Ecosystem issues](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues)
- Repository: [UMBFY.Umbraco.Ecosystem](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem)

## License

MIT — see [LICENSE](../../LICENSE).
