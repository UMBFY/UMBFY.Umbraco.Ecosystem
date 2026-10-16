using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class VisualEditorPreviewTests
{
    [Fact]
    public void AnnotateBlockKey_InjectsAttributeOnRootElement()
    {
        Guid key = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        string html = """<section class="umbfy-hero" data-umbfy-component="hero"><h1>Hi</h1></section>""";
        string annotated = UmbfyBlockRenderer.AnnotateBlockKey(html, key);
        Assert.Contains("data-umbfy-block-key=\"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee\"", annotated, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-component=\"hero\"", annotated, StringComparison.Ordinal);
        Assert.StartsWith("<section ", annotated, StringComparison.Ordinal);
    }

    [Fact]
    public void AnnotateBlockKey_IsIdempotentAndSkipsEmpty()
    {
        Guid key = Guid.Parse("11111111-2222-3333-4444-555555555555");
        string once = UmbfyBlockRenderer.AnnotateBlockKey("<div data-umbfy-component=\"cta-banner\">x</div>", key);
        string twice = UmbfyBlockRenderer.AnnotateBlockKey(once, key);
        Assert.Equal(once, twice);
        Assert.Equal(string.Empty, UmbfyBlockRenderer.AnnotateBlockKey(string.Empty, key));
        Assert.Equal("<p>x</p>", UmbfyBlockRenderer.AnnotateBlockKey("<p>x</p>", Guid.Empty));
    }

    [Fact]
    public void VisualEditPreview_QueryKey_IsStable()
    {
        Assert.Equal("umbfyVisualEdit", VisualEditPreview.QueryKey);
    }
}
