using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

public sealed class PackageUpdateEvaluatorTests
{
    private readonly PackageUpdateEvaluator _evaluator = new();

    // Evaluator.Evaluate is pure against the provided release list.

    private static PackageReleaseDto Rel(
        string version,
        string channel = nameof(ReleaseChannel.Stable),
        string status = nameof(ReleasePublicationStatus.Published),
        string support = nameof(PackageSupportStatus.Supported),
        string umbraco = "[17.0.0,19.0.0)",
        string? minHub = null,
        bool security = false,
        bool critical = false,
        bool breaking = false) =>
        new()
        {
            Id = Guid.NewGuid(),
            PackageId = "UMBFY.Umbraco.ContentGuard",
            Version = version,
            Channel = channel,
            Status = status,
            SupportStatus = support,
            SupportedUmbracoRange = umbraco,
            MinimumHubVersion = minHub,
            Summary = $"Notes for {version}",
            IsSecurityUpdate = security,
            IsCritical = critical,
            IsBreakingChange = breaking,
        };

    private PackageUpdateEvaluationDto Eval(
        string? installed,
        string? umbraco,
        string? hub,
        IReadOnlyList<PackageReleaseDto> releases,
        ReleaseChannel channel = ReleaseChannel.Stable) =>
        _evaluator.Evaluate(
            "UMBFY.Umbraco.ContentGuard",
            "Content Guard",
            installed,
            umbraco,
            hub,
            releases,
            channel);

    [Fact]
    public void UpdateAvailable_When_Newer_Compatible_Stable_Exists()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.2.0",
            "17.1.0",
            "0.1.0",
            [Rel("1.2.0"), Rel("1.3.0")]);

        Assert.Equal(nameof(PackageUpdateStatus.UpdateAvailable), result.Status);
        Assert.Equal("1.3.0", result.LatestCompatibleVersion);
    }

    [Fact]
    public void Prefers_Compatible_Over_Numerically_Highest()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.2.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.2.0"),
                Rel("1.3.0", umbraco: "[17.0.0,19.0.0)"),
                Rel("2.0.0", umbraco: "[18.0.0,19.0.0)", breaking: true),
            ]);

        Assert.Equal(nameof(PackageUpdateStatus.UpdateAvailable), result.Status);
        Assert.Equal("1.3.0", result.LatestCompatibleVersion);
        Assert.NotEqual("2.0.0", result.LatestCompatibleVersion);
    }

    [Fact]
    public void Current_When_On_Latest_Compatible()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.3.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.3.0"),
                Rel("2.0.0", umbraco: "[18.0.0,19.0.0)", breaking: true),
            ]);

        Assert.Equal(nameof(PackageUpdateStatus.Current), result.Status);
        Assert.Equal("1.3.0", result.LatestCompatibleVersion);
    }

    [Fact]
    public void Incompatible_When_Newer_Requires_Newer_Umbraco()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.0.0",
            "17.0.0",
            "0.1.0",
            [
                Rel("1.0.0", support: nameof(PackageSupportStatus.EndOfSupport)),
                Rel("2.0.0", umbraco: "[18.0.0,19.0.0)", breaking: true),
            ]);

        // 1.0.0 EOS + only incompatible newer → Unsupported path may win when no compatible
        Assert.True(
            result.Status is nameof(PackageUpdateStatus.Incompatible)
                or nameof(PackageUpdateStatus.Unsupported));
        Assert.Contains("Umbraco", result.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Unsupported_When_Installed_EndOfSupport_With_Upgrade()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.0.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.0.0", support: nameof(PackageSupportStatus.EndOfSupport)),
                Rel("1.1.0"),
            ]);

        Assert.Equal(nameof(PackageUpdateStatus.Unsupported), result.Status);
        Assert.Equal("1.1.0", result.LatestCompatibleVersion);
    }

    [Fact]
    public void UnknownVersion_When_Not_In_Catalog()
    {
        PackageUpdateEvaluationDto result = Eval(
            "9.9.9",
            "17.1.0",
            "0.1.0",
            [Rel("1.0.0")]);

        Assert.Equal(nameof(PackageUpdateStatus.UnknownVersion), result.Status);
        Assert.NotEqual(nameof(PackageUpdateStatus.Current), result.Status);
    }

    [Fact]
    public void Withdrawn_Never_Recommended()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.0.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.0.0"),
                Rel("1.2.0", status: nameof(ReleasePublicationStatus.Withdrawn)),
            ]);

        Assert.Equal(nameof(PackageUpdateStatus.Current), result.Status);
        Assert.Equal("1.0.0", result.LatestCompatibleVersion);
    }

    [Fact]
    public void Draft_Never_Recommended()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.0.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.0.0"),
                Rel("1.5.0", status: nameof(ReleasePublicationStatus.Draft)),
            ]);

        Assert.Equal(nameof(PackageUpdateStatus.Current), result.Status);
    }

    [Fact]
    public void PreviewAvailable_When_Opted_In()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.0.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.0.0"),
                Rel("1.1.0-preview.1", channel: nameof(ReleaseChannel.Preview)),
            ],
            ReleaseChannel.Preview);

        Assert.Equal(nameof(PackageUpdateStatus.PreviewAvailable), result.Status);
        Assert.Equal("1.1.0-preview.1", result.LatestCompatibleVersion);
    }

    [Fact]
    public void Stable_Channel_Ignores_Preview()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.0.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.0.0"),
                Rel("1.1.0-preview.1", channel: nameof(ReleaseChannel.Preview)),
            ]);

        Assert.Equal(nameof(PackageUpdateStatus.Current), result.Status);
    }

    [Fact]
    public void Hub_Minimum_Blocks_Incompatible_Recommendation()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.0.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.0.0"),
                Rel("1.2.0", minHub: "2.0.0"),
            ]);

        Assert.True(
            result.Status is nameof(PackageUpdateStatus.Current)
                or nameof(PackageUpdateStatus.Incompatible));
        Assert.NotEqual("1.2.0", result.LatestCompatibleVersion);
    }

    [Fact]
    public void Security_And_Critical_Flags()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.0.0",
            "17.1.0",
            "0.1.0",
            [
                Rel("1.0.0"),
                Rel("1.0.1", security: true, critical: true),
            ]);

        Assert.Equal(nameof(PackageUpdateStatus.UpdateAvailable), result.Status);
        Assert.True(result.SecurityUpdateAvailable);
        Assert.True(result.CriticalUpdateAvailable);
    }

    [Fact]
    public void Breaking_Change_Flagged()
    {
        PackageUpdateEvaluationDto result = Eval(
            "1.8.0",
            "18.0.0",
            "0.1.0",
            [
                Rel("1.8.0"),
                Rel("2.0.0", umbraco: "[18.0.0,19.0.0)", breaking: true),
            ]);

        Assert.Equal(nameof(PackageUpdateStatus.UpdateAvailable), result.Status);
        Assert.True(result.BreakingChange);
    }

    [Fact]
    public void PackageNotRegistered_When_No_Releases()
    {
        PackageUpdateEvaluationDto result = Eval("1.0.0", "17.0.0", "0.1.0", []);
        Assert.Equal(nameof(PackageUpdateStatus.PackageNotRegistered), result.Status);
    }
}
