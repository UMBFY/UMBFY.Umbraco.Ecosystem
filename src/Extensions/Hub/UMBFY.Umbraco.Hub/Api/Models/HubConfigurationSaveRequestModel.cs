namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubConfigurationSaveRequestModel
{
    public required IReadOnlyDictionary<string, object?> Values { get; init; }
}
