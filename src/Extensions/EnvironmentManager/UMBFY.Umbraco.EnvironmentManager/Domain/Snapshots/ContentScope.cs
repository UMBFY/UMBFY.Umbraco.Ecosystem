using System.Text.Json;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// Which content and media a snapshot holds besides the schema. A snapshot without a scope holds schema only.
/// Capturing the same scope again gives the same items, as long as nothing changed.
/// </summary>
public sealed record ContentScope
{
    /// <summary>Stands for the root of the content or media tree in <see cref="Documents"/> and <see cref="Media"/>.</summary>
    public static readonly Guid Root = Guid.Empty;

    /// <summary>One snapshot never holds more. A larger tree has to be deployed in parts.</summary>
    public const int MaxItems = 2000;

    public IReadOnlyList<Guid> Documents { get; init; } = [];

    public IReadOnlyList<Guid> Media { get; init; } = [];

    /// <summary>Everything below the picked items as well.</summary>
    public bool Descendants { get; init; }

    /// <summary>The media the documents use as well.</summary>
    public bool LinkedMedia { get; init; }

    /// <summary>What the other site has in its scope, so that both snapshots are about the same items.</summary>
    public IReadOnlyList<Guid> AlsoDocuments { get; init; } = [];

    public IReadOnlyList<Guid> AlsoMedia { get; init; } = [];

    public bool IsEmpty => Documents.Count == 0 && Media.Count == 0;

    /// <summary>The same text for the same scope, whatever order it was put together in.</summary>
    public string Serialize() => JsonSerializer.Serialize(this with
    {
        Documents = Normalize(Documents),
        Media = Normalize(Media),
        AlsoDocuments = Normalize(AlsoDocuments),
        AlsoMedia = Normalize(AlsoMedia),
    });

    public static ContentScope? Deserialize(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<ContentScope>(json);

    private static Guid[] Normalize(IEnumerable<Guid> keys) => keys.Distinct().Order().ToArray();
}
