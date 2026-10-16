using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.SiteBuilder.VisualEdit;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class DraftBlockRenderTests
{
    [Fact]
    public void HeadingValue_Parse_FromJsonObjectAndString()
    {
        HeadingValue fromString = HeadingValue.Parse("Hello");
        Assert.Equal("Hello", fromString.Text);

        using JsonDocument doc = JsonDocument.Parse("""{"text":"Title","element":"h1","eyebrow":"New","weight":"l"}""");
        HeadingValue fromJson = HeadingValue.Parse(doc.RootElement, "h2");
        Assert.Equal("Title", fromJson.Text);
        Assert.Equal("h1", fromJson.Element);
        Assert.Equal("New", fromJson.Eyebrow);
        Assert.Equal("l", fromJson.Weight);
    }

    [Fact]
    public void WrapDocument_IncludesNoIndexAndPatchBridge()
    {
        string doc = DraftBlockRenderService.WrapDocument("<section data-umbfy-component=\"hero\">x</section>", "body{color:red}", null);
        Assert.Contains("noindex", doc, StringComparison.Ordinal);
        Assert.Contains("umbfy-visual-patch", doc, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-theme-css", doc, StringComparison.Ordinal);
        Assert.Contains("umbfy-site.css", doc, StringComparison.Ordinal);
        Assert.Contains("applyPatch", doc, StringComparison.Ordinal);
    }

    [Fact]
    public void WrapDocument_NeutralisesStyleBreakout()
    {
        string doc = DraftBlockRenderService.WrapDocument("<p>x</p>", "</style><script>alert(1)</script>", null);
        // Theme CSS is neutralised so a pasted "</style>" cannot close the preview style element.
        Assert.Contains("<\\/style>", doc, StringComparison.Ordinal);
        Assert.DoesNotContain("data-umbfy-theme-css></style><script>alert", doc, StringComparison.Ordinal);
    }
}
