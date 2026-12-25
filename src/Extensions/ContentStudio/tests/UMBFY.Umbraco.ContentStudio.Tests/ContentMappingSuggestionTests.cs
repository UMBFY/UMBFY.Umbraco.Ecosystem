using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentMappingSuggestionTests
{
    [Fact]
    public void SuggestDetailed_UsesStrengthCategories_NotPercentages()
    {
        ContentTypeProfile type = TypeWith(
            Prop("seoTitle", "SEO Title", PropertyEditorKind.ShortText),
            Prop("metaDescription", "Meta Description", PropertyEditorKind.LongText));

        IReadOnlyList<SemanticSuggestionSet> sets = new SemanticPropertyResolver().SuggestDetailed(type);

        SemanticSuggestionSet seo = Assert.Single(sets, s => s.Role == SemanticRole.SeoTitle);
        Assert.Equal(SemanticSuggestionStrength.Strong, seo.Strength);
        Assert.DoesNotContain("%", seo.Primary!.Reason, StringComparison.Ordinal);
        Assert.All(sets, s => Assert.DoesNotContain("%", s.Strength, StringComparison.Ordinal));
    }

    [Fact]
    public void SuggestDetailed_AmbiguousWhenMultipleStrongCandidates()
    {
        ContentTypeProfile type = TypeWith(
            Prop("seoTitle", "SEO Title", PropertyEditorKind.ShortText),
            Prop("metaTitle", "Meta Title", PropertyEditorKind.ShortText));

        SemanticSuggestionSet seo = Assert.Single(
            new SemanticPropertyResolver().SuggestDetailed(type),
            s => s.Role == SemanticRole.SeoTitle);

        Assert.Equal(SemanticSuggestionStrength.Ambiguous, seo.Strength);
        Assert.True(seo.Alternatives.Count >= 2);
    }

    [Fact]
    public void SuggestDetailed_MarksBlockGridMainContentAsWeakAndNotGenerationWriteCompatible()
    {
        ContentTypeProfile type = TypeWith(
            Prop("mainContent", "Main Content", PropertyEditorKind.BlockGrid));

        SemanticSuggestionSet main = Assert.Single(
            new SemanticPropertyResolver().SuggestDetailed(type),
            s => s.Role == SemanticRole.MainContent);

        Assert.Equal(SemanticSuggestionStrength.Weak, main.Strength);
        Assert.False(main.Alternatives[0].GenerationWriteCompatible);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // the field changed after it was mapped
    public void AMappingMadeOnAComposition_CountsForTheTypesThatUseIt(bool current)
    {
        Guid compositionKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        ContentTypeProfile baseType = TypeWith(Prop("seoTitle", "SEO Title", PropertyEditorKind.ShortText));
        ContentTypeProfile type = new()
        {
            Key = baseType.Key,
            Alias = baseType.Alias,
            Name = baseType.Name,
            IsElement = false,
            Properties = baseType.Properties,
            Compositions = [new CompositionRef { Key = compositionKey, Alias = "seoComposition" }],
        };

        // As the mapping screen makes it: on the composition's own type.
        ContentTypeProfile composition = new()
        {
            Key = compositionKey,
            Alias = "seoComposition",
            Name = "SEO",
            IsElement = true,
            Properties = baseType.Properties,
        };

        var row = new SemanticMappingDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = Guid.Empty,
            ScopeKind = "DocumentType",
            ContentTypeKey = compositionKey,
            ContentTypeAlias = "seoComposition",
            Culture = "",
            Role = SemanticRole.SeoTitle,
            Disposition = "Property",
            PropertyAlias = "seoTitle",
            Source = "Explicit",
            BindingFingerprint = current
                ? BindingFingerprint.ForProperty(composition, type.Properties[0], SemanticRole.SeoTitle)
                : "older",
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.NewGuid(),
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.NewGuid(),
        };

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(
            type, SemanticRole.SeoTitle, Guid.Empty, null, compositionMappings: [row], typeMappings: [row]);

        Assert.True(mapping.CompositionInherited);
        Assert.Equal(SemanticMappingConfidence.CompositionInherited, mapping.Confidence);
        Assert.Equal(current, mapping.IsWriteEligible);
        Assert.Equal(current ? SemanticMappingStatus.Valid : SemanticMappingStatus.NeedsReview, mapping.Status);
    }

    [Fact]
    public void TypeLevelExplicit_RemainsWriteEligible()
    {
        ContentTypeProfile type = TypeWith(Prop("seoTitle", "SEO Title", PropertyEditorKind.ShortText));
        string fingerprint = BindingFingerprint.ForProperty(type, type.Properties[0], SemanticRole.SeoTitle);
        var row = new SemanticMappingDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = Guid.Empty,
            ScopeKind = "DocumentType",
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = "",
            Role = SemanticRole.SeoTitle,
            Disposition = "Property",
            PropertyAlias = "seoTitle",
            Source = "Explicit",
            BindingFingerprint = fingerprint,
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.NewGuid(),
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.NewGuid(),
        };

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(
            type, SemanticRole.SeoTitle, Guid.Empty, null, typeMappings: [row]);

        Assert.False(mapping.CompositionInherited);
        Assert.Equal(SemanticMappingConfidence.Explicit, mapping.Confidence);
        Assert.True(mapping.IsWriteEligible);
    }

    private static ContentTypeProfile TypeWith(params PropertyCapability[] properties) =>
        new()
        {
            Key = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Alias = "contentPage",
            Name = "Content Page",
            IsElement = false,
            Properties = properties,
            Compositions = [],
        };

    private static PropertyCapability Prop(string alias, string name, string kind) =>
        new()
        {
            Key = Guid.NewGuid(),
            Alias = alias,
            Name = name,
            DataTypeKey = Guid.NewGuid(),
            PropertyEditorAlias = kind switch
            {
                PropertyEditorKind.ShortText => "Umbraco.TextBox",
                PropertyEditorKind.LongText => "Umbraco.TextArea",
                PropertyEditorKind.RichText => "Umbraco.RichText",
                PropertyEditorKind.BlockGrid => "Umbraco.BlockGrid",
                _ => "Umbraco.Label",
            },
            Kind = kind,
            Supported = true,
        };
}
