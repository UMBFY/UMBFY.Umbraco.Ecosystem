using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

internal static class EnvironmentMapper
{
    public static EnvironmentResponseModel Map(ManagedEnvironment environment) =>
        new()
        {
            Id = environment.Id,
            Name = environment.Name,
            Type = environment.Type.ToString(),
            Endpoint = environment.Endpoint?.AbsoluteUri,
            IsEnabled = environment.IsEnabled,
            IsProduction = environment.IsProduction,
            CreatedUtc = environment.CreatedUtc,
            UpdatedUtc = environment.UpdatedUtc,
            CreatedBy = environment.CreatedBy,
            UpdatedBy = environment.UpdatedBy,
        };
}
