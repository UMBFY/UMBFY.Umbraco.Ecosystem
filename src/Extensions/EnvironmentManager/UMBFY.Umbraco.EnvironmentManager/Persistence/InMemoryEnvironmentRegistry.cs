using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>In-memory registry used for tests and as a fallback when DB is unavailable in unit contexts.</summary>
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

    public Task<ManagedEnvironment> RegisterAsync(
        EnvironmentRegistrationRequest request,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(request, nameof(request));

        if (_items.ContainsKey(request.Id))
        {
            throw new InvalidOperationException($"Environment '{request.Id}' is already registered.");
        }

        if (_items.Values.Any(e => string.Equals(e.Name, request.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"An environment named '{request.Name}' already exists.");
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
            actor);

        if (!_items.TryAdd(environment.Id, environment))
        {
            throw new InvalidOperationException($"Environment '{request.Id}' is already registered.");
        }

        return Task.FromResult(environment);
    }

    public Task<ManagedEnvironment?> UpdateLocalMetadataAsync(
        Guid id,
        string name,
        EnvironmentType type,
        Uri? endpoint,
        bool isEnabled,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        name = Ensure.NotEmpty(name, nameof(name));

        if (!_items.TryGetValue(id, out var existing))
        {
            return Task.FromResult<ManagedEnvironment?>(null);
        }

        if (_items.Values.Any(e => e.Id != id && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"An environment named '{name}' already exists.");
        }

        var updated = new ManagedEnvironment(
            existing.Id,
            name,
            type,
            endpoint,
            isEnabled,
            existing.CreatedUtc,
            DateTimeOffset.UtcNow,
            existing.CreatedBy,
            actor);

        _items[id] = updated;
        return Task.FromResult<ManagedEnvironment?>(updated);
    }
}
