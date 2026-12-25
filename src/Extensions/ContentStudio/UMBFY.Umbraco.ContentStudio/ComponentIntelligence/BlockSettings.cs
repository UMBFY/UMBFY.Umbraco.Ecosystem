using System.Globalization;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

public static class BlockSettingSources
{
    /// <summary>Content Studio works it out from the block itself.</summary>
    public const string Automatic = "automatic";
    public const string You = "you";
    public const string Ai = "ai";
}

/// <summary>A decision about one field of a block. Anything left out stays automatic.</summary>
/// <param name="PropertyKey">The field. Its key stays the same when the field is renamed.</param>
/// <param name="Use">One of the <see cref="ComponentPropertyIntelligence.Uses"/> of the field, or null.</param>
/// <param name="Note">What AI should know about this field. Null uses the field's own help text.</param>
public sealed record BlockFieldSetting(Guid PropertyKey, string? Use, string? Note);

public sealed class BlockSettingsWriteRequest
{
    /// <summary>One of <see cref="ComponentPurposeIds.All"/>, or null to let Content Studio work it out.</summary>
    public string? PurposeId { get; set; }

    /// <summary>False keeps AI from adding this block to a page. Text in blocks that are on a page already is not affected.</summary>
    public bool AiMayUse { get; set; } = true;

    public IReadOnlyList<BlockFieldSetting> Fields { get; set; } = [];

    /// <summary>The <see cref="ComponentIntelligenceEntry.SettingsRevision"/> that was changed. 0 when there were no settings yet.</summary>
    public int ExpectedRevision { get; set; }
}

/// <summary>Puts the stored decisions on top of what Content Studio worked out from the schema.</summary>
internal static class BlockSettings
{
    public const int MaxNoteLength = 500;

    /// <summary>Changes whenever a stored decision does.</summary>
    public static string Stamp(IReadOnlyList<BlockSettingsDto> rows) =>
        string.Join('|', rows.Select(r => string.Create(CultureInfo.InvariantCulture, $"{r.ContentTypeKey:N}:{r.Revision}:{r.UpdatedUtc.Ticks}")));

    public static ComponentIntelligenceCatalogue Apply(ComponentIntelligenceCatalogue catalogue, IReadOnlyList<BlockSettingsDto> rows)
    {
        Dictionary<Guid, BlockSettingsDto> byKey = rows.ToDictionary(r => r.ContentTypeKey);
        ComponentIntelligenceCatalogue decided = catalogue with
        {
            ElementTypes = [.. catalogue.ElementTypes.Select(e => byKey.TryGetValue(e.Key, out BlockSettingsDto? row) ? Apply(e, row) : e)],
        };

        // One block can stand in the list of another, so who fills a field is worked out again for all of them.
        return decided with { ElementTypes = [.. decided.ElementTypes.Select(e => BlockFieldFiller.Describe(e, decided))] };
    }

    public static IReadOnlyList<BlockFieldSetting> ReadFields(string? json)
    {
        try
        {
            return JsonSerializer.Deserialize<BlockFieldSetting[]>(string.IsNullOrWhiteSpace(json) ? "[]" : json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static ComponentIntelligenceEntry Apply(ComponentIntelligenceEntry element, BlockSettingsDto row)
    {
        Dictionary<Guid, BlockFieldSetting> fields = ReadFields(row.FieldsJson).DistinctBy(f => f.PropertyKey).ToDictionary(f => f.PropertyKey);
        bool chosen = ComponentPurposeIds.All.Contains(row.Purpose, StringComparer.Ordinal);
        return element with
        {
            AiMayUse = row.AiMayUse,
            SettingsRevision = row.Revision,
            PurposeSetBy = chosen ? row.PurposeSetBy : BlockSettingSources.Automatic,
            Purpose = chosen
                ? ComponentPurposeSuggestor.Chosen(row.Purpose, byAi: row.PurposeSetBy == BlockSettingSources.Ai)
                : element.Purpose,
            Properties =
            [
                .. element.Properties.Select(p => fields.TryGetValue(p.Key, out BlockFieldSetting? field)

                    // A field can get another editor later. A decision that no longer fits it does not count.
                    ? p with { Use = p.Uses.Contains(field.Use, StringComparer.Ordinal) ? field.Use : null, Note = field.Note }
                    : p),
            ],
        };
    }
}
