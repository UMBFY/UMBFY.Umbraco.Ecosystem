# Content Mapping suggestions (M3.10.6)

Customer-facing term: **Content Mapping**. Internal architecture remains the authoritative Semantic Mapping model (OD-09).

## What changed in 0.3.26

- Deterministic suggestion ranking with strength categories: `strong`, `moderate`, `weak`, `ambiguous`.
- Ranked alternatives when multiple properties match a role.
- Explanations based on property alias, name and editor kind — **never** statistical confidence percentages.
- Suggestions for roles that already have an explicit Property or None decision are excluded by default (`includeAlreadyDecided=false`).
- Bulk promote API `POST …/mappings/promote/bulk` skips existing scopes; never overwrites approved or None decisions.
- Block Grid main-content matches are `weak` and marked not generation-write-compatible (M4 deferred).

## Changed since: no setup needed

By the amended OD-09 (2026-12-24), a role that nobody decided about and that has exactly one strong match is mapped
automatically (`confidence: automatic`, `revision: 0`, never stored). Bulk approval is only for what is left. A mapping made
on a composition is used for every type that has the composition (`isInherited: true`; its `id` is the composition's row, so
a client must create a new mapping instead of updating it).

## API

| Endpoint | Notes |
| --- | --- |
| `GET …/mappings/suggestions?contentTypeKey=&siteRootKey=&culture=&includeAlreadyDecided=` | Returns strength, alternatives, property names, `generationWriteCompatible` |
| `POST …/mappings/promote` | Single promote (unchanged) |
| `POST …/mappings/promote/bulk` | `{ items: SemanticMappingWriteRequest[] }` → created / skipped / failures |

## Editor workflow

Nothing has to be done. To see or change what a field is for:

1. Open the document type and choose the **Content Studio** tab, or open Settings → Content Mapping for all types.
2. "Needs your choice" lists only roles that could not be settled, with a button for each field that could fit.
3. "In use" shows who set each field. Choose another field, or "Not used" to keep AI away from that role.
4. "Back to automatic" removes your own choice.
