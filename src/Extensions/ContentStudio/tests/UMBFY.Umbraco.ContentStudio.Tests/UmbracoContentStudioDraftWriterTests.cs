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

        // Umbraco refuses a variant without a culture on such a document, also when it has shared properties.
        VariantModel variant = Assert.Single(prepared.Variants!);
        Assert.Equal(("en-US", "US Name"), (variant.Culture, variant.Name));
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
            liveVariants: [("en-US", "US"), ("en-GB", "GB")],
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

    [Fact]
    public void MergePatch_InvariantDocument_CultureCodedPatch_CollapsesToInvariantKeys()
    {
        var patch = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaTitle", Value = "Applied", Culture = "en-US" },
                new PropertyValueModel { Alias = "metaDescription", Value = "Applied desc", Culture = "en-US", Segment = "amp" },
            ],
        };

        var existing = new List<(string Alias, string? Culture, string? Segment, object? Value)>
        {
            ("metaTitle", null, null, "Original"),
            ("metaDescription", null, null, "Original desc"),
            ("navigationTitle", null, null, "Nav stays"),
        };

        var variances = new Dictionary<string, UmbracoContentStudioDraftWriter.PropertyVariance>(
            StringComparer.OrdinalIgnoreCase)
        {
            ["metaTitle"] = new(VariesByCulture: false, VariesBySegment: false),
            ["metaDescription"] = new(VariesByCulture: false, VariesBySegment: false),
            ["navigationTitle"] = new(VariesByCulture: false, VariesBySegment: false),
        };

        ContentUpdateModel merged = UmbracoContentStudioDraftWriter.MergePatchWithExisting(
            patch,
            existing,
            variesByCulture: false,
            propertyVariances: variances);

        Assert.Equal(3, merged.Properties!.Count());
        Assert.All(merged.Properties!, p => Assert.Null(p.Culture));
        Assert.All(merged.Properties!, p => Assert.Null(p.Segment));
        Assert.Equal("Applied", merged.Properties!.Single(p => p.Alias == "metaTitle").Value);
        Assert.Equal("Applied desc", merged.Properties!.Single(p => p.Alias == "metaDescription").Value);
        Assert.Equal("Nav stays", merged.Properties!.Single(p => p.Alias == "navigationTitle").Value);
        Assert.Equal(
            merged.Properties!.Count(),
            merged.Properties!
                .Select(p => (p.Alias, p.Culture, p.Segment))
                .Distinct(new AliasCultureSegmentComparer())
                .Count());
    }

    [Fact]
    public void MergePatch_CultureVariantDocument_InvariantProperty_ClearsCultureOnPatch()
    {
        var patch = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaTitle", Value = "SEO applied", Culture = "en-US" },
                new PropertyValueModel { Alias = "title", Value = "US title applied", Culture = "en-US" },
            ],
        };

        var existing = new List<(string Alias, string? Culture, string? Segment, object? Value)>
        {
            ("metaTitle", null, null, "SEO original"),
            ("title", "en-US", null, "US original"),
            ("title", "en-GB", null, "GB stays"),
            ("navigationTitle", null, null, "Nav stays"),
        };

        var variances = new Dictionary<string, UmbracoContentStudioDraftWriter.PropertyVariance>(
            StringComparer.OrdinalIgnoreCase)
        {
            ["metaTitle"] = new(VariesByCulture: false, VariesBySegment: false),
            ["title"] = new(VariesByCulture: true, VariesBySegment: false),
            ["navigationTitle"] = new(VariesByCulture: false, VariesBySegment: false),
        };

        ContentUpdateModel merged = UmbracoContentStudioDraftWriter.MergePatchWithExisting(
            patch,
            existing,
            liveVariants: [("en-US", "US"), ("en-GB", "GB")],
            variesByCulture: true,
            propertyVariances: variances);

        Assert.Null(merged.Properties!.Single(p => p.Alias == "metaTitle").Culture);
        Assert.Equal("SEO applied", merged.Properties!.Single(p => p.Alias == "metaTitle").Value);
        Assert.Equal("US title applied", merged.Properties!.Single(p => p.Alias == "title" && p.Culture == "en-US").Value);
        Assert.Equal("GB stays", merged.Properties!.Single(p => p.Alias == "title" && p.Culture == "en-GB").Value);
        Assert.Equal("Nav stays", merged.Properties!.Single(p => p.Alias == "navigationTitle").Value);
        Assert.DoesNotContain(
            merged.Properties!,
            p => p.Alias == "metaTitle" && p.Culture == "en-US");
        Assert.Equal(
            merged.Properties!.Count(),
            merged.Properties!
                .Select(p => (p.Alias, p.Culture, p.Segment))
                .Distinct(new AliasCultureSegmentComparer())
                .Count());
    }

    [Fact]
    public void Normalize_InvariantDocument_DedupesCultureCodedDuplicates()
    {
        var model = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaTitle", Value = "First", Culture = "en-US" },
                new PropertyValueModel { Alias = "metaTitle", Value = "Second", Culture = null },
                new PropertyValueModel { Alias = "metaTitle", Value = "Third", Culture = "en-GB" },
            ],
        };

        ContentUpdateModel prepared = UmbracoContentStudioDraftWriter.NormalizeForContentType(
            model,
            variesByCulture: false,
            documentName: "Doc",
            resolveVariantName: _ => "Doc");

        Assert.Single(prepared.Properties!);
        Assert.Null(prepared.Properties!.Single().Culture);
        Assert.Equal("Third", prepared.Properties!.Single().Value);
    }

    [Fact]
    public void Normalize_CultureVariant_InvariantProperty_ClearsCulture()
    {
        var variances = new Dictionary<string, UmbracoContentStudioDraftWriter.PropertyVariance>(
            StringComparer.OrdinalIgnoreCase)
        {
            ["metaTitle"] = new(VariesByCulture: false, VariesBySegment: false),
            ["title"] = new(VariesByCulture: true, VariesBySegment: false),
        };

        var model = new ContentUpdateModel
        {
            Properties =
            [
                new PropertyValueModel { Alias = "metaTitle", Value = "SEO", Culture = "en-US" },
                new PropertyValueModel { Alias = "title", Value = "Hello", Culture = "en-US" },
            ],
            Variants =
            [
                new VariantModel { Culture = "en-US", Name = "Keep" },
            ],
        };

        ContentUpdateModel prepared = UmbracoContentStudioDraftWriter.NormalizeForContentType(
            model,
            variesByCulture: true,
            documentName: "Home",
            resolveVariantName: _ => "Home",
            propertyVariances: variances);

        Assert.Null(prepared.Properties!.Single(p => p.Alias == "metaTitle").Culture);
        Assert.Equal("en-US", prepared.Properties!.Single(p => p.Alias == "title").Culture);
        Assert.Same(model.Variants, prepared.Variants);
    }

    private sealed class AliasCultureSegmentComparer : IEqualityComparer<(string Alias, string? Culture, string? Segment)>
    {
        public bool Equals(
            (string Alias, string? Culture, string? Segment) x,
            (string Alias, string? Culture, string? Segment) y) =>
            string.Equals(x.Alias, y.Alias, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Culture, y.Culture, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.Segment, y.Segment, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Alias, string? Culture, string? Segment) obj)
        {
            var hash = new HashCode();
            hash.Add(obj.Alias, StringComparer.OrdinalIgnoreCase);
            hash.Add(obj.Culture, StringComparer.OrdinalIgnoreCase);
            hash.Add(obj.Segment, StringComparer.OrdinalIgnoreCase);
            return hash.ToHashCode();
        }
    }
}
