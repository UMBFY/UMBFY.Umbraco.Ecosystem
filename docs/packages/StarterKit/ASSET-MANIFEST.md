# Asset manifest

Schema: `umbfy.starterkit.theme-asset-manifest/1` (`schemaVersion: 1`).

## Sample

```json
{
  "schemaVersion": 1,
  "siteScopeId": "site:default",
  "themeId": "umbfy.theme.neutral",
  "revisionId": "11111111-1111-1111-1111-111111111111",
  "compilerVersion": "1",
  "contentHash": "ab12…",
  "relativePath": "themes/umbfy-theme.ab12cd34ef567890.css",
  "byteLength": 12345,
  "contentType": "text/css",
  "createdUtc": "2026-10-09T00:00:00Z",
  "integrity": "sha256-…",
  "publicationState": "active",
  "assets": [
    { "type": "theme-css", "path": "themes/umbfy-theme.ab12cd34ef567890.css", "contentType": "text/css" }
  ],
  "diagnostics": ["tokens-generated", "button-presets:5"]
}
```

Public manifests never contain credentials. Active pointers are queryable without recompilation.
