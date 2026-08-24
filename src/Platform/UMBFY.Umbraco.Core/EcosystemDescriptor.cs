using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.Core;

public sealed class EcosystemDescriptor
{
    public string Name { get; } = Ensure.NotEmpty("UMBFY.Umbraco.Ecosystem", nameof(Name));

    public string Role { get; } = Ensure.NotEmpty("ValidationHost", nameof(Role));
}
