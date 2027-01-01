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
        From(string.Empty)
            .To<CreateInqivoFormTables>(InqivoPersistenceConstants.InitialFormsState)
            .To<CreateInqivoSubmissionTables>(InqivoPersistenceConstants.SubmissionsState)
            .To<CreateInqivoSubmissionErasureTable>(InqivoPersistenceConstants.ErasureState)
            .To<CreateInqivoWorkflowTables>(InqivoPersistenceConstants.WorkflowPersistenceState)
            .To<CreateInqivoLeadTables>(InqivoPersistenceConstants.LeadPersistenceState)
            .To<CreateInqivoLeadWorkTables>(InqivoPersistenceConstants.LeadFollowUpState)
            .To<CreateInqivoWorkflowLeadOriginTable>(InqivoPersistenceConstants.WorkflowLeadOriginState);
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

public sealed class CreateInqivoSubmissionTables : AsyncMigrationBase
{
    public CreateInqivoSubmissionTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(InqivoPersistenceConstants.SubmissionTableName))
            Create.Table<InqivoSubmissionDto>().Do();

        if (!TableExists(InqivoPersistenceConstants.ConsentTableName))
            Create.Table<InqivoConsentDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateInqivoSubmissionErasureTable : AsyncMigrationBase
{
    public CreateInqivoSubmissionErasureTable(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(InqivoPersistenceConstants.ErasureTableName))
            Create.Table<InqivoSubmissionErasureDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateInqivoWorkflowTables : AsyncMigrationBase
{
    public CreateInqivoWorkflowTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(InqivoPersistenceConstants.WorkflowVersionTableName))
            Create.Table<InqivoWorkflowVersionDto>().Do();

        if (!TableExists(InqivoPersistenceConstants.WorkflowExecutionTableName))
            Create.Table<InqivoWorkflowExecutionDto>().Do();

        if (!TableExists(InqivoPersistenceConstants.WorkflowOutboxTableName))
            Create.Table<InqivoWorkflowOutboxDto>().Do();

        if (!TableExists(InqivoPersistenceConstants.WorkflowStepTableName))
            Create.Table<InqivoWorkflowStepDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateInqivoLeadTables : AsyncMigrationBase
{
    public CreateInqivoLeadTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(InqivoPersistenceConstants.ContactTableName))
            Create.Table<InqivoContactDto>().Do();

        if (!TableExists(InqivoPersistenceConstants.LeadTableName))
            Create.Table<InqivoLeadDto>().Do();

        if (!TableExists(InqivoPersistenceConstants.LeadSubmissionTableName))
            Create.Table<InqivoLeadSubmissionDto>().Do();

        if (!TableExists(InqivoPersistenceConstants.LeadActivityTableName))
            Create.Table<InqivoLeadActivityDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateInqivoLeadWorkTables : AsyncMigrationBase
{
    public CreateInqivoLeadWorkTables(IMigrationContext context) : base(context) { }

    protected override Task MigrateAsync()
    {
        if (!TableExists(InqivoPersistenceConstants.LeadWorkTableName))
            Create.Table<InqivoLeadWorkDto>().Do();
        if (!TableExists(InqivoPersistenceConstants.LeadNoteTableName))
            Create.Table<InqivoLeadNoteDto>().Do();
        if (!TableExists(InqivoPersistenceConstants.LeadErasureTableName))
            Create.Table<InqivoLeadErasureDto>().Do();
        return Task.CompletedTask;
    }
}

public sealed class CreateInqivoWorkflowLeadOriginTable : AsyncMigrationBase
{
    public CreateInqivoWorkflowLeadOriginTable(IMigrationContext context) : base(context) { }

    protected override Task MigrateAsync()
    {
        if (!TableExists(InqivoPersistenceConstants.WorkflowLeadOriginTableName))
            Create.Table<InqivoWorkflowLeadOriginDto>().Do();
        return Task.CompletedTask;
    }
}
