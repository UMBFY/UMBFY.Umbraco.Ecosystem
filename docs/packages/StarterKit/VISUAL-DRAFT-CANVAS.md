# Visual Draft Canvas (SK-VE-01)

## Lifecycle

1. Open Visual Edit → `VisualDraftStore` clones Block Grid content/settings.
2. Edits update the store → immediate `umbfy-visual-patch` + debounced `draft-render/block`.
3. Canvas is an isolated `iframe[srcdoc]` document (Starter Kit CSS + theme stylesheet).
4. **Apply** → `setContentPropertyValue` / `setSettingsPropertyValue` on the parent block entry.
5. **Cancel / Close / Escape** → confirm if dirty → discard store (parent draft untouched).

No database writes occur during preview.

## Draft render API

`POST /umbraco/management/api/v1/umbfy/starter-kit/draft-render/block`

- Auth: Content section + `IThemeAuthorizationService.CanRead`.
- Allowed aliases only (Hero + listed marketing types).
- Payload size capped; RTE sanitized; responses `Cache-Control: no-store`.

## Immediate vs server

| Change | Path |
| --- | --- |
| Heading text / eyebrow / description HTML | Client patch into canvas DOM |
| Variant / media / structural | Server draft render → replace `srcdoc` |

## Security

- Parent→iframe messages require `e.source === parent`.
- Client `postToPreview` uses frame origin or `window.location.origin` (srcdoc), not open `*`.
