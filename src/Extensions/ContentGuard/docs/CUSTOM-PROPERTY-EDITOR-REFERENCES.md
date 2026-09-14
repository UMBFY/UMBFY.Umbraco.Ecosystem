# Content Guard: custom property editor references

Content Guard discovers Umbraco content/media dependencies for Where Used, Safe Delete, and Publish Guard.

## Automatic support

For **unknown / third-party / custom** property editors, Content Guard's generic reference providers automatically recognize:

- Umbraco UDIs: `umb://document/{guid}`, `umb://media/{guid}`
- High-confidence JSON fields: `contentKey`, `documentKey`, `mediaKey`, `contentUdi`, `mediaUdi` (and nested paths)

Automatic discovery is **conservative**. Random business GUIDs (for example `transactionId`, `correlationId`, `requestId`) are **not** indexed even when they coincide with real content keys.

Built-in editors (Content Picker, Media Picker, Multi URL Picker, Block List/Grid, Rich Text, etc.) continue to use specialized scanners.

## Explicit custom provider

When your editor stores proprietary identities, register a provider:

```csharp
using UMBFY.Umbraco.ContentGuard.DependencyInjection;
using UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed class ProductPickerReferenceProvider : IContentGuardReferenceProvider
{
    public int Priority => ContentGuardReferencePriorities.Custom; // >= 1000
    public string Alias => "Acme.ProductPicker";

    public bool CanHandle(PropertyReferenceContext context) =>
        context.PropertyEditorAlias == "Acme.ProductPicker";

    public ReferenceProviderResult Extract(PropertyReferenceContext context)
    {
        // Map proprietary storage to ReferenceCandidate values, then return Complete
        // so generic fallback does not invent duplicate edges.
        return ReferenceProviderResult.Complete(candidates);
    }
}

// Composer / startup:
services.AddContentGuardReferenceProvider<ProductPickerReferenceProvider>();
```

Returning `Complete` stops lower-priority providers for that property.

## Limitations

Content Guard cannot safely infer opaque proprietary values such as `{ "target": "ABC123" }` without an explicit provider that defines what `ABC123` means.

## Rebuild diagnostics note

Index rebuild `Failed` / `SourcesFailed` counts **content-source indexing failures**. Per-property scanner/provider parse issues are logged and recorded as diagnostics; they do not increment `Failed`.
