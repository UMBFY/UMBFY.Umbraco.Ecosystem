using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Umbraco.Cms.Core;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

public sealed class ContentPickerScannerTests
{
    private static readonly Guid Target = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private readonly ContentPickerScanner _scanner = new();

    [Fact]
    public void CanScan_ContentPicker_ReturnsTrue()
    {
        Assert.True(_scanner.CanScan(Constants.PropertyEditors.Aliases.ContentPicker));
    }

    [Fact]
    public void CanScan_OtherEditor_ReturnsFalse()
    {
        Assert.False(_scanner.CanScan("Umbraco.TextBox"));
    }

    [Fact]
    public void Scan_GuidString_ReturnsDependency()
    {
        var ctx = CreateContext(Target.ToString());
        var result = _scanner.Scan(ctx);

        Assert.Single(result);
        Assert.Equal(Target, result[0].Target.Key);
        Assert.Equal(DependencyTargetKind.Content, result[0].Target.Kind);
    }

    [Fact]
    public void Scan_GuidObject_ReturnsDependency()
    {
        var ctx = CreateContext(Target);
        var result = _scanner.Scan(ctx);

        Assert.Single(result);
        Assert.Equal(Target, result[0].Target.Key);
    }

    [Fact]
    public void Scan_UdiString_ReturnsDependency()
    {
        var ctx = CreateContext($"umb://document/{Target:N}");
        var result = _scanner.Scan(ctx);

        Assert.Single(result);
        Assert.Equal(Target, result[0].Target.Key);
        Assert.Equal(DependencyTargetKind.Content, result[0].Target.Kind);
    }

    [Fact]
    public void Scan_GuidUdiObject_ReturnsDependency()
    {
        var ctx = CreateContext(new GuidUdi(Constants.UdiEntityType.Document, Target));
        var result = _scanner.Scan(ctx);

        Assert.Single(result);
        Assert.Equal(Target, result[0].Target.Key);
    }

    [Fact]
    public void Scan_NullValue_ReturnsEmpty()
    {
        var ctx = CreateContext(null);
        Assert.Empty(_scanner.Scan(ctx));
    }

    [Fact]
    public void Scan_InvalidString_ReturnsEmpty()
    {
        var ctx = CreateContext("not-a-guid");
        Assert.Empty(_scanner.Scan(ctx));
    }

    private static PropertyScanContext CreateContext(object? value) =>
        new(Guid.NewGuid(), "test", Constants.PropertyEditors.Aliases.ContentPicker,
            value, null, null, DependencyPath.Empty.Append("test"));
}
