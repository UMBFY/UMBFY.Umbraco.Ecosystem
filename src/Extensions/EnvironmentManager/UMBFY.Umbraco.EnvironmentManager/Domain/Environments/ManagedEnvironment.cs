using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

/// <summary>
/// An Umbraco environment known to Environment Manager.
/// The stable <see cref="Id"/> is the authoritative local registration identity; endpoints may change.
/// Remote logical identity is tracked separately and never derived from the URL.
/// </summary>
public sealed class ManagedEnvironment
{
    public ManagedEnvironment(
        Guid id,
        string name,
        EnvironmentType type,
        Uri? endpoint,
        bool isEnabled,
        DateTimeOffset createdUtc,
        DateTimeOffset updatedUtc,
        string? createdBy = null,
        string? updatedBy = null,
        EnvironmentConnectionState? connection = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Environment identity must be a non-empty GUID.", nameof(id));
        }

        Id = id;
        Name = Ensure.NotEmpty(name, nameof(name));
        Type = type;
        Endpoint = endpoint;
        IsEnabled = isEnabled;
        CreatedUtc = createdUtc;
        UpdatedUtc = updatedUtc;
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
        UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? null : updatedBy.Trim();
        Connection = connection ?? EnvironmentConnectionState.Empty;
    }

    /// <summary>Stable local registration identity. Never derived from the endpoint URL.</summary>
    public Guid Id { get; }

    public string Name { get; }

    public EnvironmentType Type { get; }

    /// <summary>Optional reachable endpoint/reference. Mutable without changing <see cref="Id"/>.</summary>
    public Uri? Endpoint { get; }

    public bool IsEnabled { get; }

    public DateTimeOffset CreatedUtc { get; }

    public DateTimeOffset UpdatedUtc { get; }

    public string? CreatedBy { get; }

    public string? UpdatedBy { get; }

    public EnvironmentConnectionState Connection { get; }

    public bool IsProduction => Type == EnvironmentType.Production;

    public ManagedEnvironment WithEndpoint(Uri? endpoint, DateTimeOffset updatedUtc, string? updatedBy = null) =>
        new(
            Id,
            Name,
            Type,
            endpoint,
            IsEnabled,
            CreatedUtc,
            updatedUtc,
            CreatedBy,
            updatedBy ?? UpdatedBy,
            Connection.InvalidateForConfigurationChange(updatedUtc));

    public ManagedEnvironment WithEnabled(bool isEnabled, DateTimeOffset updatedUtc, string? updatedBy = null) =>
        new(
            Id,
            Name,
            Type,
            Endpoint,
            isEnabled,
            CreatedUtc,
            updatedUtc,
            CreatedBy,
            updatedBy ?? UpdatedBy,
            isEnabled
                ? Connection
                : Connection.WithStatus(ConnectionStatus.Disabled, updatedUtc, "Environment registration is disabled."));

    public ManagedEnvironment WithName(string name, DateTimeOffset updatedUtc, string? updatedBy = null) =>
        new(Id, name, Type, Endpoint, IsEnabled, CreatedUtc, updatedUtc, CreatedBy, updatedBy ?? UpdatedBy, Connection);

    public ManagedEnvironment WithConnection(EnvironmentConnectionState connection, DateTimeOffset updatedUtc, string? updatedBy = null) =>
        new(Id, Name, Type, Endpoint, IsEnabled, CreatedUtc, updatedUtc, CreatedBy, updatedBy ?? UpdatedBy, connection);

    public ManagedEnvironment WithMetadata(
        string name,
        EnvironmentType type,
        Uri? endpoint,
        bool isEnabled,
        EnvironmentConnectionState connection,
        DateTimeOffset updatedUtc,
        string? updatedBy = null) =>
        new(Id, name, type, endpoint, isEnabled, CreatedUtc, updatedUtc, CreatedBy, updatedBy ?? UpdatedBy, connection);
}
