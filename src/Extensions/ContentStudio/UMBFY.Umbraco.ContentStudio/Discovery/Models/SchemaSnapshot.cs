namespace UMBFY.Umbraco.ContentStudio.Discovery.Models;

public sealed class SchemaSnapshot
{
    public required string Fingerprint { get; init; }

    public required DateTimeOffset GeneratedUtc { get; init; }

    public IReadOnlyList<string> Cultures { get; init; } = [];

    public IReadOnlyList<ContentTypeProfile> DocumentTypes { get; init; } = [];

    public IReadOnlyList<ContentTypeProfile> ElementTypes { get; init; } = [];

    public IReadOnlyList<BlockEditorProfile> BlockEditors { get; init; } = [];

    public required CapabilityCoverage Coverage { get; init; }
}

public sealed class CapabilityCoverage
{
    public required int PropertyCount { get; init; }

    public required int SupportedCount { get; init; }

    public required int UnsupportedCount { get; init; }

    public required int UnknownCount { get; init; }
}
