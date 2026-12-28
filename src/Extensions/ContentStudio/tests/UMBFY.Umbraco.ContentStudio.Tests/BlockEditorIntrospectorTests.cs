using System.Reflection;
using System.Text.Json.Nodes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BlockEditorIntrospectorTests
{
    private static readonly Guid AreaKey = Guid.Parse("aaaaaaaa-1111-2222-3333-bbbbbbbbbbbb");
    private static readonly Guid ContentKey = Guid.Parse("cccccccc-1111-2222-3333-dddddddddddd");
    private static readonly Guid TileKey = Guid.Parse("eeeeeeee-1111-2222-3333-ffffffffffff");

    [Fact]
    public void JsonEmptySpecifiedAllowance_IsOpen_NotRestricted()
    {
        IDataType dataType = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "allowAtRoot": true,
                  "areas": [{
                    "key": "{{AreaKey}}",
                    "alias": "openSlot",
                    "specifiedAllowance": []
                  }]
                }]
                """)!,
        });

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string> { [ContentKey] = "container" });

        Assert.NotNull(profile);
        BlockAreaCapability area = Assert.Single(Assert.Single(profile!.Blocks).Areas);
        Assert.Equal(AreaAllowanceKind.Open, area.AllowanceKind);
        Assert.Empty(area.AllowedElementTypeKeys);
    }

    [Fact]
    public void JsonMissingSpecifiedAllowance_IsUnknown()
    {
        IDataType dataType = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "areas": [{
                    "key": "{{AreaKey}}",
                    "alias": "mystery"
                  }]
                }]
                """)!,
        });

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string> { [ContentKey] = "container" });

        Assert.NotNull(profile);
        BlockAreaCapability area = Assert.Single(Assert.Single(profile!.Blocks).Areas);
        Assert.Equal(AreaAllowanceKind.Unknown, area.AllowanceKind);
    }

    [Fact]
    public void JsonRestrictedAllowance_CapturesAllowedKeys()
    {
        IDataType dataType = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "areas": [{
                    "key": "{{AreaKey}}",
                    "alias": "tileOnly",
                    "specifiedAllowance": [{ "elementTypeKey": "{{TileKey}}" }]
                  }]
                }]
                """)!,
        });

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string>
            {
                [ContentKey] = "container",
                [TileKey] = "tile",
            });

        Assert.NotNull(profile);
        BlockAreaCapability area = Assert.Single(Assert.Single(profile!.Blocks).Areas);
        Assert.Equal(AreaAllowanceKind.Restricted, area.AllowanceKind);
        Assert.Equal(TileKey, Assert.Single(area.AllowedElementTypeKeys));
        Assert.Equal("tile", Assert.Single(area.AllowedElementTypeAliases));
    }

    [Fact]
    public void JsonMalformedAllowanceEntries_AreUnknown_NotOpen()
    {
        IDataType dataType = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "areas": [{
                    "key": "{{AreaKey}}",
                    "alias": "bad",
                    "specifiedAllowance": [
                      { "elementTypeKey": "not-a-uuid" },
                      "plain-string"
                    ]
                  }]
                }]
                """)!,
        });

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string> { [ContentKey] = "container" });

        Assert.NotNull(profile);
        BlockAreaCapability area = Assert.Single(Assert.Single(profile!.Blocks).Areas);
        Assert.Equal(AreaAllowanceKind.Unknown, area.AllowanceKind);
        Assert.Empty(area.AllowedElementTypeKeys);
    }

    [Fact]
    public void JsonPartiallyMalformedAllowance_IsUnknown_NotRestricted()
    {
        IDataType dataType = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "areas": [{
                    "key": "{{AreaKey}}",
                    "alias": "mixed",
                    "specifiedAllowance": [
                      { "elementTypeKey": "{{TileKey}}" },
                      { "elementTypeKey": "not-a-uuid" }
                    ]
                  }]
                }]
                """)!,
        });

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string>
            {
                [ContentKey] = "container",
                [TileKey] = "tile",
            });

        Assert.NotNull(profile);
        BlockAreaCapability area = Assert.Single(Assert.Single(profile!.Blocks).Areas);
        Assert.Equal(AreaAllowanceKind.Unknown, area.AllowanceKind);
        Assert.Empty(area.AllowedElementTypeKeys);
    }

    [Fact]
    public void JsonPartiallyMalformedColumnSpanOptions_AreUnknown_NotPermissive()
    {
        IDataType dataType = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "columnSpanOptions": [
                    { "columnSpan": 6 },
                    "bad-entry"
                  ]
                }]
                """)!,
        });

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string> { [ContentKey] = "tile" });

        Assert.NotNull(profile);
        BlockTypeCapability block = Assert.Single(profile!.Blocks);
        Assert.True(block.ColumnSpanOptionsUnknown);
        Assert.Empty(block.ColumnSpanOptions);
        Assert.Null(block.MinColumnSpan);
        Assert.Null(block.MaxColumnSpan);
    }

    [Fact]
    public void JsonAllowanceObject_IsUnknown_NotOpen()
    {
        IDataType dataType = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "areas": [{
                    "key": "{{AreaKey}}",
                    "alias": "obj",
                    "specifiedAllowance": { "elementTypeKey": "{{TileKey}}" }
                  }]
                }]
                """)!,
        });

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string> { [ContentKey] = "container", [TileKey] = "tile" });

        Assert.NotNull(profile);
        Assert.Equal(AreaAllowanceKind.Unknown, Assert.Single(Assert.Single(profile!.Blocks).Areas).AllowanceKind);
    }

    [Fact]
    public void JsonColumnSpanOptions_ArePreservedExactly()
    {
        IDataType dataType = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "columnSpanOptions": [
                    { "columnSpan": 4 },
                    { "columnSpan": 8 },
                    { "columnSpan": 12 }
                  ],
                  "rowMinSpan": 1,
                  "rowMaxSpan": 3,
                  "areas": []
                }]
                """)!,
        });

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string> { [ContentKey] = "container" });

        Assert.NotNull(profile);
        BlockTypeCapability block = Assert.Single(profile!.Blocks);
        Assert.Equal(new[] { 4, 8, 12 }, block.ColumnSpanOptions);
        Assert.Equal(4, block.MinColumnSpan);
        Assert.Equal(12, block.MaxColumnSpan);
        Assert.Equal(1, block.RowMinSpan);
        Assert.Equal(3, block.RowMaxSpan);

        IDataType altered = DataTypeProxy.CreateBlockGrid(new Dictionary<string, object>
        {
            ["blocks"] = JsonNode.Parse(
                $$"""
                [{
                  "contentElementTypeKey": "{{ContentKey}}",
                  "columnSpanOptions": [{ "columnSpan": 6 }],
                  "rowMinSpan": 1,
                  "rowMaxSpan": 3,
                  "areas": []
                }]
                """)!,
        });
        BlockEditorProfile? alteredProfile = new BlockEditorIntrospector().TryCreate(
            altered,
            new Dictionary<Guid, string> { [ContentKey] = "container" });
        Assert.NotNull(alteredProfile);
        Assert.NotEqual(profile.ConfigurationFingerprint, alteredProfile!.ConfigurationFingerprint);
    }

    [Fact]
    public void TypedFallbackWithoutJsonBlocks_MarksAreasUnknown()
    {
        // Empty ConfigurationData forces the typed BlockGridConfiguration path.
        var typed = new BlockGridConfiguration
        {
            Blocks =
            [
                new BlockGridConfiguration.BlockGridBlockConfiguration
                {
                    ContentElementTypeKey = ContentKey,
                    Areas =
                    [
                        new BlockGridConfiguration.BlockGridAreaConfiguration
                        {
                            Key = AreaKey,
                            Alias = "typedOnly",
                            MinAllowed = 0,
                            MaxAllowed = 1,
                        },
                    ],
                },
            ],
        };

        IDataType dataType = DataTypeProxy.CreateBlockGrid(
            configuration: new Dictionary<string, object>(),
            configurationObject: typed);

        BlockEditorProfile? profile = new BlockEditorIntrospector().TryCreate(
            dataType,
            new Dictionary<Guid, string> { [ContentKey] = "container" });

        Assert.NotNull(profile);
        BlockAreaCapability area = Assert.Single(Assert.Single(profile!.Blocks).Areas);
        Assert.Equal(AreaAllowanceKind.Unknown, area.AllowanceKind);
        Assert.Empty(area.AllowedElementTypeKeys);
    }

    // Must remain unsealed — DispatchProxy generates a subclass.
    private class DataTypeProxy : DispatchProxy
    {
        private Guid _key;
        private string _editorAlias = string.Empty;
        private string? _name;
        private IDictionary<string, object> _configuration = new Dictionary<string, object>();
        private object? _configurationObject;

        public static IDataType CreateBlockGrid(
            IDictionary<string, object> configuration,
            object? configurationObject = null)
        {
            var proxy = Create<IDataType, DataTypeProxy>()
                ?? throw new InvalidOperationException("Unable to proxy IDataType.");
            var impl = (DataTypeProxy)(object)proxy;
            impl._key = Guid.Parse("99999999-9999-9999-9999-999999999999");
            impl._editorAlias = Constants.PropertyEditors.Aliases.BlockGrid;
            impl._name = "Test Block Grid";
            impl._configuration = configuration;
            impl._configurationObject = configurationObject;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            string name = targetMethod?.Name ?? string.Empty;
            return name switch
            {
                "get_Key" => _key,
                "get_Name" => _name,
                "get_EditorAlias" => _editorAlias,
                "get_ConfigurationData" => _configuration,
                "get_ConfigurationObject" => _configurationObject,
                _ => throw new InvalidOperationException($"Unexpected IDataType member {name} in introspector test."),
            };
        }
    }
}
