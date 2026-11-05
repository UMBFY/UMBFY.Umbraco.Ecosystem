using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Umbraco.Cms.Core;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

public sealed class MediaPickerScannerTests
{
    private static readonly Guid MediaA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid MediaB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private readonly MediaPickerScanner _scanner = new();

    [Fact]
    public void CanScan_MediaPicker3_ReturnsTrue()
    {
        Assert.True(_scanner.CanScan(Constants.PropertyEditors.Aliases.MediaPicker3));
    }

    [Fact]
    public void Scan_JsonArray_ReturnsMediaDependencies()
    {
        var json = JsonSerializer.Serialize(new[]
        {
            new { mediaKey = MediaA.ToString() },
            new { mediaKey = MediaB.ToString() },
        });

        var ctx = CreateContext(json);
        var result = _scanner.Scan(ctx);

        Assert.Equal(2, result.Count);
        Assert.All(result, d => Assert.Equal(DependencyTargetKind.Media, d.Target.Kind));
    }

    [Fact]
    public void Scan_InvalidJson_ReturnsEmpty()
    {
        var ctx = CreateContext("invalid json");
        Assert.Empty(_scanner.Scan(ctx));
    }

    [Fact]
    public void Scan_NullValue_ReturnsEmpty()
    {
        var ctx = CreateContext(null);
        Assert.Empty(_scanner.Scan(ctx));
    }

    [Fact]
    public void Scan_Null_MediaKey_Does_Not_Throw_And_Skips_Entry()
    {
        var json = $$"""
            [
              { "mediaKey": null },
              { "mediaKey": "{{MediaA}}" },
              { "mediaKey": 123 },
              { "key": "{{MediaB}}" }
            ]
            """;

        var deps = _scanner.Scan(CreateContext(json));
        Assert.Equal(2, deps.Count);
        Assert.Contains(deps, d => d.Target.Key == MediaA);
        Assert.Contains(deps, d => d.Target.Key == MediaB);
    }

    [Fact]
    public void Scan_JsonElement_Array_With_Null_MediaKey_Does_Not_Throw()
    {
        using var doc = JsonDocument.Parse($$"""
            [
              { "mediaKey": null },
              { "mediaKey": "{{MediaA}}" }
            ]
            """);

        var dep = Assert.Single(_scanner.Scan(CreateContext(doc.RootElement.Clone())));
        Assert.Equal(MediaA, dep.Target.Key);
    }

    [Fact]
    public void Scan_Malformed_Json_Array_ReturnsEmpty()
    {
        Assert.Empty(_scanner.Scan(CreateContext("[not-json")));
    }

    private static PropertyScanContext CreateContext(object? value) =>
        new(Guid.NewGuid(), "image", Constants.PropertyEditors.Aliases.MediaPicker3,
            value, null, null, DependencyPath.Empty.Append("image"));
}
