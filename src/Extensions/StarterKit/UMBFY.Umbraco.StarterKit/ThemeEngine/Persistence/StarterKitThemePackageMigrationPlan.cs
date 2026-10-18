using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence;

/// <summary>
/// Package migration plan for Starter Kit theme persistence tables.
/// </summary>
public sealed class StarterKitThemePackageMigrationPlan : PackageMigrationPlan
{
    public StarterKitThemePackageMigrationPlan()
        : base(StarterKitConstants.PackageId, StarterKitConstants.PackageTitle, "Starter Kit Theme Engine")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateStarterKitThemeTables>("starter-kit-theme-engine-v1")
            .To<SiteBuilder.Forms.CreateStarterKitFormTables>("starter-kit-forms-v1")
            .To<SiteBuilder.Marketing.CreateStarterKitMarketingTables>("starter-kit-marketing-v1");
    }
}

/// <summary>
/// Created the tables of the theme store retired in 0.69. Kept as a no-op so the plan's state keys are unchanged:
/// new installs no longer get the tables, and existing ones are left in place (not dropped).
/// </summary>
public sealed class CreateStarterKitThemeTables : AsyncMigrationBase
{
    public CreateStarterKitThemeTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync() => Task.CompletedTask;
}
