namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class EnvironmentListResponseModel
{
    public required IReadOnlyList<EnvironmentResponseModel> Items { get; init; }

    public required int Total { get; init; }
}

public sealed class EnvironmentResponseModel
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required string Type { get; init; }

    public string? Endpoint { get; init; }

    public required bool IsEnabled { get; init; }

    public required bool IsProduction { get; init; }

    public required DateTimeOffset CreatedUtc { get; init; }

    public required DateTimeOffset UpdatedUtc { get; init; }

    public string? CreatedBy { get; init; }

    public string? UpdatedBy { get; init; }
}

public sealed class RegisterEnvironmentRequestModel
{
    public Guid? Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Type { get; init; } = "Custom";

    public string? Endpoint { get; init; }

    public bool IsEnabled { get; init; } = true;
}

public sealed class EnvironmentSafetyStatusResponseModel
{
    public required bool RemoteMutationEnabled { get; init; }

    public required string DenialReason { get; init; }

    public required string Pipeline { get; init; }
}
