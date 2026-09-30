using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

/// <summary>
/// Local metadata used to register an environment. Does not establish remote connectivity
/// or privileged mutation rights (ENV-01+).
/// </summary>
public sealed class EnvironmentRegistrationRequest
{
    public EnvironmentRegistrationRequest(
        string name,
        EnvironmentType type,
        Uri? endpoint = null,
        bool isEnabled = true,
        Guid? id = null)
    {
        Id = id is null || id == Guid.Empty ? Guid.NewGuid() : id.Value;
        Name = Ensure.NotEmpty(name, nameof(name));
        Type = type;
        Endpoint = endpoint;
        IsEnabled = isEnabled;
    }

    public Guid Id { get; }

    public string Name { get; }

    public EnvironmentType Type { get; }

    public Uri? Endpoint { get; }

    public bool IsEnabled { get; }
}
