using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Composers;

/// <summary>
/// A section manifest only declares that a section exists; Umbraco shows it to a user when their group is allowed
/// it. Before <c>EnvironmentManagerSectionAccessHandler</c> the section was registered and its bundle served, yet it
/// was invisible to everyone — including the administrator — and a direct URL rendered a blank page.
///
/// These guard the two ways that regresses: the grant being dropped, and the C# alias drifting from the TypeScript
/// one (which would grant a section nobody declares).
/// </summary>
public sealed class SectionAccessTests
{
    [Fact]
    public void SectionAlias_Matches_The_Client_Manifest_Constant()
    {
        string constantsTs = Path.Combine(
            FindExtensionRoot(),
            "UMBFY.Umbraco.EnvironmentManager",
            "Client",
            "src",
            "constants.ts");

        Assert.True(File.Exists(constantsTs), $"Expected client constants at {constantsTs}");

        Match match = Regex.Match(
            File.ReadAllText(constantsTs),
            @"UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS\s*=\s*""(?<alias>[^""]+)""");

        Assert.True(match.Success, "Could not find UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS in constants.ts");

        Assert.Equal(EnvironmentManagerConstants.SectionAlias, match.Groups["alias"].Value);
    }

    [Fact]
    public void Composer_Registers_The_Section_Access_Handler()
    {
        string composer = Path.Combine(
            FindExtensionRoot(),
            "UMBFY.Umbraco.EnvironmentManager",
            "Composers",
            "EnvironmentManagerComposer.cs");

        string source = File.ReadAllText(composer);

        Assert.Contains("EnvironmentManagerSectionAccessHandler", source, StringComparison.Ordinal);
        Assert.Contains("UmbracoApplicationStartedNotification", source, StringComparison.Ordinal);
    }

    private static string FindExtensionRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(
                    dir.FullName,
                    "UMBFY.Umbraco.EnvironmentManager",
                    "UMBFY.Umbraco.EnvironmentManager.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate EnvironmentManager extension root.");
    }
}
