# UMBFY Content Guard for Umbraco

Know what depends on your content before you publish, change, unpublish, or delete it.

**Content Guard** adds dependency tracking, safe delete, publish guards, and content health monitoring to the Umbraco backoffice.

## Features

- **Safe Delete** — prevent accidental deletion/recycling of referenced content and media (CG-04)
- **Where Used** — see which content or media references the active item (CG-03)
- **Dependency Index** — durable reverse lookup of content dependencies (CG-02)
- **Dependency Engine** — scanner-based discovery for pickers, blocks, and structured rich text (CG-01)

## Features (Planned)

- **Publish Guard** — validate dependencies before publishing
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
      }
    }
  }
}
```

## License

MIT — see [LICENSE](../../LICENSE).
