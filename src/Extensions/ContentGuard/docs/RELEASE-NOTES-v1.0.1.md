# UMBFY Content Guard 1.0.1

Critical publishing / indexing reliability patch.

## Root cause

Persisted Multi URL Picker JSON can contain `"unique": null`. Calling `JsonElement.GetString()` / `TryGetGuid()` on a `Null` token throws:

`System.InvalidOperationException: The requested operation requires an element of type 'String', but the target element has type 'Null'.`

Stack: `MultiUrlPickerScanner.TryGetGuidProperty` → `ParseLinks` → `Scan` → `DependencyEngine.ScanProperty`.

The same class of defect existed for Rich Text TipTap attrs (`unique` / `mediaKey` null) via `JsonElement.TryGetGuid`.

## Publishing relationship

- Dependency scanning for index maintenance runs on **ContentSaved** / **MediaSaved** (after save), not inside Publish Guard evaluation.
- Scanner exceptions are isolated by `DependencyEngine` and index handlers; they **do not** cancel Umbraco save/publish.
- Publish Guard only cancels publish for configured policy decisions (including intentional fail-closed when the dependency index is unhealthy).
- Sites on **1.0.0** without this patch can still log the null-GUID exception during save/rebuild; upgrade to **1.0.1**.

## Fixes

- Multi URL Picker: require `JsonValueKind.String` before reading GUID fields.
- Rich Text / Media Picker: reject null / wrong token kinds without throwing.
- Index handlers: one retry on failed update; failures never propagate to cancel save/publish.
- Publish Guard lifecycle: unexpected evaluation exceptions fail closed without escaping the handler.

## Upgrade

1. Install `UMBFY.Umbraco.ContentGuard` **1.0.1**.
2. Rebuild the dependency index from Content Health if diagnostics show prior indexing failures.
3. Confirm publish succeeds for content that previously logged the null-GUID exception.

## Residual risks

- Incomplete edges may remain until rebuild if prior scans skipped Multi URL properties after exceptions.
- Publish Guard still blocks publish when the index is unhealthy (intended fail-closed). Recover via Content Health rebuild.
