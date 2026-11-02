using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Umbraco.Cms.Core;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

/// <summary>
/// Regression: JsonElement.TryGetGuid throws on Null — same class as Multi URL Picker unique:null.
/// </summary>
public sealed class RichTextScannerNullGuidTests
{
    private static readonly Guid Doc = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Media = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private readonly RichTextScanner _scanner = new();

    [Fact]
    public void TipTap_Null_Unique_Attrs_Do_Not_Throw()
    {
        var json = $$"""
            {
              "type": "doc",
              "content": [
                {
                  "type": "umbLink",
                  "attrs": { "unique": null, "type": "document" }
                },
                {
                  "type": "umbLink",
                  "attrs": { "unique": "{{Doc}}", "type": "document" }
                }
              ]
            }
            """;

        var deps = _scanner.Scan(CreateContext(json));
        Assert.Contains(deps, d => d.Target.Key == Doc);
    }

    [Fact]
    public void TipTap_Null_MediaKey_Does_Not_Throw()
    {
        var json = $$"""
            {
              "type": "doc",
              "content": [
                {
                  "type": "umbImage",
                  "attrs": { "mediaKey": null }
                },
                {
                  "type": "umbImage",
                  "attrs": { "mediaKey": "{{Media}}" }
                }
              ]
            }
            """;

        var deps = _scanner.Scan(CreateContext(json));
        Assert.Contains(deps, d => d.Target.Key == Media && d.Target.Kind == DependencyTargetKind.Media);
    }

    [Theory]
    [InlineData("""{"type":"doc","content":[{"type":"umbLink","attrs":{"unique":123}}]}""")]
    [InlineData("""{"type":"doc","content":[{"type":"umbLink","attrs":{"unique":true}}]}""")]
    [InlineData("""{"type":"doc","content":[{"type":"umbLink","attrs":{"unique":{}}}]}""")]
    public void Wrong_Attr_Token_Types_Do_Not_Throw(string json)
    {
        Assert.Empty(_scanner.Scan(CreateContext(json)));
    }

    private static PropertyScanContext CreateContext(object? value) =>
        new(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "body",
            Constants.PropertyEditors.Aliases.RichText,
            value,
            null,
            null,
            DependencyPath.Empty.Append("body"));
}
