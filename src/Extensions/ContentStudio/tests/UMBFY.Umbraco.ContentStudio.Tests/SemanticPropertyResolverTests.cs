using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class SemanticPropertyResolverTests
{
    [Fact]
    public void ExplicitMapping_Wins_OverSuggestedAlias()
    {
        ContentTypeProfile type = HealthTestData.DocumentType(
            "page",
            HealthTestData.Property("seoTitle"),
            HealthTestData.Property("browserLabel"));
        SemanticPropertyResolver resolver = HealthTestData.Explicit("page", SemanticRole.SeoTitle, "browserLabel");

        SemanticPropertyMapping mapping = resolver.Resolve(type, SemanticRole.SeoTitle);

        Assert.Equal(SemanticMappingConfidence.Explicit, mapping.Confidence);
        Assert.Equal("browserLabel", mapping.PropertyAlias);
        Assert.NotNull(mapping.Property);
        Assert.Equal("browserLabel", mapping.Property!.Alias);
    }

    [Fact]
    public void ExplicitMapping_MatchesDocumentTypeAliasIgnoringCase()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("Page", HealthTestData.Property("custom"));
        SemanticPropertyResolver resolver = HealthTestData.Explicit("page", SemanticRole.SeoDescription, "CUSTOM");

        SemanticPropertyMapping mapping = resolver.Resolve(type, SemanticRole.SeoDescription);

        Assert.Equal(SemanticMappingConfidence.Explicit, mapping.Confidence);
        Assert.Equal("custom", mapping.Property?.Alias);
    }

    [Fact]
    public void ExplicitMapping_ToMissingProperty_IsStillExplicit_WithoutAProperty()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle"));
        SemanticPropertyResolver resolver = HealthTestData.Explicit("page", SemanticRole.SeoTitle, "doesNotExist");

        SemanticPropertyMapping mapping = resolver.Resolve(type, SemanticRole.SeoTitle);

        Assert.Equal(SemanticMappingConfidence.Explicit, mapping.Confidence);
        Assert.Equal("doesNotExist", mapping.PropertyAlias);
        Assert.Null(mapping.Property);
    }

    [Fact]
    public void ExplicitMapping_ForAnotherDocumentType_IsIgnored()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("article", HealthTestData.Property("metaTitle"));
        SemanticPropertyResolver resolver = HealthTestData.Explicit("page", SemanticRole.SeoTitle, "other");

        SemanticPropertyMapping mapping = resolver.Resolve(type, SemanticRole.SeoTitle);

        Assert.Equal(SemanticMappingConfidence.Automatic, mapping.Confidence);
        Assert.Equal("metaTitle", mapping.PropertyAlias);
    }

    [Fact]
    public void BlankExplicitAlias_FallsBackToTheClearMatch()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("metaDescription", PropertyEditorKind.LongText));
        SemanticPropertyResolver resolver = HealthTestData.Explicit("page", SemanticRole.SeoDescription, "  ");

        SemanticPropertyMapping mapping = resolver.Resolve(type, SemanticRole.SeoDescription);

        Assert.Equal(SemanticMappingConfidence.Automatic, mapping.Confidence);
        Assert.Equal("metaDescription", mapping.PropertyAlias);
    }

    [Theory]
    [InlineData(SemanticRole.SeoTitle, "metaTitle", PropertyEditorKind.ShortText)]
    [InlineData(SemanticRole.SeoDescription, "metaDescription", PropertyEditorKind.LongText)]
    [InlineData(SemanticRole.MainContent, "bodyText", PropertyEditorKind.RichText)]
    [InlineData(SemanticRole.PageHeading, "pageTitle", PropertyEditorKind.ShortText)]
    [InlineData(SemanticRole.CanonicalUrl, "canonicalUrl", PropertyEditorKind.ShortText)]
    [InlineData(SemanticRole.SocialImage, "ogImage", PropertyEditorKind.MediaPicker)]
    [InlineData(SemanticRole.ImageAltText, "imageAlt", PropertyEditorKind.ShortText)]
    public void OneClearMatch_IsAutomatic_NeverExplicit(string role, string alias, string kind)
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property(alias, kind));

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(type, role);

        Assert.Equal(SemanticMappingConfidence.Automatic, mapping.Confidence);
        Assert.Equal(alias, mapping.PropertyAlias);
        Assert.NotNull(mapping.Property);
        Assert.Null(mapping.MappingId);
        Assert.True(mapping.IsWriteEligible);
    }

    [Theory]
    [InlineData("seoTitle", "metaTitle")] // two clear matches: a real choice
    [InlineData("articleSeoTitleText", "colour")] // only looks like one
    public void AnUnclearMatch_IsOnlySuggested_AndNeverWritten(string first, string second)
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property(first), HealthTestData.Property(second));

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(type, SemanticRole.SeoTitle);

        Assert.Equal(SemanticMappingConfidence.Suggested, mapping.Confidence);
        Assert.False(mapping.IsWriteEligible);
    }

    [Fact]
    public void AClearMatch_BeatsAWeakerOne_WhateverTheOrder()
    {
        ContentTypeProfile type = HealthTestData.DocumentType(
            "page", HealthTestData.Property("cardSeoTitleText"), HealthTestData.Property("seoTitle"));

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(type, SemanticRole.SeoTitle);

        Assert.Equal("seoTitle", mapping.PropertyAlias);
        Assert.True(mapping.IsWriteEligible);
    }

    [Fact]
    public void SuggestedMapping_RequiresACompatibleEditorKind()
    {
        // Alias looks like an SEO title but the editor is a media picker: not a plausible text property.
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("seoTitle", PropertyEditorKind.MediaPicker));

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(type, SemanticRole.SeoTitle);

        Assert.Equal(SemanticMappingConfidence.Unmapped, mapping.Confidence);
        Assert.Null(mapping.PropertyAlias);
    }

    [Fact]
    public void NoMatchingProperty_IsUnmapped()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("page", HealthTestData.Property("colour"), HealthTestData.Property("sortOrder", PropertyEditorKind.Numeric));

        foreach (string role in new[] { SemanticRole.SeoTitle, SemanticRole.SeoDescription, SemanticRole.CanonicalUrl, SemanticRole.Robots })
        {
            SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(type, role);

            Assert.Equal(SemanticMappingConfidence.Unmapped, mapping.Confidence);
            Assert.Null(mapping.PropertyAlias);
            Assert.Null(mapping.Property);
            Assert.False(string.IsNullOrWhiteSpace(mapping.Reason));
        }
    }

    [Fact]
    public void DocumentTypeWithoutProperties_IsUnmappedForEveryRole()
    {
        ContentTypeProfile type = HealthTestData.DocumentType("empty");

        IReadOnlyList<SemanticPropertyMapping> all = new SemanticPropertyResolver().ResolveAll(type);

        Assert.Equal(SemanticRole.PropertyRoles.Count, all.Count);
        Assert.All(all, m => Assert.Equal(SemanticMappingConfidence.Unmapped, m.Confidence));
        Assert.Equal(all.Count, all.Select(m => m.Role).Distinct().Count());
    }

    [Fact]
    public void Resolve_RejectsInvalidArguments()
    {
        var resolver = new SemanticPropertyResolver();
        ContentTypeProfile type = HealthTestData.DocumentType("page");

        Assert.Throws<ArgumentNullException>(() => resolver.Resolve(null!, SemanticRole.SeoTitle));
        Assert.Throws<ArgumentException>(() => resolver.Resolve(type, " "));
    }
}
