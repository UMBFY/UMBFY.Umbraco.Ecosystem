# UMBFY Content Guard

Protect your Umbraco content relationships before they break.

UMBFY Content Guard helps editors and administrators understand where content is referenced, prevent unsafe deletion and publishing, monitor dependency health, validate multilingual references, and understand downstream impact — on both new and existing Umbraco sites.

**Documentation:** https://docs.umbfy.com/content-guard/  
**Issues / feedback:** https://github.com/UMBFY/UMBFY-Packages/issues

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
dotnet add package UMBFY.Umbraco.ContentGuard
```

Consumers do not need Node.js or this monorepo.

### First install behavior

1. Package migration creates dependency index tables
2. Content Guard detects a never-initialized index and starts an initial rebuild
3. Health / guards may show **Initializing** / **Rebuilding** until the index is Ready
4. Existing content is indexed automatically — no manual re-save required
5. Incremental Content/Media saves keep the index up to date afterward

Full install guide: https://docs.umbfy.com/content-guard/installation/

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
        "VisibleTake": 25,
        "IndexInitializationWaitSeconds": 60
      },
      "MultilingualValidation": {
        "Enabled": true,
        "RespectLanguageFallback": true
      }
    }
  }
}
```

Defaults are safe for production. Invalid policy values, TTL outside 30–3600 seconds, visible take outside 1–100, or an index-initialization wait outside 0–600 seconds fail options validation at startup. Feature switches are independent.

`IndexInitializationWaitSeconds` covers the first minutes of a fresh install. The dependency index is built in the
background once Umbraco reaches `RuntimeLevel.Run`, so a publish can arrive before it has ever been built — on a new
site that is exactly when a package or an editor publishes the first page. Publish Guard initialises the index and
waits up to this long before deciding, so the verdict rests on real dependency data instead of refusing the publish
as `IndexUnhealthy`. It never permits a publish the index refuses: a recorded index error, a rebuild that does not
finish in time, or a policy verdict all still refuse it. Set it to `0` to decide immediately.

### Policy modes

| Mode | Behavior |
| --- | --- |
| `Warn` | Allow the operation and surface findings |
| `RequireConfirmation` | Require a single-use, fingerprint-bound confirmation ticket |
| `Block` | Refuse the operation while protected conditions remain |

Configuration reference: https://docs.umbfy.com/content-guard/configuration/

## Operations

### Index purpose

The durable dependency index powers Where Used, Safe Delete, Publish Guard, Content Health, and Impact. Queries do not scan the full content tree per request.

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

Rebuild guide: https://docs.umbfy.com/content-guard/rebuild-index/

### Realtime limitations

Content Guard SignalR invalidation is process-local unless the host configures SignalR scale-out. API state remains correct regardless of realtime delivery.

## Using Content Guard

| Feature | Docs |
| --- | --- |
| Where Used | https://docs.umbfy.com/content-guard/where-used/ |
| Safe Delete | https://docs.umbfy.com/content-guard/safe-delete/ |
| Publish Guard | https://docs.umbfy.com/content-guard/publish-guard/ |
| Content Health | https://docs.umbfy.com/content-guard/content-health/ |
| Multilingual Validation | https://docs.umbfy.com/content-guard/multilingual-validation/ |
| Impact | https://docs.umbfy.com/content-guard/impact/ |
| Troubleshooting | https://docs.umbfy.com/content-guard/troubleshooting/ |
| FAQ | https://docs.umbfy.com/content-guard/faq/ |

## Support / Feedback

This package’s public docs and issue tracker live in **UMBFY-Packages** (public):

- Documentation: https://docs.umbfy.com/content-guard/
- Issues / bugs / suggestions: https://github.com/UMBFY/UMBFY-Packages/issues
- Reporting guide: https://docs.umbfy.com/shared/reporting-issues/

Do not post passwords, connection strings, API keys, license keys, or other secrets in public issues.

## Licence

[UMBFY Commercial Software Licence](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/LICENSE-COMMERCIAL.txt). The Basics are free on any number of production sites, including client work; the other features need a licence key. You may always read, debug and extend the source, and anything you build with it is yours. The one thing the licence does not permit is removing the licence check and redistributing that build.
