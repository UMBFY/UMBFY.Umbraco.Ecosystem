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

    [Fact]
    public void MergePatch_PreservesUnrelatedSeoNavHeadingRichTextAndBlocks()
    {
        var patch = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaTitle", Value = "Applied SEO title" },
                new PropertyValueModel { Alias = "metaDescription", Value = "Applied SEO description" },
            ],
        };

        var existing = new List<(string Alias, string? Culture, string? Segment, object? Value)>
        {
            ("metaTitle", null, null, "Original SEO title"),
            ("metaDescription", null, null, "Original SEO description"),
            ("navigationTitle", null, null, "Nav title must stay"),
            ("pageHeading", null, null, "Page heading must stay"),
            ("bodyText", null, null, "<p>Rich text must stay</p>"),
            ("blocks", null, null, """{"layout":{},"contentData":[{"key":"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"}]}"""),
            ("title", "en-GB", null, "Other culture must stay"),
            ("title", "en-US", null, "US culture title"),
        };

        ContentUpdateModel merged = UmbracoContentStudioDraftWriter.MergePatchWithExisting(
            patch,
            existing,
            liveVariants: [(null, "Development"), ("en-US", "US"), ("en-GB", "GB")],
            variesByCulture: true);

        Assert.Equal("Applied SEO title", merged.Properties!.Single(p => p.Alias == "metaTitle" && p.Culture is null).Value);
        Assert.Equal("Applied SEO description", merged.Properties!.Single(p => p.Alias == "metaDescription" && p.Culture is null).Value);
        Assert.Equal("Nav title must stay", merged.Properties!.Single(p => p.Alias == "navigationTitle").Value);
        Assert.Equal("Page heading must stay", merged.Properties!.Single(p => p.Alias == "pageHeading").Value);
        Assert.Equal("<p>Rich text must stay</p>", merged.Properties!.Single(p => p.Alias == "bodyText").Value);
        Assert.Contains("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", merged.Properties!.Single(p => p.Alias == "blocks").Value?.ToString());
        Assert.Equal("Other culture must stay", merged.Properties!.Single(p => p.Alias == "title" && p.Culture == "en-GB").Value);
        Assert.Equal("US culture title", merged.Properties!.Single(p => p.Alias == "title" && p.Culture == "en-US").Value);
        Assert.Contains(merged.Variants!, v => v.Culture == "en-GB" && v.Name == "GB");
        Assert.Contains(merged.Variants!, v => v.Culture == "en-US" && v.Name == "US");
    }

    [Fact]
    public void MergePatch_PartialSuccessConflict_KeepsHumanEditAndUnrelatedFields()
    {
        var patch = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaDescription", Value = "Restored description" },
                new PropertyValueModel { Alias = "metaTitle", Value = "Human native edit" },
            ],
        };

        var existing = new List<(string Alias, string? Culture, string? Segment, object? Value)>
        {
            ("metaTitle", null, null, "Human native edit"),
            ("metaDescription", null, null, "Applied description"),
            ("navigationTitle", null, null, "Nav"),
            ("blocks", null, null, """{"contentData":[]}"""),
        };

        ContentUpdateModel merged = UmbracoContentStudioDraftWriter.MergePatchWithExisting(patch, existing);
        Assert.Equal("Human native edit", merged.Properties!.Single(p => p.Alias == "metaTitle").Value);
        Assert.Equal("Restored description", merged.Properties!.Single(p => p.Alias == "metaDescription").Value);
        Assert.Equal("Nav", merged.Properties!.Single(p => p.Alias == "navigationTitle").Value);
        Assert.Contains("contentData", merged.Properties!.Single(p => p.Alias == "blocks").Value?.ToString());
    }
}
