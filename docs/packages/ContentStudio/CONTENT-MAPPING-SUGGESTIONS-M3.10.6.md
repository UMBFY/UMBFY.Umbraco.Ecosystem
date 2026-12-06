# Content Mapping suggestions (M3.10.6)

Customer-facing term: **Content Mapping**. Internal architecture remains the authoritative Semantic Mapping model (OD-09).

## What changed in 0.3.26

- Deterministic suggestion ranking with strength categories: `strong`, `moderate`, `weak`, `ambiguous`.
- Ranked alternatives when multiple properties match a role.
- Explanations based on property alias, name and editor kind — **never** statistical confidence percentages.
- Suggestions for roles that already have an explicit Property or None decision are excluded by default (`includeAlreadyDecided=false`).
- Bulk promote API `POST …/mappings/promote/bulk` skips existing scopes; never overwrites approved or None decisions.
- Composition-inherited mappings inform health/read but are **not** write-eligible until approved on the consuming document type.
- Block Grid main-content matches are `weak` and marked not generation-write-compatible (M4 deferred).

## API

| Endpoint | Notes |
| --- | --- |
| `GET …/mappings/suggestions?contentTypeKey=&siteRootKey=&culture=&includeAlreadyDecided=` | Returns strength, alternatives, property names, `generationWriteCompatible` |
| `POST …/mappings/promote` | Single promote (unchanged) |
| `POST …/mappings/promote/bulk` | `{ items: SemanticMappingWriteRequest[] }` → created / skipped / failures |

## Editor workflow

1. Open Settings → Content Mapping.
2. Select a document type (and website/culture when scoped).
3. Review suggested roles with strength and alternatives.
4. Approve individually or bulk-approve eligible generation-compatible suggestions.
5. Explicit None remains a first-class decision and blocks further suggestions for that role.
