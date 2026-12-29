using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.Inqivo.Persistence;

/// <summary>Discovered and executed by Umbraco's package migration infrastructure.</summary>
public sealed class InqivoPackageMigrationPlan : PackageMigrationPlan
{
    public InqivoPackageMigrationPlan()
        : base(InqivoConstants.PackageId, InqivoConstants.PackageName, "Inqivo Forms Persistence")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty).To<CreateInqivoFormTables>(InqivoPersistenceConstants.InitialFormsState);
    }
}

public sealed class CreateInqivoFormTables : AsyncMigrationBase
{
    public CreateInqivoFormTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(InqivoPersistenceConstants.FormTableName))
            Create.Table<InqivoFormDto>().Do();

        if (!TableExists(InqivoPersistenceConstants.FormVersionTableName))
            Create.Table<InqivoFormVersionDto>().Do();

        return Task.CompletedTask;
    }
}
