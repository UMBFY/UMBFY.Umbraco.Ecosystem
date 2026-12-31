# INQ-08A — Native form picker

Owner approval: 2026-12-31. Independent of Starter Kit; no new persistence or permission keys.

## Configure a property

1. In Umbraco Settings, create a data type using **Inqivo Form Picker** (UI alias `UMBFY.Inqivo.PropertyEditorUi.FormPicker`, schema `Umbraco.Plain.String`).
2. Add it as an optional property on a page document type (for example, alias `inqivoForm`).
3. In the native Content workspace, choose a published form from the sidebar and save/publish the page normally. A new child document can use its persisted parent context; save a new top-level website before selecting.

The picker also supports native Block Grid sidebars: the block manager resolves its owning document and parent contexts from the original property editor. It never treats the element key or the current browser URL as an authorized document identifier. Without a resolvable document context it remains disabled.

The saved value is a canonical single GUID string, not a snapshot, version number, title or submission data. Removing a placement requires a native confirmation dialog and never deletes the form or its records.

## Render independently (Razor)

Use the existing public renderer. The property must be read from the actual current published page. Include the existing public stylesheet once and use a stable unique instance name per placement.

```cshtml
@if (Guid.TryParseExact(Model.Value<string>("inqivoForm"), "D", out var formId))
{
    @await Component.InvokeAsync("InqivoForm", new { formId, instance = "main-form" })
}
```

For a second property, use a different stable instance name. Do not substitute a preview, query-string or client-supplied site root in production code. See [public form contract](PUBLIC-FORMS.md) for the existing antiforgery, submission, caching and deployment requirements.

## Security and access

- Native authenticated, approved, unlocked content editor; Content section, whole-site-root start-node scope and native Browse on the root and target, plus Update on a persisted document or New on an existing parent. Subtree-only editors do not receive site-wide catalogue access.
- Server resolves the current root from a live document/parent path and checks permission before and after reading; client cannot pass a root selector. No Inqivo section, management, workflow, submission or deletion permission is required or granted.
- Two versioned authenticated no-store POST routes: `/umbraco/management/api/v1/umbfy/inqivo/form-picker/search` and `/resolve`. The body contains exactly one documentKey/parentKey (the other null), bounded search and pagination or the chosen formId. Only valid current published identity/name pairs are returned.
- Site-scoped, non-archived, valid immutable publications only; unpublished drafts, unpublished names, historical versions, foreign forms and corrupted definitions are excluded. The selection is validated server-side before committing the editor value; the renderer independently revalidates the real page site and current publication on every render/submit.
- The underlying plain-string schema permits native programmatic content writes: this milestone does not add a global content-save validator. If a GUID is edited outside the picker, or is archived, moved out of scope or missing, the renderer fails closed and the editor shows a generic unavailable selection. No invisible replacement/fallback is performed.
- No public listing/read API, no workflow delivery, scheduling, retention or automatic contact merging. Starter Kit integration is optional; see [INQ-08B](STARTER-KIT-INTEGRATION.md).

## Validation

Unit tests cover strict client context/value and safe API requests. Host tests cover native permissions without Inqivo access, foreign/subtree and readonly denial, published vs draft/archived/corrupt selection and literal search/paging. The opt-in disposable CI host registers two picker properties on a synthetic page and exercises real content editor selection, publication, separate public placements, submission and archived-reference behavior; it changes no production document type.
