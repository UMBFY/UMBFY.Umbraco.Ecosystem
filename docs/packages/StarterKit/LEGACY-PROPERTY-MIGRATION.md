# Legacy Property Migration

## Preserved legacy aliases

| Legacy | Structured replacement |
|---|---|
| `buttonsJson` | `buttons` (Block List) |
| `itemsJson` | `items` (Block List) |
| `mediaUrl` | `media` (Media Picker) |
| `plansJson` | `plans` (Block List) |
| `url` (button/social) | `link` (Multi URL Picker) |
| `featuresJson` | `features` (future nested list) |
| `backgroundToken` | `background` (Background Editor) |

## Adapter

`LegacyPropertyValueAdapters`:

- Prefers structured values when present
- Falls back to legacy Textarea/Textstring JSON
- Parses legacy JSON arrays safely without writing Block List payloads into the database
- Does **not** auto-convert Textarea JSON into Block List storage (Umbraco value formats differ)

Content authored only in legacy fields continues to render via adapters until editors re-save using structured fields.
