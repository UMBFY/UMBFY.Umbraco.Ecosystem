using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoEnvironmentRegistry : IEnvironmentRegistry
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoEnvironmentRegistry(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<IReadOnlyList<ManagedEnvironment>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<EnvironmentDto> rows = scope.Database.Fetch<EnvironmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} ORDER BY name ASC");
        IReadOnlyList<ManagedEnvironment> result = rows.Select(EnvironmentDtoMapper.ToDomain).ToArray();
        return Task.FromResult(result);
    }

    public Task<ManagedEnvironment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        EnvironmentDto? row = scope.Database.SingleOrDefault<EnvironmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE id = @0",
            id);
        return Task.FromResult(row is null ? null : EnvironmentDtoMapper.ToDomain(row));
    }

    public Task<ManagedEnvironment> RegisterAsync(
        EnvironmentRegistrationRequest request,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(request, nameof(request));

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

        using IScope scope = _scopeProvider.CreateScope();
        EnvironmentDto? existing = scope.Database.SingleOrDefault<EnvironmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE id = @0",
            request.Id);
        if (existing is not null)
        {
            throw new InvalidOperationException($"Environment '{request.Id}' is already registered.");
        }

        EnvironmentDto? nameClash = scope.Database.SingleOrDefault<EnvironmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE name = @0",
            request.Name);
        if (nameClash is not null)
        {
            throw new InvalidOperationException($"An environment named '{request.Name}' already exists.");
        }

        scope.Database.Insert(EnvironmentDtoMapper.ToDto(environment));
        scope.Complete();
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

        using IScope scope = _scopeProvider.CreateScope();
        EnvironmentDto? existing = scope.Database.SingleOrDefault<EnvironmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE id = @0",
            id);
        if (existing is null)
        {
            return Task.FromResult<ManagedEnvironment?>(null);
        }

        EnvironmentDto? nameClash = scope.Database.SingleOrDefault<EnvironmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE name = @0 AND id <> @1",
            name,
            id);
        if (nameClash is not null)
        {
            throw new InvalidOperationException($"An environment named '{name}' already exists.");
        }

        var updated = new ManagedEnvironment(
            existing.Id,
            name,
            type,
            endpoint,
            isEnabled,
            DateTime.SpecifyKind(existing.CreatedUtc, DateTimeKind.Utc),
            DateTimeOffset.UtcNow,
            existing.CreatedBy,
            actor);

        scope.Database.Update(EnvironmentDtoMapper.ToDto(updated));
        scope.Complete();
        return Task.FromResult<ManagedEnvironment?>(updated);
    }
}
