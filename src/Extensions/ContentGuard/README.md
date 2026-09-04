# UMBFY Content Guard for Umbraco

Know what depends on your content before you publish, change, unpublish, or delete it.

**Content Guard** adds dependency tracking, safe delete, publish guards, and content health monitoring to the Umbraco backoffice.

## Features

- **Publish Guard** — block or confirm publishing when outbound dependencies are missing, trashed, or unpublished (CG-05)
- **Safe Delete** — prevent accidental deletion/recycling of referenced content and media (CG-04)
- **Where Used** — see which content or media references the active item (CG-03)
- **Dependency Index** — durable reverse lookup of content dependencies (CG-02)
- **Dependency Engine** — scanner-based discovery for pickers, blocks, and structured rich text (CG-01)

## Features (Planned)

- **Multilingual Guard** — ensure translation consistency across variants
- **Content Health** — monitor broken references and orphaned content
- **Dependency Explorer** — visualise content relationships

## Where Used

Open a content or media item in the backoffice and select the **Where Used** workspace view. Results are loaded from the dependency index (not a full tree scan), filtered by the current user's browse permissions, and include property path, culture, and publish state.

## Safe Delete

Trash and permanent delete operations are evaluated against the dependency index on the server. Policy modes:

- `Warn` — allow deletion with impact information
- `RequireConfirmation` — require a server-issued confirmation tied to the current dependency fingerprint
- `Block` — refuse deletion while references exist

Unauthorized references still participate in enforcement but are never disclosed in the UI.

## Publish Guard

Publishing is evaluated against outbound indexed dependencies and target state (missing, trashed, unpublished content references). The same policy modes as Safe Delete apply, configured independently under `PublishGuard`. Confirmation tickets are operation-bound so a Safe Delete confirmation cannot authorize publish.

Server-side enforcement hooks `ContentPublishingNotification` and `ContentSendingToPublishNotification`. Scheduled publishing enters the ContentService publish pipeline via `PerformScheduledPublish`, which raises the same cancelable `ContentPublishingNotification` (no separate scheduled-publish notification exists in Umbraco 17/18). Culture lists are not exposed on that notification, so lifecycle evaluation uses all outbound indexed edges (fail-safe).

## Compatibility

| Umbraco | Supported |
|---------|-----------|
| 17.x    | ✅        |
| 18.x    | ✅        |

## Installation

```bash
dotnet add package UMBFY.Umbraco.ContentGuard
```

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
      }
    }
  }
}
```

## License

MIT — see [LICENSE](../../LICENSE).
