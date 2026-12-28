namespace UMBFY.Umbraco.ContentStudio.Discovery.Models;

public sealed class ContentTypeProfile
{
    public required Guid Key { get; init; }

    public required string Alias { get; init; }

    public required string Name { get; init; }

    public required bool IsElement { get; init; }

    public bool AllowedAsRoot { get; init; }

    public string? Variations { get; init; }

    public string? Icon { get; init; }

    public IReadOnlyList<CompositionRef> Compositions { get; init; } = [];

    public IReadOnlyList<string> AllowedChildAliases { get; init; } = [];

    public IReadOnlyList<PropertyCapability> Properties { get; init; } = [];
}

public sealed class CompositionRef
{
    public required Guid Key { get; init; }

    public required string Alias { get; init; }
}
