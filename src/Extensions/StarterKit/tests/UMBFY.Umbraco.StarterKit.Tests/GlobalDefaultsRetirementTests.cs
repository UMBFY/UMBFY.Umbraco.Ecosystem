using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core;
using Xunit;
using static UMBFY.Umbraco.StarterKit.SiteBuilder.Settings.HeaderFooterConsolidation;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.11: every website takes over what it inherited from Global Defaults, then Global Defaults goes.</summary>
public sealed class GlobalDefaultsRetirementTests
{
    private static Values V(params (string Alias, object? Value)[] values) =>
        new(values.ToDictionary(v => v.Alias, v => v.Value));

    [Theory]
    [InlineData("phone", Constants.PropertyEditors.Aliases.TextBox, true)]
    [InlineData("cookieBannerText", Constants.PropertyEditors.Aliases.TextArea, true)]
    [InlineData("cookieBanner", Constants.PropertyEditors.Aliases.Boolean, false)] // switches were never inherited
    public void OnlyFieldsTheChainInherited_AreCopied(string alias, string editor, bool expected) =>
        Assert.Equal(expected, GlobalDefaultsRetirement.IsInherited(alias, editor));

    [Fact]
    public void Domains_AreNeverCopied() =>
        Assert.All(
            [SiteBuilderAliases.PrimaryDomain, SiteBuilderAliases.RedirectToPrimaryDomain, SiteBuilderAliases.StagingDomains],
            alias => Assert.False(GlobalDefaultsRetirement.IsInherited(alias, Constants.PropertyEditors.Aliases.TextBox)));

    [Fact]
    public void AWebsite_TakesOnlyTheValuesItLeftEmpty()
    {
        Values global = V(("phone", "+1 555 0100"), ("email", "hello@example.test"), ("tagline", ""));
        Values site = V(("phone", "+44 20 0000"), ("email", "  "));
        Assert.Equal(["email"], GlobalDefaultsRetirement.Missing(site, global, ["phone", "email", "tagline"]));
    }

    [Fact]
    public void References_AreFoundInBothKeyForms()
    {
        Guid a = Guid.NewGuid();
        Guid b = Guid.NewGuid();
        string stored = $"umb://document/{a:N},{{\"contentKey\":\"{b:D}\"}}";
        Assert.Equal([a, b], GlobalDefaultsRetirement.KeysIn(stored));
        Assert.Empty(GlobalDefaultsRetirement.KeysIn("[\"centered\"]"));
        Assert.Empty(GlobalDefaultsRetirement.KeysIn(null));
    }

    [Fact]
    public void References_ArePointedAtTheCopy_InEitherFormAndCase()
    {
        Guid original = Guid.NewGuid();
        Guid copy = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        string stored = $"umb://document/{original:N} {original.ToString("D").ToUpperInvariant()} umb://document/{other:N}";
        string rewritten = GlobalDefaultsRetirement.Rewrite(stored, new Dictionary<Guid, Guid> { [original] = copy });
        Assert.Equal($"umb://document/{copy:N} {copy:D} umb://document/{other:N}", rewritten);
    }

    [Theory]
    [InlineData("a", "a", true)]
    [InlineData(1, "1", true)]
    [InlineData(null, null, true)]
    [InlineData("a", "b", false)]
    [InlineData(null, "", false)]
    public void ADraftIsOnlySaved_WhenTheChangeAltersAValue(object? before, object? after, bool same) =>
        Assert.Equal(same, ContentVersions.SameValue(before, after));
}
