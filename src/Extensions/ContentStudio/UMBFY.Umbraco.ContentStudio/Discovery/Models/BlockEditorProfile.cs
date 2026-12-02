namespace UMBFY.Umbraco.ContentStudio.Discovery.Models;

public sealed class BlockEditorProfile
{
    public required Guid DataTypeKey { get; init; }

    public required string DataTypeName { get; init; }

    public required string PropertyEditorAlias { get; init; }

    public required string Kind { get; init; }

    public int? GridColumns { get; init; }

    public int? MinBlocks { get; init; }

    public int? MaxBlocks { get; init; }

    public IReadOnlyList<BlockTypeCapability> Blocks { get; init; } = [];
}

public sealed class BlockTypeCapability
{
    public required Guid ContentElementTypeKey { get; init; }

    public string? ContentElementTypeAlias { get; init; }

    public Guid? SettingsElementTypeKey { get; init; }

    public string? SettingsElementTypeAlias { get; init; }

    public string? Label { get; init; }

    public bool? AllowAtRoot { get; init; }

    public bool? AllowInAreas { get; init; }

    public IReadOnlyList<BlockAreaCapability> Areas { get; init; } = [];
}

public sealed class BlockAreaCapability
{
    public required Guid Key { get; init; }

    public required string Alias { get; init; }

    public int? Min { get; init; }

    public int? Max { get; init; }

    public int? ColumnSpan { get; init; }

    public IReadOnlyList<Guid> AllowedElementTypeKeys { get; init; } = [];

    public IReadOnlyList<string> AllowedElementTypeAliases { get; init; } = [];
}
