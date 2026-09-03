# UMBFY Content Guard for Umbraco

Know what depends on your content before you publish, change, unpublish, or delete it.

**Content Guard** adds dependency tracking, safe delete, publish guards, and content health monitoring to the Umbraco backoffice.

## Features (Planned)

- **Where Used** — see which content references a document before editing it
- **Safe Delete** — prevent accidental deletion of referenced content
- **Publish Guard** — validate dependencies before publishing
- **Multilingual Guard** — ensure translation consistency across variants
- **Content Health** — monitor broken references and orphaned content
- **Dependency Explorer** — visualise content relationships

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
