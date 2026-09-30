using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

internal static class EnvironmentDtoMapper
{
    public static ManagedEnvironment ToDomain(EnvironmentDto dto)
    {
        Uri? endpoint = null;
        if (!string.IsNullOrWhiteSpace(dto.EndpointUrl)
            && Uri.TryCreate(dto.EndpointUrl, UriKind.Absolute, out var parsed))
        {
            endpoint = parsed;
        }

        return new ManagedEnvironment(
            dto.Id,
            dto.Name,
            (EnvironmentType)dto.EnvironmentType,
            endpoint,
            dto.IsEnabled,
            DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(dto.UpdatedUtc, DateTimeKind.Utc),
            dto.CreatedBy,
            dto.UpdatedBy);
    }

    public static EnvironmentDto ToDto(ManagedEnvironment environment) =>
        new()
        {
            Id = environment.Id,
            Name = environment.Name,
            EnvironmentType = (int)environment.Type,
            EndpointUrl = environment.Endpoint?.AbsoluteUri,
            IsEnabled = environment.IsEnabled,
            CreatedUtc = environment.CreatedUtc.UtcDateTime,
            UpdatedUtc = environment.UpdatedUtc.UtcDateTime,
            CreatedBy = environment.CreatedBy,
            UpdatedBy = environment.UpdatedBy,
        };
}
