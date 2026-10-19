using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.73: Logo Cloud and section heading alignment.</summary>
public sealed class Sk073LogoCloudTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    [Theory]
    [InlineData("umbfy-block umbfy-text-center", "start", "center")]
    [InlineData("umbfy-block umbfy-text-end", "start", "end")]
    [InlineData("umbfy-block umbfy-text-center", "end", "end")]
    [InlineData("umbfy-block", "start", "start")]
    [InlineData("umbfy-block umbfy-text-justify", "start", "start")]
    public void SectionHeading_FollowsTheSectionAlignment_UnlessTheEditorChoseOne(string classes, string chosen, string expected)
    {
        HeadingValue heading = HeadingMarkup.FollowSection(new HeadingValue("Trusted by", EyebrowAlign: chosen), HeadingMarkup.SectionAlign(classes));

        Assert.Equal(expected, heading.EyebrowAlign);
        Assert.Contains("umbfy-heading--align-" + expected, HeadingMarkup.RenderIntro(heading), StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_LogosReadOnDarkSurfaces_InlineRowScrollsOnPhones_LeadReadsOnCustomColours()
    {
        Assert.Contains(".umbfy-on-dark .umbfy-logo-cloud__item a:hover img { filter: brightness(0) invert(1); }", Css, StringComparison.Ordinal);
        Assert.Contains("max-width: min(100%, 10rem); max-height: 3rem; object-fit: contain;", Css, StringComparison.Ordinal);
        Assert.Contains("overflow-x: auto; scroll-snap-type: x mandatory;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-has-bg:not(.umbfy-scheme):not(.umbfy-on-dark):not(.umbfy-has-bg-image) .umbfy-lead { color: inherit; }", Css, StringComparison.Ordinal);
    }

    private static string Root()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
