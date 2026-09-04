# UMBFY Content Guard for Umbraco

Know what depends on your content before you publish, change, unpublish, or delete it.

**Content Guard** adds dependency tracking, safe delete, publish guards, and content health monitoring to the Umbraco backoffice.

## Features

- **Where Used** — see which content or media references the active item (CG-03)
- **Dependency Index** — durable reverse lookup of content dependencies (CG-02)
- **Dependency Engine** — scanner-based discovery for pickers, blocks, and structured rich text (CG-01)

## Features (Planned)

- **Safe Delete** — prevent accidental deletion of referenced content
- **Publish Guard** — validate dependencies before publishing
- **Multilingual Guard** — ensure translation consistency across variants
- **Content Health** — monitor broken references and orphaned content
- **Dependency Explorer** — visualise content relationships

## Where Used

Open a content or media item in the backoffice and select the **Where Used** workspace view. Results are loaded from the dependency index (not a full tree scan), filtered by the current user's browse permissions, and include property path, culture, and publish state.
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
      "Enabled": true
    }
  }
}
```

## License

MIT — see [LICENSE](../../LICENSE).
