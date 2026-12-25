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

## AI for the unclear fields

Where names are not clear enough, somebody with access to Settings can press **Let AI choose**, for one page type or for all
of them. It is a background job (`field-mapping`), because OD-13 allows no AI call inside a request.

- It is asked only about roles that nobody decided and that have an unused field Content Studio can write. A clear match,
  a person's decision and "Not used" are never offered, and a decision made while the AI is thinking wins.
- It gets the names, aliases, help texts and kinds of fields and the names of page types. **No content.** The connection
  needs consent for the `semantic-guidance` category. The first connection that is ready and allowed is used.
- It answers with ids of offered fields. Any other answer counts as "no field". Each field is used for one role.
- A choice is stored at once as a normal mapping with `source: Ai`, and can be changed or undone like any other. Text
  written into the field is still reviewed first. When a person changes the choice, it becomes theirs (`source: Explicit`).
- "No field fits" stores nothing. A run that could not reach every page type says so, and the next
  one continues where it stopped.
- Blocks need no mapping, so they are not part of it.

## API

| Endpoint | Notes |
| --- | --- |
| `GET …/mappings/suggestions?contentTypeKey=&siteRootKey=&culture=&includeAlreadyDecided=` | Returns strength, alternatives, property names, `generationWriteCompatible` |
| `POST …/mappings/promote` | Single promote (unchanged) |
| `POST …/mappings/promote/bulk` | `{ items: SemanticMappingWriteRequest[] }` → created / skipped / failures |
| `GET …/mappings/ai?contentTypeKey=` | Open page types, the connection that would be used, a running job, or why AI cannot be used |
| `POST …/mappings/ai` | `{ contentTypeKey?, requestId }` → job. Also needs the policy for creating generation jobs |
| `GET …/mappings/ai/{jobId}` | State and the chosen fields |

## Editor workflow

Nothing has to be done. To see or change what a field is for:

1. Open the document type and choose the **Content Studio** tab, or open Settings → Content Mapping for all types.
2. "Needs your choice" lists only roles that could not be settled, with a button for each field that could fit.
   Or press **Let AI choose** and let AI settle them.
3. "In use" shows who set each field. Choose another field, or "Not used" to keep AI away from that role.
4. "Back to automatic" removes your own choice.
