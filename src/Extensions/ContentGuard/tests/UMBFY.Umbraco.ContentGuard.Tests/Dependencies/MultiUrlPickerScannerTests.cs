using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Umbraco.Cms.Core;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

public sealed class MultiUrlPickerScannerTests
{
    private static readonly Guid About = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid AnotherPage = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid MediaKey = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid MissingTarget = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    private readonly MultiUrlPickerScanner _scanner = new();

    [Fact]
    public void CanScan_MultiUrlPicker_ReturnsTrue()
    {
        Assert.True(_scanner.CanScan(Constants.PropertyEditors.Aliases.MultiUrlPicker));
    }

    [Fact]
    public void CanScan_OtherEditor_ReturnsFalse()
    {
        Assert.False(_scanner.CanScan(Constants.PropertyEditors.Aliases.ContentPicker));
    }

    [Fact]
    public void Contact_Link_To_About_Creates_Content_Dependency()
    {
        var json = JsonSerializer.Serialize(new[]
        {
            new { name = "About", udi = $"umb://document/{About:N}" },
        });

        var deps = _scanner.Scan(CreateContext(json));
        var dep = Assert.Single(deps);
        Assert.Equal(About, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Content, dep.Target.Kind);
        Assert.Equal(DependencyType.ContentReference, dep.Type);
        Assert.Equal("link", dep.Source.PropertyAlias);
        Assert.Contains("link", dep.Path.ToString());
    }

    [Fact]
    public void Unique_Document_Link_Creates_Content_Dependency()
    {
        var json = JsonSerializer.Serialize(new[]
        {
            new { name = "About", type = "document", unique = About.ToString() },
        });

        var dep = Assert.Single(_scanner.Scan(CreateContext(json)));
        Assert.Equal(About, dep.Target.Key);
        Assert.Equal(DependencyType.ContentReference, dep.Type);
    }

    [Fact]
    public void Media_Udi_Creates_Media_Dependency()
    {
        var json = JsonSerializer.Serialize(new[]
        {
            new { name = "Orderslip", udi = $"umb://media/{MediaKey:N}" },
        });

        var dep = Assert.Single(_scanner.Scan(CreateContext(json)));
        Assert.Equal(MediaKey, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Media, dep.Target.Kind);
        Assert.Equal(DependencyType.MediaReference, dep.Type);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("mailto:test@example.com")]
    [InlineData("tel:+123456")]
    public void External_Urls_Do_Not_Create_Internal_Dependencies(string url)
    {
        var json = JsonSerializer.Serialize(new[]
        {
            new { name = "External", url, type = "external" },
        });

        Assert.Empty(_scanner.Scan(CreateContext(json)));
    }

    [Fact]
    public void External_Url_Without_Type_Is_Ignored()
    {
        var json = JsonSerializer.Serialize(new[]
        {
            new { name = "Example", url = "https://example.com" },
        });

        Assert.Empty(_scanner.Scan(CreateContext(json)));
    }

    [Fact]
    public void Missing_Internal_Target_Udi_Is_Preserved()
    {
        var json = JsonSerializer.Serialize(new[]
        {
            new { name = "Gone", udi = $"umb://document/{MissingTarget:N}" },
        });

        var dep = Assert.Single(_scanner.Scan(CreateContext(json)));
        Assert.Equal(MissingTarget, dep.Target.Key);
        Assert.Equal(DependencyType.ContentReference, dep.Type);
    }

    [Fact]
    public void Mixed_Links_Emit_Only_Internal_Edges()
    {
        var json = JsonSerializer.Serialize(new object[]
        {
            new { name = "About", udi = $"umb://document/{About:N}" },
            new { name = "External", url = "https://example.com", type = "external" },
            new { name = "Media", udi = $"umb://media/{MediaKey:N}" },
            new { name = "Mail", url = "mailto:test@example.com" },
        });

        var deps = _scanner.Scan(CreateContext(json));
        Assert.Equal(2, deps.Count);
        Assert.Contains(deps, d => d.Target.Key == About && d.Target.Kind == DependencyTargetKind.Content);
        Assert.Contains(deps, d => d.Target.Key == MediaKey && d.Target.Kind == DependencyTargetKind.Media);
    }

    [Fact]
    public void Malformed_Json_Returns_Empty()
    {
        Assert.Empty(_scanner.Scan(CreateContext("[not-json")));
    }

    [Fact]
    public void Truncated_Json_Array_Returns_Empty()
    {
        Assert.Empty(_scanner.Scan(CreateContext("""[{ "unique":""")));
    }

    [Fact]
    public void Null_Value_Returns_Empty()
    {
        Assert.Empty(_scanner.Scan(CreateContext(null)));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("[]")]
    public void Empty_Or_Whitespace_Values_Return_Empty(string value)
    {
        Assert.Empty(_scanner.Scan(CreateContext(value)));
    }

    [Fact]
    public void Null_Unique_Does_Not_Throw_And_Creates_No_Dependency()
    {
        // Real Umbraco 17.6.x Multi URL Picker persistence can serialize optional identity as null.
        var deps = _scanner.Scan(CreateContext("""[{"unique":null}]"""));
        Assert.Empty(deps);
    }

    [Fact]
    public void Missing_Unique_Creates_No_Dependency()
    {
        Assert.Empty(_scanner.Scan(CreateContext("""[{"name":"Example"}]""")));
    }

    [Fact]
    public void Empty_Unique_Creates_No_Dependency()
    {
        Assert.Empty(_scanner.Scan(CreateContext("""[{"unique":""}]""")));
    }

    [Fact]
    public void Invalid_Unique_Creates_No_Dependency()
    {
        Assert.Empty(_scanner.Scan(CreateContext("""[{"unique":"not-a-guid"}]""")));
    }

    [Theory]
    [InlineData("""{"unique":123}""")]
    [InlineData("""{"unique":true}""")]
    [InlineData("""{"unique":{}}""")]
    [InlineData("""{"unique":[]}""")]
    public void Wrong_Unique_Token_Types_Do_Not_Throw(string entry)
    {
        Assert.Empty(_scanner.Scan(CreateContext($"[{entry}]")));
    }

    [Fact]
    public void Unique_Media_Type_Creates_Media_Dependency()
    {
        var json = JsonSerializer.Serialize(new[]
        {
            new { name = "Asset", type = "media", unique = MediaKey.ToString() },
        });

        var dep = Assert.Single(_scanner.Scan(CreateContext(json)));
        Assert.Equal(MediaKey, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Media, dep.Target.Kind);
        Assert.Equal(DependencyType.MediaReference, dep.Type);
    }

    [Fact]
    public void Mixed_Valid_And_Invalid_Unique_Entries_Retain_Valid_Dependencies()
    {
        var json = $$"""
            [
              { "unique": "{{About}}" },
              { "unique": null },
              { "unique": "invalid" },
              { "unique": "{{AnotherPage}}" },
              { "unique": 123 },
              { "name": "External", "url": "https://example.com", "type": "external" }
            ]
            """;

        var deps = _scanner.Scan(CreateContext(json));
        Assert.Equal(2, deps.Count);
        Assert.Contains(deps, d => d.Target.Key == About && d.Target.Kind == DependencyTargetKind.Content);
        Assert.Contains(deps, d => d.Target.Key == AnotherPage && d.Target.Kind == DependencyTargetKind.Content);
    }

    [Fact]
    public void Anchor_And_Protocol_Relative_Urls_Do_Not_Create_Internal_Dependencies()
    {
        var json = JsonSerializer.Serialize(new object[]
        {
            new { name = "Anchor", url = "#section-anchor" },
            new { name = "Cdn", url = "//cdn.example.com/a.css", type = "external" },
        });

        Assert.Empty(_scanner.Scan(CreateContext(json)));
    }

    [Fact]
    public void JsonElement_Array_With_Null_Unique_Does_Not_Throw()
    {
        using var doc = JsonDocument.Parse($$"""
            [
              { "unique": "{{About}}" },
              { "unique": null }
            ]
            """);

        var deps = _scanner.Scan(CreateContext(doc.RootElement.Clone()));
        var dep = Assert.Single(deps);
        Assert.Equal(About, dep.Target.Key);
    }

    private static PropertyScanContext CreateContext(object? value) =>
        new(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "link",
            Constants.PropertyEditors.Aliases.MultiUrlPicker,
            value,
            null,
            null,
            DependencyPath.Empty.Append("link"));
}
