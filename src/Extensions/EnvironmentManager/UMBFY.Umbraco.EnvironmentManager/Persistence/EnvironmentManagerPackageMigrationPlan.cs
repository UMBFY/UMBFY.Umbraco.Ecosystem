using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class EnvironmentManagerPackageMigrationPlan : PackageMigrationPlan
{
    public EnvironmentManagerPackageMigrationPlan()
        : base(EnvironmentManagerConstants.PackageId, EnvironmentManagerConstants.PackageTitle, "Environment Manager Registry")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateEnvironmentManagerTables>("environment-manager-registry-v1");
    }
}

public sealed class CreateEnvironmentManagerTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.EnvironmentsTableName))
        {
            Create.Table<EnvironmentDto>().Do();
        }

        return Task.CompletedTask;
    }
}
