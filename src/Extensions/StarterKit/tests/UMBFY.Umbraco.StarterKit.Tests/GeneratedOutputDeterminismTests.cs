using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Generated output must not depend on the machine that produced it.
/// </summary>
/// <remarks>
/// <para>
/// Three suites failed only on the Windows CI runner because generated artefacts carried the host's
/// line endings: <see cref="System.Text.StringBuilder.AppendLine()"/> writes
/// <see cref="System.Environment.NewLine"/>, so the same theme compiled to different bytes on Windows
/// than on Linux. Stylesheets are cached and addressed by a content hash, so that alone changed every
/// asset URL depending on which machine built the package.
/// </para>
/// <para>
/// A test that merely reads generated CSS and looks for carriage returns cannot protect this: on
/// Linux a reintroduced <c>AppendLine</c> still emits LF and such a test would pass while the Windows
/// build broke again. The guard therefore reads the generator sources, so it fails on every platform
/// the moment the platform-dependent call comes back.
/// </para>
/// </remarks>
public sealed class GeneratedOutputDeterminismTests
{
    /// <summary>Generators that must emit a fixed newline rather than the host's.</summary>
    public static TheoryData<string> Generators() =>
    [
        Path.Combine("AssetPipeline", "CssVariableGenerator.cs"),
        Path.Combine("AssetPipeline", "Compilation", "ThemeCssCompiler.cs"),
    ];

    [Theory]
    [MemberData(nameof(Generators))]
    public void CssGenerators_UseAnExplicitLineFeed(string relativePath)
    {
        string path = Path.Combine(PackageRoot(), relativePath);
        Assert.True(File.Exists(path), "Missing " + path);

        string source = File.ReadAllText(path);

        Assert.DoesNotContain("AppendLine(", source);
        Assert.DoesNotContain("Environment.NewLine", source);
    }

    [Fact]
    public void Sitemap_KeepsTheDateItWasGiven_WhateverTheServerOffset()
    {
        // A DateTime with Kind=Unspecified — which is what Umbraco's UpdateDate is — carries no offset
        // to convert. ToUniversalTime() used to assume local time and shift it, so a page modified on
        // the 4th was published as the 3rd on any server ahead of UTC. This asserts the calendar date
        // survives, and unlike the suite's other sitemap checks it says why the date matters.
        string xml = SiteBuilder.Web.SiteEssentialsEndpoints.BuildSitemap(
            [("https://example.com/", new DateTime(2026, 5, 4, 0, 0, 0, DateTimeKind.Unspecified))]);

        Assert.Contains("<lastmod>2026-05-04</lastmod>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Sitemap_ConvertsAValueThatKnowsItsOffset()
    {
        // Supplying a UTC instant is the caller stating an offset, so it is honoured rather than
        // reinterpreted. 2026-05-04T23:30Z is the 4th in UTC and must stay the 4th.
        string xml = SiteBuilder.Web.SiteEssentialsEndpoints.BuildSitemap(
            [("https://example.com/", new DateTime(2026, 5, 4, 23, 30, 0, DateTimeKind.Utc))]);

        Assert.Contains("<lastmod>2026-05-04</lastmod>", xml, StringComparison.Ordinal);
    }

    private static string PackageRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(
                dir.FullName, "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(
            "Could not locate the StarterKit package root from " + AppContext.BaseDirectory);
    }
}
