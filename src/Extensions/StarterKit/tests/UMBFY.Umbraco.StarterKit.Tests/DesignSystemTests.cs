using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class DesignSystemTests
{
    private readonly DesignTokenValidator _validator = new();

    [Fact]
    public void NeutralDefaults_UseStableTokenIdentifiers()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        IReadOnlyDictionary<string, string> map = tokens.ToFlatTokenMap();

        Assert.Equal(StarterKitSchemaVersions.DesignTokens, tokens.SchemaVersion);
        Assert.Equal("#F7F7F5", map[DesignTokenIds.ColorBackground]);
        Assert.Equal("#2F5D50", map[DesignTokenIds.ColorAccent]);
        Assert.Contains(DesignTokenIds.FontFamilySans, map.Keys);
        Assert.Contains(DesignTokenIds.Space4, map.Keys);
        Assert.Contains(DesignTokenIds.ContainerDefault, map.Keys);
        Assert.Contains(DesignTokenIds.BreakpointMd, map.Keys);
        Assert.All(DesignTokenIds.All, id => Assert.True(map.ContainsKey(id), $"Missing token {id}"));
    }

    [Fact]
    public void NeutralDefaults_DoNotUseUmbfyBrandPurple()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        string flat = string.Join('|', tokens.Colors.ToTokenMap().Values);
        Assert.DoesNotContain("#7C3AED", flat, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#6366F1", flat, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("purple", flat, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validator_RejectsInvalidColorAndSchema()
    {
        DesignTokens invalid = DesignTokens.CreateNeutralDefaults() with
        {
            SchemaVersion = "wrong",
            Colors = ColorPalette.NeutralDefaults with { Accent = "not-a-color" },
        };

        DesignTokenValidationResult result = _validator.Validate(invalid);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("schema version", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, error => error.Contains(DesignTokenIds.ColorAccent, StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsExtensionCollisionWithBuiltInId()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults() with
        {
            Extensions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DesignTokenIds.ColorAccent] = "#000000",
            },
        };

        DesignTokenValidationResult result = _validator.Validate(tokens);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("collides", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Serializer_RoundTripsDeterministically()
    {
        DesignTokens original = DesignTokens.CreateNeutralDefaults() with
        {
            Extensions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["custom.radius"] = "0.5rem",
            },
        };

        string first = DesignTokenSerializer.Serialize(original);
        DesignTokens restored = DesignTokenSerializer.Deserialize(first);
        string second = DesignTokenSerializer.Serialize(restored);

        Assert.Equal(first, second);
        Assert.Equal(original.SchemaVersion, restored.SchemaVersion);
        Assert.Equal(original.Colors.Accent, restored.Colors.Accent);
        Assert.Equal("0.5rem", restored.Extensions["custom.radius"]);
        Assert.True(_validator.Validate(restored).IsValid);
    }

    [Fact]
    public void TokenIds_AreStableAndUnique()
    {
        Assert.Equal(DesignTokenIds.All.Count, DesignTokenIds.All.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(DesignTokenIds.ColorBackground, DesignTokenIds.All);
        Assert.Contains(DesignTokenIds.BreakpointXl, DesignTokenIds.All);
    }
}
