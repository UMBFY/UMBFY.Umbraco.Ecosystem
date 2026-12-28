using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.104: a starter site created once on the first start of a new installation (UMBFY:StarterKit:FirstBoot).</summary>
public sealed class Sk104FirstBootSiteTests
{
    private static StarterSiteFirstBootPlan Plan(
        StarterKitFirstBootOptions options,
        bool canRunHere = true,
        string? stamp = null,
        bool hasWebsite = false,
        UmbfyEntitlements? entitlements = null,
        Action? onContentRead = null) =>
        StarterSiteFirstBoot.Plan(
            options,
            canRunHere,
            stamp,
            hasWebsite: () =>
            {
                onContentRead?.Invoke();
                return hasWebsite;
            },
            kitExists: id => id is "agency" or "blank",
            defaultTheme: id => id == "agency" ? "umbfy.theme.studio" : null,
            entitlements: () => entitlements ?? UmbfyEntitlements.Development);

    [Fact]
    public void Off_without_a_kit_and_reads_no_content()
    {
        bool read = false;
        StarterSiteFirstBootPlan plan = Plan(new StarterKitFirstBootOptions { Kit = "  " }, onContentRead: () => read = true);

        Assert.Equal(StarterSiteFirstBootOutcome.Off, plan.Stop);
        Assert.False(plan.Import);
        Assert.False(read);
        Assert.False(new StarterKitOptions().FirstBoot.Enabled);
    }

    [Fact]
    public void Subscribers_and_uninstalled_sites_leave_it_to_the_scheduling_server()
    {
        bool read = false;
        StarterSiteFirstBootPlan plan = Plan(new StarterKitFirstBootOptions { Kit = "agency" }, canRunHere: false, onContentRead: () => read = true);

        Assert.Equal(StarterSiteFirstBootOutcome.NotOnThisServer, plan.Stop);
        Assert.False(read);
    }

    [Fact]
    public void Runs_once_per_database()
    {
        StarterSiteFirstBootPlan plan = Plan(new StarterKitFirstBootOptions { Kit = "agency" }, stamp: "created:agency:abc");

        Assert.Equal(StarterSiteFirstBootOutcome.AlreadyDone, plan.Stop);
        Assert.False(plan.Import);
    }

    [Fact]
    public void An_existing_website_always_wins_over_the_kit()
    {
        StarterSiteFirstBootPlan plan = Plan(new StarterKitFirstBootOptions { Kit = "agency" }, hasWebsite: true);

        Assert.Equal(StarterSiteFirstBootOutcome.WebsiteExists, plan.Stop);
        Assert.False(plan.Import);
    }

    [Fact]
    public void Unknown_kit_is_a_configuration_error()
    {
        StarterSiteFirstBootPlan plan = Plan(new StarterKitFirstBootOptions { Kit = "nope" });

        Assert.Equal(StarterSiteFirstBootOutcome.Misconfigured, plan.Stop);
        Assert.Contains("nope", plan.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_kit_the_licence_does_not_include_is_not_created()
    {
        StarterSiteFirstBootPlan plan = Plan(new StarterKitFirstBootOptions { Kit = "agency", Hostname = "www.client.com" }, entitlements: UmbfyEntitlements.Free);

        Assert.Equal(StarterSiteFirstBootOutcome.NotLicensed, plan.Stop);
        Assert.False(plan.Import);
    }

    [Fact]
    public void Blank_is_a_basic_and_needs_no_licence()
    {
        StarterSiteFirstBootPlan plan = Plan(new StarterKitFirstBootOptions { Kit = "blank" }, entitlements: UmbfyEntitlements.Free);

        Assert.True(plan.Import);
    }

    [Fact]
    public void Imports_with_trimmed_settings_and_the_kit_defaults_for_blanks()
    {
        StarterSiteFirstBootPlan plan = Plan(new StarterKitFirstBootOptions
        {
            Kit = " agency ",
            Theme = "",
            SiteName = " Acme ",
            Hostname = " www.acme.test ",
        });

        Assert.True(plan.Import);
        Assert.Equal(new StarterSiteImportRequest("agency", null, "Acme", "www.acme.test"), plan.Request);
    }

    [Fact]
    public void Dashboard_and_first_boot_share_the_licence_rules()
    {
        Assert.Null(StarterSiteEntitlements.Locked(UmbfyEntitlements.Development, "agency", "umbfy.theme.studio"));
        Assert.NotNull(StarterSiteEntitlements.Locked(UmbfyEntitlements.Free, "agency", null));
        Assert.True(StarterSiteEntitlements.ThemeAllowed(UmbfyEntitlements.Free, "my.custom.theme"));
    }
}
