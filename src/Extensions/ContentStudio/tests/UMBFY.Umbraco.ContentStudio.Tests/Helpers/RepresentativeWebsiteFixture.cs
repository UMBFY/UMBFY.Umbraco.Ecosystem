using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Semantics;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>
/// Loads the kit-independent representative website fixtures used by OpenAI E2E validation (PR A).
/// Aliases are synthetic (`umbfySvc*`) — never Starter Kit document type aliases.
/// </summary>
internal static class RepresentativeWebsiteFixture
{
    public static readonly Guid SiteRootKey = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    private static string FixtureDir =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "RepresentativeWebsite");

    public static IReadOnlyList<ContentTypeProfile> LoadDocumentTypes()
    {
        using FileStream stream = File.OpenRead(Path.Combine(FixtureDir, "schema-profiles.json"));
        SchemaFile file = JsonSerializer.Deserialize<SchemaFile>(stream, JsonOptions)
            ?? throw new InvalidOperationException("schema-profiles.json deserialized to null.");

        return file.DocumentTypes.Select(t => new ContentTypeProfile
        {
            Key = t.Key,
            Alias = t.Alias,
            Name = t.Name,
            IsElement = t.IsElement,
            Properties = t.Properties.Select(p => new PropertyCapability
            {
                Alias = p.Alias,
                Name = p.Alias,
                DataTypeKey = Guid.NewGuid(),
                PropertyEditorAlias = p.PropertyEditorAlias,
                Kind = p.Kind,
                Supported = p.Supported,
                Mandatory = p.Mandatory,
                UnsupportedReason = p.Supported ? null : "Unsupported editor in fixture.",
            }).ToArray(),
        }).ToArray();
    }

    public static SemanticMappingExportDocument LoadMappingExport()
    {
        using FileStream stream = File.OpenRead(Path.Combine(FixtureDir, "semantic-mappings.export.json"));
        SemanticMappingExportDocument? document =
            JsonSerializer.Deserialize<SemanticMappingExportDocument>(stream, JsonOptions);
        return document ?? throw new InvalidOperationException("semantic-mappings.export.json deserialized to null.");
    }

    public static PageValuesFile LoadPageValues(string culture)
    {
        string name = culture.Equals("da", StringComparison.OrdinalIgnoreCase)
            ? "page-values.da.json"
            : "page-values.en.json";
        using FileStream stream = File.OpenRead(Path.Combine(FixtureDir, name));
        return JsonSerializer.Deserialize<PageValuesFile>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"{name} deserialized to null.");
    }

    public static IReadOnlyList<string> GenerationReadyRoles { get; } =
    [
        SemanticRole.PageHeading,
        SemanticRole.SupportingHeading,
        SemanticRole.MainContent,
        SemanticRole.SeoTitle,
        SemanticRole.SeoDescription,
        SemanticRole.SocialTitle,
        SemanticRole.SocialDescription,
    ];

    public static IReadOnlyList<string> InitialSkippedRoles { get; } =
    [
        SemanticRole.CanonicalUrl,
        SemanticRole.Robots,
        SemanticRole.SocialImage,
        SemanticRole.CtaDestination,
        SemanticRole.ImageAltText,
    ];

    private sealed class SchemaFile
    {
        public required List<TypeFile> DocumentTypes { get; init; }
    }

    private sealed class TypeFile
    {
        public Guid Key { get; init; }
        public required string Alias { get; init; }
        public required string Name { get; init; }
        public bool IsElement { get; init; }
        public required List<PropertyFile> Properties { get; init; }
    }

    private sealed class PropertyFile
    {
        public required string Alias { get; init; }
        public required string Kind { get; init; }
        public bool Supported { get; init; }
        public bool Mandatory { get; init; }
        public required string PropertyEditorAlias { get; init; }
    }

    internal sealed class PageValuesFile
    {
        public required string Culture { get; init; }
        public required List<PageFile> Pages { get; init; }
    }

    internal sealed class PageFile
    {
        public required string DocumentTypeAlias { get; init; }
        public required string Name { get; init; }
        public required Dictionary<string, string> Values { get; init; }
    }
}
