using UMBFY.Umbraco.ContentStudio.Apply;
using Umbraco.Cms.Core.Models.ContentEditing;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Regression for invariant culture coerce in <see cref="UmbracoContentStudioDraftWriter"/>.
/// </summary>
public sealed class UmbracoContentStudioDraftWriterTests
{
    [Fact]
    public void Normalize_InvariantType_ClearsPropertyCultures_AndForcesInvariantVariant()
    {
        var model = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaTitle", Value = "T", Culture = "en-US" },
                new PropertyValueModel { Alias = "metaDescription", Value = "D", Culture = "en-GB", Segment = "mobile" },
            ],
            Variants =
            [
                new VariantModel { Culture = "en-US", Segment = null, Name = "Wrong" },
            ],
        };

        ContentUpdateModel prepared = UmbracoContentStudioDraftWriter.NormalizeForContentType(
            model,
            variesByCulture: false,
            documentName: "Development",
            resolveVariantName: _ => "Development");

        Assert.All(prepared.Properties!, p => Assert.Null(p.Culture));
        Assert.Equal("mobile", prepared.Properties!.Single(p => p.Alias == "metaDescription").Segment);
        Assert.Single(prepared.Variants!);
        Assert.Null(prepared.Variants!.Single().Culture);
        Assert.Equal("Development", prepared.Variants!.Single().Name);
    }

    [Fact]
    public void Normalize_CultureVariant_PreservesCallerVariants_Unchanged()
    {
        var existing = new List<VariantModel>
        {
            new() { Culture = "en-US", Name = "Keep Me" },
            new() { Culture = "en-GB", Name = "Keep GB" },
        };
        var model = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "title", Value = "Hello", Culture = "en-US" },
            ],
            Variants = existing,
        };

        ContentUpdateModel prepared = UmbracoContentStudioDraftWriter.NormalizeForContentType(
            model,
            variesByCulture: true,
            documentName: "Home",
            resolveVariantName: culture => culture == "en-US" ? "US Name" : "Other");

        Assert.Same(existing, prepared.Variants);
        Assert.Equal(2, prepared.Variants!.Count());
        Assert.Equal("en-US", prepared.Properties!.Single().Culture);
        Assert.Equal("Keep Me", prepared.Variants!.First(v => v.Culture == "en-US").Name);
        Assert.Equal("Keep GB", prepared.Variants!.First(v => v.Culture == "en-GB").Name);
    }

    [Fact]
    public void Normalize_CultureVariant_SynthesizesMissingVariantsFromPropertyCultures()
    {
        var model = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "title", Value = "A", Culture = "en-US" },
                new PropertyValueModel { Alias = "invariantNote", Value = "B", Culture = null },
            ],
        };

        ContentUpdateModel prepared = UmbracoContentStudioDraftWriter.NormalizeForContentType(
            model,
            variesByCulture: true,
            documentName: "Fallback",
            resolveVariantName: culture => culture == "en-US" ? "US Name" : "Fallback");

        Assert.Contains(prepared.Variants!, v => v.Culture == "en-US" && v.Name == "US Name");
        Assert.Contains(prepared.Variants!, v => v.Culture is null && v.Name == "Fallback");
        Assert.Equal("en-US", prepared.Properties!.Single(p => p.Alias == "title").Culture);
        Assert.Null(prepared.Properties!.Single(p => p.Alias == "invariantNote").Culture);
    }

    [Fact]
    public void Normalize_SegmentedProperty_PreservesSegmentOnInvariantCoerce()
    {
        var model = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaTitle", Value = "Seg title", Culture = "en-US", Segment = "amp" },
            ],
        };

        ContentUpdateModel prepared = UmbracoContentStudioDraftWriter.NormalizeForContentType(
            model,
            variesByCulture: false,
            documentName: "Seg",
            resolveVariantName: _ => "Seg");

        Assert.Null(prepared.Properties!.Single().Culture);
        Assert.Equal("amp", prepared.Properties!.Single().Segment);
    }

    [Fact]
    public void Normalize_RevertStyleBag_InvariantDocument_KeepsValues_ClearsCultures()
    {
        var model = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaTitle", Value = "Original Title", Culture = "en-US" },
                new PropertyValueModel { Alias = "metaDescription", Value = "Original Desc", Culture = "en-US" },
            ],
        };

        ContentUpdateModel prepared = UmbracoContentStudioDraftWriter.NormalizeForContentType(
            model,
            variesByCulture: false,
            documentName: "Revert Doc",
            resolveVariantName: _ => "Revert Doc");

        Assert.All(prepared.Properties!, p => Assert.Null(p.Culture));
        Assert.Equal("Original Title", prepared.Properties!.Single(p => p.Alias == "metaTitle").Value);
        Assert.Equal("Original Desc", prepared.Properties!.Single(p => p.Alias == "metaDescription").Value);
        Assert.Single(prepared.Variants!);
        Assert.Null(prepared.Variants!.Single().Culture);
    }

    [Fact]
    public void Normalize_CultureVariant_DoesNotInventExtraCulturesBeyondProperties()
    {
        var model = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "title", Value = "Only US", Culture = "en-US" },
            ],
        };

        ContentUpdateModel prepared = UmbracoContentStudioDraftWriter.NormalizeForContentType(
            model,
            variesByCulture: true,
            documentName: "Home",
            resolveVariantName: culture => culture == "en-US" ? "US" : "SHOULD_NOT_APPEAR");

        Assert.Single(prepared.Variants!);
        Assert.Equal("en-US", prepared.Variants!.Single().Culture);
        Assert.DoesNotContain(prepared.Variants!, v => v.Name == "SHOULD_NOT_APPEAR");
    }
}
