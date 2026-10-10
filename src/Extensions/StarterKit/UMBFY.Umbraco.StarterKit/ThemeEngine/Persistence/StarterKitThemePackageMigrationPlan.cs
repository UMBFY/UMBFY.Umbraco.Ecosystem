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

public sealed class CreateStarterKitThemeTables : AsyncMigrationBase
{
    public CreateStarterKitThemeTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ThemeConstants.ThemesTableName))
        {
            Create.Table<ThemeDefinitionDto>().Do();
        }

        if (!TableExists(ThemeConstants.RevisionsTableName))
        {
            Create.Table<ThemeRevisionDto>().Do();
        }

        if (!TableExists(ThemeConstants.ActivationsTableName))
        {
            Create.Table<ThemeActivationDto>().Do();
        }

        return Task.CompletedTask;
    }
}
