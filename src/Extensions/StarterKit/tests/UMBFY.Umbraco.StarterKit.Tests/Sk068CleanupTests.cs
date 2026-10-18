using System.Reflection;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.68 clean-up: what was removed stays removed, and the documented fallbacks are complete.</summary>
public sealed class Sk068CleanupTests
{
    // Every block the page Block Grid allows (BlockGridLayout). Sites rendering with Umbraco's own
    // GetBlockGridHtmlAsync() need one fallback view per block, or that block throws.
    private static readonly string[] PageGridBlocks =
    [
        "umbfyCardGrid", "umbfyCaseStudy", "umbfyContactForm", "umbfyContentMedia", "umbfyCountdown",
        "umbfyCtaBanner", "umbfyFaq", "umbfyFeatureGrid", "umbfyHero", "umbfyIconList", "umbfyImage",
        "umbfyImageGallery", "umbfyLogoCloud", "umbfyNewsletterSignup", "umbfyPricing", "umbfyProcess",
        "umbfyRelatedContent", "umbfySchedule", "umbfySearchResults", "umbfySection", "umbfySpacer",
        "umbfyStatistics", "umbfyTabs", "umbfyTeam", "umbfyTestimonials", "umbfyTextSection",
        "umbfyThreeColumns", "umbfyTwoColumns", "umbfyVideoEmbed",
    ];

    [Fact]
    public void BlockGridFallbackViews_ExistForEveryPageBlock()
    {
        string dir = Path.Combine(Package(), "Views", "Partials", "blockgrid", "Components");
        string[] views = Directory.GetFiles(dir, "*.cshtml").Select(Path.GetFileNameWithoutExtension).ToArray()!;
        Assert.Equal(PageGridBlocks.Order(StringComparer.Ordinal), views.Order(StringComparer.Ordinal));
        Assert.All(views, v => Assert.Contains("Html.UmbfyBlockAsync(Model)", File.ReadAllText(Path.Combine(dir, v + ".cshtml")), StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Views/Partials/Umbfy/Components/Header")]
    [InlineData("Views/Partials/Umbfy/Components/Footer")]
    [InlineData("Views/Partials/Umbfy/Shared")]
    public void UnusedViewFolders_StayRemoved(string folder) =>
        Assert.False(Directory.Exists(Path.Combine(Package(), folder)), folder + " is never looked up by the renderer.");

    [Theory]
    [InlineData("UMBFY.Umbraco.StarterKit.Components.Rendering.IComponentRenderer")]
    [InlineData("UMBFY.Umbraco.StarterKit.Components.ComponentDescriptor")]
    [InlineData("UMBFY.Umbraco.StarterKit.PageBuilder.IBlockGridIntegrationBoundary")]
    [InlineData("UMBFY.Umbraco.StarterKit.StarterKits.ICorporateStarterKitContract")]
    [InlineData("UMBFY.Umbraco.StarterKit.Components.Sections.SectionContainerRenderModel")]
    [InlineData("UMBFY.Umbraco.StarterKit.Components.Rendering.HeadingRenderModel")]
    public void DeadTypes_StayRemoved(string typeName) =>
        Assert.Null(typeof(StarterKitConstants).Assembly.GetType(typeName));

    private static string Package()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return Path.Combine(dir!, "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit");
    }
}
