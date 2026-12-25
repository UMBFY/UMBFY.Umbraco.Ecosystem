using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

/// <summary>
/// Recursively extracts plain text from Umbraco Block Grid / Block List JSON (<c>contentData</c>).
/// Preserves block element key provenance; skips unknown nested editors; respects depth/item limits.
/// </summary>
public sealed class BlockKnowledgePropertyExtractor : IKnowledgePropertyExtractor
{
    private static readonly HashSet<string> TextKinds = new(StringComparer.Ordinal)
    {
        PropertyEditorKind.ShortText,
        PropertyEditorKind.LongText,
        PropertyEditorKind.RichText,
        PropertyEditorKind.MultiUrlPicker,
    };

    public IReadOnlySet<string> SupportedKinds { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        PropertyEditorKind.BlockGrid,
        PropertyEditorKind.BlockList,
    };

    public IReadOnlyList<KnowledgeExtractedFragment> Extract(KnowledgePropertyExtractionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.RawValue))
            return [];

        try
        {
            using JsonDocument doc = JsonDocument.Parse(context.RawValue);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return
                [
                    new KnowledgeExtractedFragment
                    {
                        PropertyAlias = context.PropertyAlias,
                        SemanticRole = context.SemanticRole,
                        Text = string.Empty,
                        Status = KnowledgeItemExtractionStatus.SkippedUnsupported,
                        SkipReason = "Block editor value is not a JSON object.",
                    },
                ];
            }

            if (!doc.RootElement.TryGetProperty("contentData", out JsonElement contentData)
                || contentData.ValueKind != JsonValueKind.Array)
            {
                return
                [
                    new KnowledgeExtractedFragment
                    {
                        PropertyAlias = context.PropertyAlias,
                        SemanticRole = context.SemanticRole,
                        Text = string.Empty,
                        Status = KnowledgeItemExtractionStatus.SkippedUnsupported,
                        SkipReason = "Block editor value has no contentData array.",
                    },
                ];
            }

            var fragments = new List<KnowledgeExtractedFragment>();
            int itemsSeen = 0;
            foreach (JsonElement block in contentData.EnumerateArray())
            {
                if (itemsSeen >= context.MaxBlockItemsPerProperty)
                {
                    fragments.Add(new KnowledgeExtractedFragment
                    {
                        PropertyAlias = context.PropertyAlias,
                        SemanticRole = context.SemanticRole,
                        Text = string.Empty,
                        Status = KnowledgeItemExtractionStatus.Truncated,
                        SkipReason = "Block item limit reached.",
                    });
                    break;
                }

                itemsSeen++;
                ExtractBlock(block, context, depth: 1, fragments);
            }

            return fragments;
        }
        catch (JsonException)
        {
            return
            [
                new KnowledgeExtractedFragment
                {
                    PropertyAlias = context.PropertyAlias,
                    SemanticRole = context.SemanticRole,
                    Text = string.Empty,
                    Status = KnowledgeItemExtractionStatus.Failed,
                    SkipReason = "Block editor JSON could not be parsed.",
                },
            ];
        }
    }

    private static void ExtractBlock(
        JsonElement block,
        KnowledgePropertyExtractionContext context,
        int depth,
        List<KnowledgeExtractedFragment> fragments)
    {
        if (block.ValueKind != JsonValueKind.Object)
            return;

        if (depth > context.MaxBlockNestingDepth)
        {
            fragments.Add(new KnowledgeExtractedFragment
            {
                PropertyAlias = context.PropertyAlias,
                SemanticRole = context.SemanticRole,
                Text = string.Empty,
                Status = KnowledgeItemExtractionStatus.Truncated,
                SkipReason = "Block nesting depth limit reached.",
            });
            return;
        }

        Guid elementKey = ReadElementKey(block);
        Guid contentTypeKey = ReadGuid(block, "contentTypeKey") ?? Guid.Empty;

        // Umbraco 15+/17/18 Block Grid contentData entries use a `values` array
        // ({ alias, value, editorAlias, culture, segment }) instead of flat property bags.
        if (block.TryGetProperty("values", out JsonElement valuesElement)
            && valuesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement entry in valuesElement.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object)
                    continue;
                if (!entry.TryGetProperty("alias", out JsonElement aliasElement)
                    || aliasElement.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                string propertyAlias = aliasElement.GetString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(propertyAlias))
                    continue;

                PropertyCapability? capability = contentTypeKey == Guid.Empty
                    ? null
                    : context.ResolveElementProperty(contentTypeKey, propertyAlias);

                string? entryCulture = ReadOptionalString(entry, "culture");
                string? entrySegment = ReadOptionalString(entry, "segment");
                if (!IncludeValuesEntry(entryCulture, entrySegment, context, capability))
                    continue;

                JsonElement valueElement = entry.TryGetProperty("value", out JsonElement ve)
                    ? ve
                    : default;
                ExtractBlockProperty(
                    propertyAlias,
                    valueElement,
                    contentTypeKey,
                    elementKey,
                    context,
                    depth,
                    fragments);
            }

            return;
        }

        foreach (JsonProperty property in block.EnumerateObject())
        {
            if (IsReservedBlockProperty(property.Name))
                continue;

            ExtractBlockProperty(
                property.Name,
                property.Value,
                contentTypeKey,
                elementKey,
                context,
                depth,
                fragments);
        }
    }

    private static void ExtractBlockProperty(
        string propertyAlias,
        JsonElement valueElement,
        Guid contentTypeKey,
        Guid elementKey,
        KnowledgePropertyExtractionContext context,
        int depth,
        List<KnowledgeExtractedFragment> fragments)
    {
        PropertyCapability? capability = contentTypeKey == Guid.Empty
            ? null
            : context.ResolveElementProperty(contentTypeKey, propertyAlias);

        if (capability is null || !capability.Supported || !TextKinds.Contains(capability.Kind))
        {
            if (capability is not null
                && capability.Kind is PropertyEditorKind.BlockGrid or PropertyEditorKind.BlockList)
            {
                if (valueElement.ValueKind is JsonValueKind.String or JsonValueKind.Object)
                {
                    string raw = valueElement.ValueKind == JsonValueKind.String
                        ? valueElement.GetString() ?? string.Empty
                        : valueElement.GetRawText();
                    ExtractNestedBlocks(raw, context, depth + 1, fragments, propertyAlias);
                }
                else
                {
                    fragments.Add(Skip(context, propertyAlias, elementKey,
                        $"Nested editor '{capability.Kind}' skipped."));
                }
            }
            else if (capability is not null)
            {
                fragments.Add(Skip(context, propertyAlias, elementKey,
                    capability.UnsupportedReason
                    ?? $"Editor kind '{capability.Kind}' is not supported inside blocks."));
            }

            return;
        }

        string? rawValue = NormalizeBlockPropertyRawValue(valueElement, capability.Kind);

        var nestedContext = new KnowledgePropertyExtractionContext
        {
            ContentKey = context.ContentKey,
            ContentTypeKey = contentTypeKey == Guid.Empty ? context.ContentTypeKey : contentTypeKey,
            PropertyAlias = propertyAlias,
            EditorKind = capability.Kind,
            RawValue = rawValue,
            Culture = context.Culture,
            Segment = context.Segment,
            SourceRevision = context.SourceRevision,
            SemanticRole = null, // nested block properties are unclassified unless top-level mapped
            MaxTextLength = context.MaxTextLength,
            MaxBlockNestingDepth = context.MaxBlockNestingDepth,
            MaxBlockItemsPerProperty = context.MaxBlockItemsPerProperty,
            ResolveElementProperty = context.ResolveElementProperty,
        };

        IReadOnlyList<KnowledgeExtractedFragment> extracted = capability.Kind switch
        {
            PropertyEditorKind.RichText => new RichTextKnowledgePropertyExtractor().Extract(nestedContext),
            PropertyEditorKind.MultiUrlPicker => new MultiUrlPickerKnowledgePropertyExtractor().Extract(nestedContext),
            PropertyEditorKind.LongText => new LongTextKnowledgePropertyExtractor().Extract(nestedContext),
            _ => new ShortTextKnowledgePropertyExtractor().Extract(nestedContext),
        };

        foreach (KnowledgeExtractedFragment fragment in extracted)
        {
            fragments.Add(new KnowledgeExtractedFragment
            {
                PropertyAlias = $"{context.PropertyAlias}/{propertyAlias}",
                BlockElementKey = elementKey,
                SemanticRole = fragment.SemanticRole,
                Text = fragment.Text,
                Status = fragment.Status,
                SkipReason = fragment.SkipReason,
            });
        }
    }

    /// <summary>
    /// Coerces Block Grid property JSON into the string form nested extractors expect.
    /// Rich text on Umbraco 15+ is often <c>{ "markup": "&lt;p&gt;…&lt;/p&gt;", "blocks": … }</c>.
    /// </summary>
    private static string? NormalizeBlockPropertyRawValue(JsonElement valueElement, string editorKind)
    {
        if (valueElement.ValueKind == JsonValueKind.Undefined || valueElement.ValueKind == JsonValueKind.Null)
            return null;

        if (valueElement.ValueKind == JsonValueKind.String)
            return valueElement.GetString();

        if (valueElement.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
            return valueElement.ToString();

        if (editorKind == PropertyEditorKind.RichText
            && valueElement.ValueKind == JsonValueKind.Object
            && valueElement.TryGetProperty("markup", out JsonElement markup)
            && markup.ValueKind == JsonValueKind.String)
        {
            return markup.GetString();
        }

        if (valueElement.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
            return valueElement.GetRawText();

        return null;
    }

    private static void ExtractNestedBlocks(
        string raw,
        KnowledgePropertyExtractionContext context,
        int depth,
        List<KnowledgeExtractedFragment> fragments,
        string propertyAlias)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return;

        try
        {
            using JsonDocument doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("contentData", out JsonElement contentData)
                || contentData.ValueKind != JsonValueKind.Array)
            {
                fragments.Add(Skip(context, propertyAlias, Guid.Empty, "Nested block value has no contentData."));
                return;
            }

            int items = 0;
            foreach (JsonElement block in contentData.EnumerateArray())
            {
                if (items >= context.MaxBlockItemsPerProperty)
                {
                    fragments.Add(new KnowledgeExtractedFragment
                    {
                        PropertyAlias = propertyAlias,
                        Text = string.Empty,
                        Status = KnowledgeItemExtractionStatus.Truncated,
                        SkipReason = "Nested block item limit reached.",
                    });
                    break;
                }

                items++;
                ExtractBlock(block, context, depth, fragments);
            }
        }
        catch (JsonException)
        {
            fragments.Add(new KnowledgeExtractedFragment
            {
                PropertyAlias = propertyAlias,
                Text = string.Empty,
                Status = KnowledgeItemExtractionStatus.Failed,
                SkipReason = "Nested block JSON could not be parsed.",
            });
        }
    }

    private static KnowledgeExtractedFragment Skip(
        KnowledgePropertyExtractionContext context,
        string propertyAlias,
        Guid blockElementKey,
        string reason) =>
        new()
        {
            PropertyAlias = $"{context.PropertyAlias}/{propertyAlias}",
            BlockElementKey = blockElementKey,
            Text = string.Empty,
            Status = KnowledgeItemExtractionStatus.SkippedUnsupported,
            SkipReason = reason,
        };

    /// <summary>
    /// Culture/segment isolation for Umbraco <c>values[]</c> entries using
    /// <see cref="PropertyCapability.Variations"/> when available.
    /// Culture-variant properties never contribute both an invariant and a culture-specific value
    /// for the same extraction. Non-default segments are skipped unless requested.
    /// </summary>
    internal static bool IncludeValuesEntry(
        string? entryCulture,
        string? entrySegment,
        KnowledgePropertyExtractionContext context,
        PropertyCapability? capability)
    {
        string? requestCulture = string.IsNullOrWhiteSpace(context.Culture) ? null : context.Culture.Trim();
        string? requestSegment = string.IsNullOrWhiteSpace(context.Segment) ? null : context.Segment.Trim();
        string? culture = string.IsNullOrWhiteSpace(entryCulture) ? null : entryCulture.Trim();
        string? segment = string.IsNullOrWhiteSpace(entrySegment) ? null : entrySegment.Trim();

        bool? variesByCulture = CapabilityVariesByCulture(capability);
        bool? variesBySegment = CapabilityVariesBySegment(capability);

        if (variesBySegment is true)
        {
            if (!string.Equals(segment, requestSegment, StringComparison.OrdinalIgnoreCase))
                return false;
        }
        else if (variesBySegment is false)
        {
            // Invariant-for-segment properties only contribute the default (null) segment entry.
            if (segment is not null)
                return false;
            if (requestSegment is not null)
                return false;
        }
        else if (!string.Equals(segment, requestSegment, StringComparison.OrdinalIgnoreCase))
        {
            // Unknown variance: keep prior segment isolation (exact match including both-null).
            return false;
        }

        if (variesByCulture is true)
        {
            // Culture-variant property: never take the invariant-coded entry for a culture request.
            if (culture is null)
                return false;
            if (requestCulture is null)
                return false;
            return string.Equals(culture, requestCulture, StringComparison.OrdinalIgnoreCase);
        }

        if (variesByCulture is false)
        {
            // Invariant property: only the invariant-coded entry is valid.
            return culture is null;
        }

        // Unknown variance: include invariant entries; culture-specific only when cultures match.
        if (culture is null)
            return true;

        if (requestCulture is null)
            return false;

        return string.Equals(culture, requestCulture, StringComparison.OrdinalIgnoreCase);
    }

    internal static bool? CapabilityVariesByCulture(PropertyCapability? capability)
    {
        if (capability?.Variations is null)
            return null;

        string variations = capability.Variations.Trim();
        if (variations.Length == 0)
            return null;

        if (string.Equals(variations, "Nothing", StringComparison.OrdinalIgnoreCase))
            return false;

        return variations.Contains("Culture", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool? CapabilityVariesBySegment(PropertyCapability? capability)
    {
        if (capability?.Variations is null)
            return null;

        string variations = capability.Variations.Trim();
        if (variations.Length == 0)
            return null;

        if (string.Equals(variations, "Nothing", StringComparison.OrdinalIgnoreCase))
            return false;

        return variations.Contains("Segment", StringComparison.OrdinalIgnoreCase);
    }

    private static string? ReadOptionalString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String)
            return null;
        string? text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static bool IsReservedBlockProperty(string name) =>
        name is "udi" or "key" or "contentTypeKey" or "contentTypeAlias"
            or "settingsData" or "layout" or "$type" or "contentUdi" or "settingsUdi"
            or "values" or "expose" or "contentKey" or "settingsKey"
            or "areas" or "columnSpan" or "rowSpan";

    private static Guid ReadElementKey(JsonElement block)
    {
        Guid? fromKey = ReadGuid(block, "key");
        if (fromKey is Guid key && key != Guid.Empty)
            return key;

        string? udi = null;
        if (block.TryGetProperty("udi", out JsonElement udiEl) && udiEl.ValueKind == JsonValueKind.String)
            udi = udiEl.GetString();
        else if (block.TryGetProperty("contentUdi", out JsonElement contentUdi) && contentUdi.ValueKind == JsonValueKind.String)
            udi = contentUdi.GetString();

        if (string.IsNullOrWhiteSpace(udi))
            return Guid.Empty;

        // umb://element/{guid} or umb://document/{guid}
        int slash = udi.LastIndexOf('/');
        if (slash < 0 || slash == udi.Length - 1)
            return Guid.Empty;
        return Guid.TryParse(udi[(slash + 1)..], out Guid parsed) ? parsed : Guid.Empty;
    }

    private static Guid? ReadGuid(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
            return null;
        if (value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out Guid parsed))
            return parsed;
        return null;
    }
}
