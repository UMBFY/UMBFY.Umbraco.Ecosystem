using System.Reflection;
using NPoco;
using UMBFY.Umbraco.Inqivo.Persistence;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class InqivoMigrationPlanTests
{
    [Fact]
    public void Plan_IsPackageScoped()
    {
        var plan = new InqivoPackageMigrationPlan();
        Assert.Equal(InqivoConstants.PackageId, plan.PackageId);
        Assert.Equal("inqivo-lead-follow-up-v1", plan.FinalState);
    }

    [Theory]
    [InlineData(typeof(InqivoFormDto), "umbfyInqivoForm")]
    [InlineData(typeof(InqivoFormVersionDto), "umbfyInqivoFormVersion")]
    [InlineData(typeof(InqivoSubmissionDto), "umbfyInqivoSubmission")]
    [InlineData(typeof(InqivoConsentDto), "umbfyInqivoConsent")]
    [InlineData(typeof(InqivoSubmissionErasureDto), "umbfyInqivoSubmissionErasure")]
    [InlineData(typeof(InqivoWorkflowVersionDto), "umbfyInqivoWorkflowVersion")]
    [InlineData(typeof(InqivoWorkflowExecutionDto), "umbfyInqivoWorkflowExecution")]
    [InlineData(typeof(InqivoWorkflowOutboxDto), "umbfyInqivoWorkflowOutbox")]
    [InlineData(typeof(InqivoWorkflowStepDto), "umbfyInqivoWorkflowStep")]
    [InlineData(typeof(InqivoContactDto), "umbfyInqivoContact")]
    [InlineData(typeof(InqivoLeadDto), "umbfyInqivoLead")]
    [InlineData(typeof(InqivoLeadSubmissionDto), "umbfyInqivoLeadSubmission")]
    [InlineData(typeof(InqivoLeadActivityDto), "umbfyInqivoLeadActivity")]
    [InlineData(typeof(InqivoLeadWorkDto), "umbfyInqivoLeadWork")]
    [InlineData(typeof(InqivoLeadNoteDto), "umbfyInqivoLeadNote")]
    [InlineData(typeof(InqivoLeadErasureDto), "umbfyInqivoLeadErasure")]
    public void MapsOnlyTheApprovedTables(Type dto, string table)
    {
        Assert.True(dto.IsSealed);
        Assert.Equal(table, dto.GetCustomAttribute<TableNameAttribute>()?.Value);
        Assert.Equal(typeof(Guid), dto.GetProperty("Id")?.PropertyType);
    }
}
