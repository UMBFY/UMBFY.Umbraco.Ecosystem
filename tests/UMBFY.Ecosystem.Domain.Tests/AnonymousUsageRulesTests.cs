using UMBFY.Ecosystem.Application.Services;
using Xunit;

namespace UMBFY.Ecosystem.Domain.Tests;

/// <summary>Anonymous usage reports: only versions and package ids, nothing that identifies a site.</summary>
public sealed class AnonymousUsageRulesTests
{
    private static AnonymousUsageReportRequest Valid() => new()
    {
        AnonymousId = Guid.NewGuid(),
        UmbracoVersion = "18.0.1",
        HubVersion = "1.0.0",
        Environment = "Production",
        Packages = [new("UMBFY.Umbraco.StarterKit", "0.103.0"), new("UMBFY.Umbraco.Hub", "1.0.0-rc.1")],
    };

    [Fact]
    public void ValidReport_HasNoErrors() => Assert.Empty(AnonymousUsageRules.Validate(Valid()));

    [Fact]
    public void Requires_Id_And_Packages()
    {
        Assert.NotEmpty(AnonymousUsageRules.Validate(null));
        Assert.NotEmpty(AnonymousUsageRules.Validate(new AnonymousUsageReportRequest { AnonymousId = Guid.Empty, Packages = Valid().Packages }));
        Assert.NotEmpty(AnonymousUsageRules.Validate(new AnonymousUsageReportRequest { AnonymousId = Guid.NewGuid(), Packages = [] }));
    }

    [Theory]
    [InlineData("https://acme.example/", "1.0.0")]
    [InlineData("UMBFY.Umbraco.Hub", "1.0.0 <script>")]
    [InlineData("UMBFY Umbraco Hub", "1.0.0")]
    [InlineData("", "1.0.0")]
    public void FreeText_InPackages_IsRefused(string id, string version) =>
        Assert.NotEmpty(AnonymousUsageRules.Validate(new AnonymousUsageReportRequest
        {
            AnonymousId = Guid.NewGuid(),
            Packages = [new(id, version)],
        }));

    [Fact]
    public void TooManyPackages_And_BadVersions_AreRefused()
    {
        Assert.NotEmpty(AnonymousUsageRules.Validate(new AnonymousUsageReportRequest
        {
            AnonymousId = Guid.NewGuid(),
            Packages = Enumerable.Range(0, 41).Select(i => new AnonymousUsagePackage($"P{i}", "1.0.0")).ToArray(),
        }));
        Assert.NotEmpty(AnonymousUsageRules.Validate(new AnonymousUsageReportRequest
        {
            AnonymousId = Guid.NewGuid(),
            UmbracoVersion = "eighteen point one",
            Packages = Valid().Packages,
        }));
    }

    [Theory]
    [InlineData("production", "Production")]
    [InlineData("Staging", "Staging")]
    [InlineData("my laptop", "Unknown")]
    [InlineData(null, "Unknown")]
    public void Environment_IsNormalised(string? input, string expected) =>
        Assert.Equal(expected, AnonymousUsageRules.NormalizeEnvironment(input));

    [Theory]
    [InlineData("18.0.1", "18")]
    [InlineData("17", "17")]
    [InlineData(null, "Unknown")]
    [InlineData("v18", "Unknown")]
    public void Major_IsTheFirstNumber(string? version, string expected) =>
        Assert.Equal(expected, AnonymousUsageRules.Major(version));
}
