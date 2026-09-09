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

    private static PropertyScanContext CreateContext(object? value) =>
        new(Guid.NewGuid(), "image", Constants.PropertyEditors.Aliases.MediaPicker3,
            value, null, null, DependencyPath.Empty.Append("image"));
}
