using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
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

    public Task<ManagedEnvironment?> GetByVerifiedRemoteIdentityAsync(
        string remoteIdentity,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(remoteIdentity))
        {
            return Task.FromResult<ManagedEnvironment?>(null);
        }

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        EnvironmentDto? row = scope.Database.SingleOrDefault<EnvironmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE verifiedRemoteIdentity = @0",
            remoteIdentity.Trim());
        return Task.FromResult(row is null ? null : EnvironmentDtoMapper.ToDomain(row));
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

        using IScope scope = _scopeProvider.CreateWriteScope();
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

        if (!string.IsNullOrWhiteSpace(connection.VerifiedRemoteIdentity))
        {
            EnvironmentDto? identityClash = scope.Database.SingleOrDefault<EnvironmentDto>(
                $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE verifiedRemoteIdentity = @0",
                connection.VerifiedRemoteIdentity);
            if (identityClash is not null)
            {
                throw new InvalidOperationException(
                    $"Remote identity '{connection.VerifiedRemoteIdentity}' is already registered to another environment.");
            }
        }

        scope.Database.Insert(EnvironmentDtoMapper.ToDto(environment));
        scope.Complete();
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

        using IScope scope = _scopeProvider.CreateWriteScope();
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

        if (!string.IsNullOrWhiteSpace(connection.VerifiedRemoteIdentity))
        {
            EnvironmentDto? identityClash = scope.Database.SingleOrDefault<EnvironmentDto>(
                $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE verifiedRemoteIdentity = @0 AND id <> @1",
                connection.VerifiedRemoteIdentity,
                id);
            if (identityClash is not null)
            {
                throw new InvalidOperationException(
                    $"Remote identity '{connection.VerifiedRemoteIdentity}' is already registered to another environment.");
            }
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
            actor,
            connection);

        scope.Database.Update(EnvironmentDtoMapper.ToDto(updated));
        scope.Complete();
        return Task.FromResult<ManagedEnvironment?>(updated);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"DELETE FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE id = @0",
            id);
        scope.Complete();
        return Task.FromResult(affected > 0);
    }

    public Task<ManagedEnvironment?> UpdateConnectionStateAsync(
        Guid id,
        EnvironmentConnectionState connection,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(connection, nameof(connection));

        using IScope scope = _scopeProvider.CreateWriteScope();
        EnvironmentDto? existing = scope.Database.SingleOrDefault<EnvironmentDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.EnvironmentsTableName} WHERE id = @0",
            id);
        if (existing is null)
        {
            return Task.FromResult<ManagedEnvironment?>(null);
        }

        ManagedEnvironment current = EnvironmentDtoMapper.ToDomain(existing);
        ManagedEnvironment updated = current.WithConnection(connection, DateTimeOffset.UtcNow, actor);
        scope.Database.Update(EnvironmentDtoMapper.ToDto(updated));
        scope.Complete();
        return Task.FromResult<ManagedEnvironment?>(updated);
    }
}
