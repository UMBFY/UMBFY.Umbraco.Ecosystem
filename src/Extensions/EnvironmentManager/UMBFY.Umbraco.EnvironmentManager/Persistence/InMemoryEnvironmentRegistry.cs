using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>In-memory registry used for tests.</summary>
public sealed class InMemoryEnvironmentRegistry : IEnvironmentRegistry
{
    private readonly ConcurrentDictionary<Guid, ManagedEnvironment> _items = new();

    public Task<IReadOnlyList<ManagedEnvironment>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<ManagedEnvironment> list = _items.Values
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return Task.FromResult(list);
    }

    public Task<ManagedEnvironment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _items.TryGetValue(id, out var environment);
        return Task.FromResult(environment);
    }

    public Task<ManagedEnvironment?> GetByVerifiedRemoteIdentityAsync(
        string remoteIdentity,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(remoteIdentity))
        {
            return Task.FromResult<ManagedEnvironment?>(null);
        }

        ManagedEnvironment? match = _items.Values.FirstOrDefault(e =>
            string.Equals(e.Connection.VerifiedRemoteIdentity, remoteIdentity.Trim(), StringComparison.Ordinal));
        return Task.FromResult(match);
    }

    public Task<ManagedEnvironment> RegisterAsync(
        EnvironmentRegistrationRequest request,
        EnvironmentConnectionState connection,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(request, nameof(request));
        Ensure.NotNull(connection, nameof(connection));

        if (_items.ContainsKey(request.Id))
        {
            throw new InvalidOperationException($"Environment '{request.Id}' is already registered.");
        }

        if (_items.Values.Any(e => string.Equals(e.Name, request.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"An environment named '{request.Name}' already exists.");
        }

        if (!string.IsNullOrWhiteSpace(connection.VerifiedRemoteIdentity)
            && _items.Values.Any(e =>
                string.Equals(e.Connection.VerifiedRemoteIdentity, connection.VerifiedRemoteIdentity, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                $"Remote identity '{connection.VerifiedRemoteIdentity}' is already registered to another environment.");
        }

        var now = DateTimeOffset.UtcNow;
        var environment = new ManagedEnvironment(
            request.Id,
            request.Name,
            request.Type,
            request.Endpoint,
            request.IsEnabled,
            now,
            now,
            actor,
            actor,
            connection);

        if (!_items.TryAdd(environment.Id, environment))
        {
            throw new InvalidOperationException($"Environment '{request.Id}' is already registered.");
        }

        return Task.FromResult(environment);
    }

    public Task<ManagedEnvironment?> UpdateAsync(
        Guid id,
        string name,
        EnvironmentType type,
        Uri? endpoint,
        bool isEnabled,
        EnvironmentConnectionState connection,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        name = Ensure.NotEmpty(name, nameof(name));
        Ensure.NotNull(connection, nameof(connection));

        if (!_items.TryGetValue(id, out var existing))
        {
            return Task.FromResult<ManagedEnvironment?>(null);
        }

        if (_items.Values.Any(e => e.Id != id && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"An environment named '{name}' already exists.");
        }

        if (!string.IsNullOrWhiteSpace(connection.VerifiedRemoteIdentity)
            && _items.Values.Any(e =>
                e.Id != id
                && string.Equals(e.Connection.VerifiedRemoteIdentity, connection.VerifiedRemoteIdentity, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                $"Remote identity '{connection.VerifiedRemoteIdentity}' is already registered to another environment.");
        }

        var updated = existing.WithMetadata(name, type, endpoint, isEnabled, connection, DateTimeOffset.UtcNow, actor);
        _items[id] = updated;
        return Task.FromResult<ManagedEnvironment?>(updated);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_items.TryRemove(id, out _));
    }

    public Task<ManagedEnvironment?> UpdateConnectionStateAsync(
        Guid id,
        EnvironmentConnectionState connection,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_items.TryGetValue(id, out var existing))
        {
            return Task.FromResult<ManagedEnvironment?>(null);
        }

        var updated = existing.WithConnection(connection, DateTimeOffset.UtcNow, actor);
        _items[id] = updated;
        return Task.FromResult<ManagedEnvironment?>(updated);
    }
}
