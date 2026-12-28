# UMBFY Content Guard — quick start

Shows you where content and media are used, stops people deleting or publishing things that would break other pages,
and reports site-wide dependency health.

| | |
| --- | --- |
| NuGet | `UMBFY.Umbraco.ContentGuard` |
| Umbraco | 17.x and 18.x (`[17.0.0,19.0.0)`) |
| Backoffice | **Where Used** and **Impact** on content/media items; **Content Health** dashboard |
| Assets | `/App_Plugins/UMBFY.ContentGuard/` |

## 1. Install

```bash
dotnet add package UMBFY.Umbraco.ContentGuard
```

Restart the site so the package migration can create its index tables.

## 2. Wait for the first index build

On a site that already has content, Content Guard builds its dependency index automatically on first start.
**You do not need to re-save anything.**

While it builds, **Content Health** reports **Initializing** or **Rebuilding**, and the guards *fail closed* — they
will not claim something is safe to delete based on a half-built index. On a large site give it a few minutes.

| Index state | What it means |
| --- | --- |
| Initializing / Rebuilding | Not trustworthy yet. Guards stay cautious. |
| **Ready** | Normal operation. |
| Unhealthy / Failed | Something went wrong; the last error is recorded. Guards stay cautious. |

## 3. What your editors will see

**Where Used** — open any content or media item; the workspace view lists every item that references it, with the
property it came from, the path and the culture. Items the editor is not allowed to see are counted but not revealed.

**Safe Delete** — when someone sends a referenced item to the trash, they are warned, asked to confirm, or blocked,
depending on your policy.

**Publish Guard** — before publishing, missing, trashed, unpublished or unhealthy dependencies are reported,
including per-culture problems.

**Content Health** — a dashboard of site-wide dependency problems, with filters and paging.

**Impact** — inbound and outbound relationships with a risk rating, for understanding a change before you make it.

## 4. Choose how strict the guards are

Defaults are production-safe; change them only if you want a different policy.

```json
{
  "UMBFY": {
    "ContentGuard": {
      "Enabled": true,
      "SafeDelete": {
        "Enabled": true,
        "Policy": "RequireConfirmation",
        "ConfirmationTtlSeconds": 300,
        "VisibleTake": 25
      },
      "PublishGuard": {
        "Enabled": true,
        "Policy": "RequireConfirmation",
        "ConfirmationTtlSeconds": 300,
        "VisibleTake": 25,
        "IndexInitializationWaitSeconds": 60
      },
      "MultilingualValidation": {
        "Enabled": true,
        "RespectLanguageFallback": true
      }
    }
  }
}
```

| Policy | Behaviour |
| --- | --- |
| `Warn` | Allow it, but show what will break. |
| `RequireConfirmation` | Require an explicit, single-use confirmation. **Default.** |
| `Block` | Refuse while the item is still referenced. |

Invalid values fail at startup rather than silently: a TTL outside 30–3600 seconds, a `VisibleTake` outside 1–100, an
`IndexInitializationWaitSeconds` outside 0–600, or an unknown policy name stops the site with a configuration error.
The three feature switches are independent.

`IndexInitializationWaitSeconds` (default 60) is how long a publish waits for the dependency index to finish its
**first** build. On a fresh install the index is built in the background after the host starts, so a publish arriving
first would meet an index that has never been built and be refused as `IndexUnhealthy` with nothing an editor could
do about it. Publish Guard initialises the index and waits instead. It is an ordering fix, not a bypass: an index
error, a rebuild that does not finish in time, or a real policy verdict still refuse the publish. Set it to `0` to
keep the old immediate decision.

## 5. Which references are detected

Content Picker, media references, Multi URL Picker internal links, Rich Text internal links, and those same editors
nested inside Block Grid / Block List. Culture-specific values are handled. External URLs are not treated as internal
dependencies.

A custom or third-party property editor is **not** scanned until someone registers support for it:

```csharp
builder.AddContentGuardReferenceProvider<MyEditorReferenceProvider>();
```

See [`CUSTOM-PROPERTY-EDITOR-REFERENCES.md`](../../../src/Extensions/ContentGuard/docs/CUSTOM-PROPERTY-EDITOR-REFERENCES.md).
Until then, items referenced only by that editor look unreferenced — worth knowing before you set `Policy: "Block"`.

## Editions

| Edition | What you get |
| --- | --- |
| **Free** | **Where Used**, and Safe Delete in **Warn** mode — you always see what references an item before you change it |
| **Professional** | + Safe Delete *RequireConfirmation* / *Block*, **Publish Guard**, **Content Health**, **Impact** |
| **Agency** | + multilingual validation, custom reference providers, reporting |

On a development host (`localhost`, `*.localhost`, `*.local`, `*.test`) every feature works without a licence.

Licensing **downgrades, it never blocks**. On a Free site, a configured `Block` policy behaves as
`Warn` and Publish Guard stands down, so deleting and publishing keep working — your site is never
held hostage to a licence. Paid screens show what the feature needs and a link to the plans, rather
than an error.

Index rebuild is never licence-gated: Where Used is free and cannot work without the index. It does
require an administrator.

## Common problems

| Symptom | Cause |
| --- | --- |
| Health says *Initializing* and never changes | The rebuild failed. Check the log, then rebuild from Content Health (requires an administrator). |
| Where Used is empty for an item you know is linked | The link comes from a property editor with no scanner — see step 5. |
| "Nothing references this" but deleting still broke a page | Same cause, or the index was not Ready. Confirm the state first. |
| Lists only show the first page | Use the pager at the bottom; it has page numbers and a **Per page** choice. |

## Next

- Package reference: [`src/Extensions/ContentGuard/README.md`](../../../src/Extensions/ContentGuard/README.md)
- Custom editors: [`docs/CUSTOM-PROPERTY-EDITOR-REFERENCES.md`](../../../src/Extensions/ContentGuard/docs/CUSTOM-PROPERTY-EDITOR-REFERENCES.md)
- What changed: [`src/Extensions/ContentGuard/CHANGELOG.md`](../../../src/Extensions/ContentGuard/CHANGELOG.md)
