using System.Text.Json;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

public sealed record WorkflowExecutionResponse(Guid Id, int FormVersionNumber, int WorkflowVersionNumber,
    string State, int AttemptCount, DateTime CreatedUtc, DateTime UpdatedUtc, DateTime? CompletedUtc, string? FailureCode);
public sealed record WorkflowExecutionStepResponse(int Number, string? ProviderAlias, string State, int AttemptCount,
    DateTime UpdatedUtc, DateTime? CompletedUtc, string? FailureCode);
public sealed record WorkflowExecutionDetailResponse(WorkflowExecutionResponse Execution, bool ConfigurationAvailable,
    IReadOnlyList<WorkflowExecutionStepResponse> Steps);

internal static class WorkflowExecutionMapper
{
    internal static WorkflowRunState? ParseState(string? value) => value switch
    {
        null or "" => null,
        "pending" => WorkflowRunState.Pending,
        "running" => WorkflowRunState.Running,
        "succeeded" => WorkflowRunState.Succeeded,
        "deadLettered" => WorkflowRunState.DeadLettered,
        _ => (WorkflowRunState)(-1),
    };

    internal static WorkflowExecutionResponse Summary(WorkflowExecutionSummary row) =>
        new(row.Id, row.FormVersionNumber, row.WorkflowVersionNumber, Name(row.State), row.AttemptCount,
            row.CreatedUtc, row.UpdatedUtc, row.CompletedUtc, row.FailureCode is { } failure ? Name(failure) : null);

    internal static WorkflowExecutionDetailResponse Detail(WorkflowExecutionDetail detail) =>
        new(Summary(detail.Execution), detail.ConfigurationAvailable, detail.Steps.Select(step =>
            new WorkflowExecutionStepResponse(step.Number, step.ProviderAlias, Name(step.State), step.AttemptCount,
                step.UpdatedUtc, step.CompletedUtc, step.FailureCode is { } failure ? Name(failure) : null)).ToArray());

    private static string Name<T>(T value) where T : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
