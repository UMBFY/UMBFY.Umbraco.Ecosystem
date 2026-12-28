using UMBFY.Umbraco.ContentStudio.Generation;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class RichTextSubsetSanitizerTests
{
    [Theory]
    [InlineData("<p>ok</p>", true)]
    [InlineData("<p><a href=\"https://example.com\">link</a></p>", true)]
    [InlineData("<p><a href=\"mailto:a@b.c\">mail</a></p>", true)]
    [InlineData("<p><a href=\"#section\">anchor</a></p>", true)]
    [InlineData("<script>x</script>", false)]
    [InlineData("<p onclick=\"x()\">no</p>", false)]
    [InlineData("<p><a href=\"javascript:alert(1)\">x</a></p>", false)]
    [InlineData("<iframe src=\"https://evil\"></iframe>", false)]
    public void Sanitize_AcceptsOrRejectsPerPolicy(string html, bool accepted)
    {
        RichTextSubsetSanitizer.SanitizeResult result = RichTextSubsetSanitizer.Sanitize(html);
        Assert.Equal(accepted, result.Accepted);
    }

    [Fact]
    public void Sanitize_StripsUnknownTags_ButKeepsText()
    {
        RichTextSubsetSanitizer.SanitizeResult result =
            RichTextSubsetSanitizer.Sanitize("<p>Hello <span>world</span></p>");
        Assert.True(result.Accepted);
        Assert.DoesNotContain("<span>", result.NormalizedHtml);
        Assert.Contains("world", result.NormalizedHtml);
    }

    [Fact]
    public void IsAllowedHref_RejectsDataAndJavascript()
    {
        Assert.False(RichTextSubsetSanitizer.IsAllowedHref("javascript:alert(1)"));
        Assert.False(RichTextSubsetSanitizer.IsAllowedHref("data:text/html,hi"));
        Assert.True(RichTextSubsetSanitizer.IsAllowedHref("https://example.com/path"));
        Assert.True(RichTextSubsetSanitizer.IsAllowedHref("/relative/path"));
    }
}
