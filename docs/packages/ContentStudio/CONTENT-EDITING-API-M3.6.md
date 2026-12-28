# Content-editing API spike evidence (M3.6)

> Package **0.3.8**. Confirmed against NuGet **Umbraco.Cms.Core 17.6.2** and **18.1.1** (XML + reflection on
> `IContentEditingService` / `ContentUpdateModel` / `PropertyValueModel`).

> **Superseded for the draft writer.** `UpdateAsync` treats the list of properties as complete: a property that is left out
> is emptied, and a property that is filled in from storage is read as an *editor* value. Those two forms differ for
> pickers, links and blocks, so content pickers (header, footer, theme and settings of a page) were lost.
> `UmbracoContentStudioDraftWriter` now loads the page, converts the accepted values with the value editor of their own
> data type, and saves with `IContentService.Save`. Everything else keeps the stored value. `DraftWriterHostTests` covers
> this on a real site. New pages are still created with `IContentEditingService`.

## API choice

| Channel | Surface | Result |
| --- | --- | --- |
| Umbraco 17.6.2 | `IContentEditingService.UpdateAsync(Guid contentKey, ContentUpdateModel, Guid userKey)` | Present; returns `Attempt<ContentUpdateResult, ContentEditingOperationStatus>` |
| Umbraco 18.1.1 | Same signature | Present; identical public contract |

`ContentUpdateModel` inherits `ContentEditingModelBase.Properties` (`IEnumerable<PropertyValueModel>`) and
`Variants`. Each `PropertyValueModel` exposes `Alias`, `Value`, `Culture`, `Segment`.

**Production writer:** `UmbracoContentStudioDraftWriter` builds a `ContentUpdateModel` containing **only** accepted
property aliases, then ensures `Variants` includes the required invariant (or culture) name entry before
`UpdateAsync` (Umbraco 17.6+/18 ContentEditingService rejects updates that omit Variants with
`ContentTypeCultureVarianceMismatch`). Unit tests may substitute `IContentStudioDraftWriter`.

## Draft-only proof

- Apply/revert path calls **only** `UpdateAsync`.
- Package sources in the apply path must not reference publish/schedule/unpublish APIs (enforced by
  `DraftOnlySafetyTests`).
- Controllers never expose publish verbs.
- A published page becomes “published with pending changes” exactly as a normal backoffice draft edit would.

## Invariant vs culture variants

| Case | Behaviour |
| --- | --- |
| Invariant property | `PropertyValueModel.Culture` / proposal culture empty → `null` culture on the update model |
| Culture-variant property | `Culture` set from the proposal/item culture (e.g. `en`) |
| Segment | Passed through when present; empty → `null` |

Apply is scoped to one document + one culture on the proposal. Unrelated properties are omitted from
`ContentUpdateModel` and therefore preserved.

## Transaction / recovery honesty

Umbraco content updates and package bookkeeping (apply rows + proposal state) are **not** claimed as a single shared
database transaction spanning both systems unless wrapped and proven with `ICoreScopeProvider` encompassing both and
covered by fault-injection tests.

Current design:

1. Unique insert of an `InProgress` apply row (idempotency / scope uniqueness) — concurrency gate.
2. Draft `UpdateAsync`.
3. Conditional proposal `Applied` update + apply completion + audit.

If step 2 fails → proposal remains unapplied; apply outcome `Failed`.
If step 2 succeeds and step 3 fails → outcome `BookkeepingIncomplete` (never reported as unapplied). Surfaces audit
recovery flag; UI warns the editor that the draft may already hold applied values.
