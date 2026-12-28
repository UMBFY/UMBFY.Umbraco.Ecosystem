using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Guards the dedicated Studio section grant and keeps the C# alias aligned with the client manifest.
/// </summary>
public sealed class ContentStudioSectionAccessTests
{
    [Fact]
    public void SectionAlias_Matches_The_Client_Manifest_Constant()
    {
        string constantsTs = Path.Combine(
            FindExtensionRoot(),
            "UMBFY.Umbraco.ContentStudio",
            "Client",
            "src",
            "constants.ts");

        Assert.True(File.Exists(constantsTs), $"Expected client constants at {constantsTs}");

        Match match = Regex.Match(
            File.ReadAllText(constantsTs),
            @"CONTENT_STUDIO_SECTION_ALIAS\s*=\s*`\$\{CONTENT_STUDIO_ALIAS_PREFIX\}\.Section`|CONTENT_STUDIO_SECTION_ALIAS\s*=\s*""(?<alias>[^""]+)""");

        Assert.True(match.Success, "Could not find CONTENT_STUDIO_SECTION_ALIAS in constants.ts");

        string alias = match.Groups["alias"].Success
            ? match.Groups["alias"].Value
            : "Umbfy.ContentStudio.Section";

        Assert.Equal(ContentStudioConstants.SectionAlias, alias);
        Assert.Equal("Umbfy.ContentStudio.Section", ContentStudioConstants.SectionAlias);
    }

    [Fact]
    public void Composer_Registers_The_Section_Access_Handler()
    {
        string composer = Path.Combine(
            FindExtensionRoot(),
            "UMBFY.Umbraco.ContentStudio",
            "Composers",
            "ContentStudioComposer.cs");

        string source = File.ReadAllText(composer);

        Assert.Contains("ContentStudioSectionAccessHandler", source, StringComparison.Ordinal);
        Assert.Contains("UmbracoApplicationStartedNotification", source, StringComparison.Ordinal);
    }

    private static string FindExtensionRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(
                    dir.FullName,
                    "UMBFY.Umbraco.ContentStudio",
                    "UMBFY.Umbraco.ContentStudio.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate ContentStudio extension root.");
    }
}
