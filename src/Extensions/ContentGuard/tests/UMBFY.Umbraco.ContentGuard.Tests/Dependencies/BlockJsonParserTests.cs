using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

public sealed class BlockJsonParserTests
{
    [Fact]
    public void ParseBlockValue_ValidJson_ReturnsElements()
    {
        var json = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "hero",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["title"] = "Hello",
                }
            }
        });

        var elements = BlockJsonParser.ParseBlockValue(json, DependencyPath.Empty);

        Assert.Single(elements);
        Assert.Equal("hero", elements[0].ContentTypeAlias);
        Assert.True(elements[0].PropertyValues.ContainsKey("title"));
    }

    [Fact]
    public void ParseBlockValue_IncludesSettingsData()
    {
        var json = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "block",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["value"] = "x",
                }
            },
            settingsData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "blockSettings",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["color"] = "red",
                }
            }
        });

        var elements = BlockJsonParser.ParseBlockValue(json, DependencyPath.Empty);

        Assert.Equal(2, elements.Count);
    }

    [Fact]
    public void ParseBlockValue_InvalidJson_ReturnsEmpty()
    {
        Assert.Empty(BlockJsonParser.ParseBlockValue("not-json", DependencyPath.Empty));
    }

    [Fact]
    public void ParseBlockValue_EmptyContentData_ReturnsEmpty()
    {
        var json = JsonSerializer.Serialize(new { contentData = Array.Empty<object>() });
        Assert.Empty(BlockJsonParser.ParseBlockValue(json, DependencyPath.Empty));
    }

    [Fact]
    public void ParseBlockValue_StripsMetadataKeys()
    {
        var json = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "block",
                    ["contentTypeKey"] = Guid.NewGuid().ToString(),
                    ["key"] = Guid.NewGuid().ToString(),
                    ["udi"] = "umb://element/" + Guid.NewGuid().ToString("N"),
                    ["myProp"] = "value",
                }
            }
        });

        var elements = BlockJsonParser.ParseBlockValue(json, DependencyPath.Empty);

        Assert.Single(elements);
        Assert.Single(elements[0].PropertyValues);
        Assert.True(elements[0].PropertyValues.ContainsKey("myProp"));
    }

    [Fact]
    public void ParseBlockValue_ModernValuesArray_ExtractsEditorAlias()
    {
        var target = Guid.NewGuid();
        var json = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new
                {
                    contentTypeKey = Guid.NewGuid(),
                    key = Guid.NewGuid(),
                    values = new object[]
                    {
                        new
                        {
                            alias = "cta",
                            editorAlias = "Umbraco.ContentPicker",
                            culture = (string?)null,
                            segment = (string?)null,
                            value = target.ToString(),
                        },
                    },
                },
            },
        });

        var elements = BlockJsonParser.ParseBlockValue(json, DependencyPath.Empty);

        Assert.Single(elements);
        Assert.Equal("block", elements[0].ContentTypeAlias);
        Assert.Equal(target.ToString(), elements[0].PropertyValues["cta"]);
        Assert.Equal("Umbraco.ContentPicker", elements[0].PropertyEditorAliases["cta"]);
    }
}
