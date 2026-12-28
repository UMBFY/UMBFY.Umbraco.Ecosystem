using UMBFY.Umbraco.StarterKit.SiteBuilder.Provisioning;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.5: references inside a cloned site point at the copies, nothing else changes.</summary>
public sealed class SiteProvisioningTests
{
    private static readonly Guid Theme = Guid.Parse("6d93ce49-2fea-4421-8357-a60be17b45f9");
    private static readonly Guid ThemeCopy = Guid.Parse("11111111-2222-4333-8444-555555555555");
    private static readonly Guid Page = Guid.Parse("0b187df4-f71a-4890-b1f9-cf394f12efd1");
    private static readonly Guid PageCopy = Guid.Parse("aaaaaaaa-bbbb-4ccc-8ddd-eeeeeeeeeeee");
    private static readonly Dictionary<Guid, Guid> Map = new() { [Theme] = ThemeCopy, [Page] = PageCopy };

    [Fact]
    public void Remap_RewritesUdis_InTheirOwnNotation()
    {
        Assert.Equal("umb://document/11111111222243338444555555555555", DocumentKeyRemapper.Remap("umb://document/6d93ce492fea44218357a60be17b45f9", Map));
        Assert.Equal("umb://document/11111111222243338444555555555555,umb://document/aaaaaaaabbbb4ccc8dddeeeeeeeeeeee",
            DocumentKeyRemapper.Remap("umb://document/6d93ce492fea44218357a60be17b45f9,umb://document/0b187df4f71a4890b1f9cf394f12efd1", Map));
    }

    [Fact]
    public void Remap_RewritesDashedAndUpperCaseKeys_InsideJson()
    {
        const string json = """[{"type":"document","unique":"0B187DF4-F71A-4890-B1F9-CF394F12EFD1","url":null,"name":"Features"}]""";
        Assert.Equal("""[{"type":"document","unique":"AAAAAAAA-BBBB-4CCC-8DDD-EEEEEEEEEEEE","url":null,"name":"Features"}]""", DocumentKeyRemapper.Remap(json, Map));
    }

    [Fact]
    public void Remap_LeavesUnknownKeysMediaAndLongerHexRunsAlone()
    {
        const string media = "umb://media/6d93ce492fea44218357a60be17b45f9";
        Assert.NotEqual(media, DocumentKeyRemapper.Remap(media, Map)); // the key itself matches: media and documents never share keys
        const string other = """{"contentKey":"57ced2bc-b006-43a6-80cc-4e4e4d133773","colour":"#1E3A5F"}""";
        Assert.Same(other, DocumentKeyRemapper.Remap(other, Map));
        const string longer = "6d93ce492fea44218357a60be17b45f9ab";
        Assert.Same(longer, DocumentKeyRemapper.Remap(longer, Map));
        Assert.Same(string.Empty, DocumentKeyRemapper.Remap(string.Empty, Map));
    }

    [Theory]
    [InlineData("CampCo theme", "CampCo", "Northwind", "Northwind theme")]
    [InlineData("Main menu", "CampCo", "Northwind", "Main menu")]
    [InlineData("CampCo", "CampCo", "Northwind", "Northwind")]
    [InlineData(null, "CampCo", "Northwind", null)]
    public void Rename_ReplacesTheSiteNamePrefixOnly(string? current, string source, string target, string? expected) =>
        Assert.Equal(expected, SiteProvisioningService.Rename(current, source, target));
}
