using System.Reflection;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Onboarding;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #267: the Help guide tells an editor where to do something, so it has to keep naming the places that
/// actually exist. The theme's tabs moved under ADR-0020 and gained Sections and Buttons; a rename there must not
/// leave the guide pointing at a tab nobody can find.
/// </summary>
public sealed class GettingStartedHelpTests
{
    private static string HelpSource() => File.ReadAllText(Path.Combine(
        Root(),
        "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/api/getting-started.api.ts"));

    [Fact]
    public void The_help_guide_names_every_tab_a_theme_has()
    {
        string help = HelpSource();

        foreach (NativeThemeTab tab in NativeThemeProperties.Tabs)
        {
            Assert.True(
                help.Contains(tab.Name, StringComparison.Ordinal),
                $"The Help guide does not mention the theme's {tab.Name} tab.");
        }
    }

    [Fact]
    public void The_help_guide_covers_the_surfaces_an_editor_meets_on_a_theme()
    {
        string help = HelpSource();

        // The three editable registries and the one read-only property, each by the name the backoffice shows.
        foreach (string surface in new[] { "Section style", "Base Content Section", "Base Button", "Based on", "Stored design" })
        {
            Assert.True(help.Contains(surface, StringComparison.Ordinal), $"The Help guide does not explain {surface}.");
        }
    }

    [Fact]
    public void The_help_guide_explains_that_none_is_not_the_same_as_empty()
    {
        string help = HelpSource();

        Assert.Contains("None is a decision", help, StringComparison.Ordinal);
        Assert.Contains("follow the theme", help, StringComparison.Ordinal);
    }

    [Fact]
    public void The_look_step_sends_an_editor_to_a_place_that_exists()
    {
        WebsiteSetupStep look = Assert.Single(
            Guide().Steps,
            s => s.Id == WebsiteSetupGuide.Look);

        Assert.Equal(WebsiteSetupTarget.Document, look.Target);
        Assert.DoesNotContain("Theme Designer", look.Description, StringComparison.Ordinal);
        Assert.Contains("Designs", look.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void A_website_with_nothing_set_up_reports_every_required_step_undone()
    {
        WebsiteSetup setup = Guide();

        Assert.Equal(0, setup.Completed);
        Assert.False(setup.IsComplete);
        Assert.All(setup.Steps.Where(s => !s.Optional), s => Assert.False(s.Done));

        // Every step says what to do next, so the checklist is never a dead end.
        Assert.All(setup.Steps, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Title));
            Assert.False(string.IsNullOrWhiteSpace(s.ActionLabel));
            Assert.False(s.Done && s.Hint is not null && s.Optional is false && string.IsNullOrWhiteSpace(s.Hint));
        });
    }

    private static WebsiteSetup Guide() => WebsiteSetupGuide.Evaluate(new WebsiteSetupFacts(
        HomeKey: Guid.Parse("11111111-1111-4111-8111-111111111111"),
        HomeName: "Home",
        HomePublished: false,
        HomeHasUnpublishedChanges: false,
        HomeBlockCount: 0,
        SettingsKey: Guid.Parse("22222222-2222-4222-8222-222222222222"),
        SiteName: null,
        HasLogo: false,
        HasTheme: false,
        HeaderKey: null,
        FooterKey: null,
        MenuKey: null,
        MenuItemCount: 0,
        HasDomain: false));

    private static string Root()
    {
        string? dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir!;
    }
}
