using Microsoft.AspNetCore.DataProtection;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>
/// Persists outbound credentials as ASP.NET Core DataProtection payloads (never plaintext).
/// </summary>
public sealed class DataProtectionCredentialStore : IEnvironmentCredentialStore
{
    private readonly IScopeProvider _scopeProvider;
    private readonly IDataProtector _protector;

    public DataProtectionCredentialStore(
        IScopeProvider scopeProvider,
        IDataProtectionProvider dataProtectionProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
        _protector = Ensure.NotNull(dataProtectionProvider, nameof(dataProtectionProvider))
            .CreateProtector(EnvironmentManagerConstants.DataProtectionPurpose);
    }

    public Task<string> SaveApiKeyAsync(
        Guid environmentId,
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        apiKey = Ensure.NotEmpty(apiKey, nameof(apiKey));

        string reference = EnvironmentManagerConstants.CredentialReferencePrefix + environmentId.ToString("N");
        string protectedSecret = _protector.Protect(apiKey);

        using IScope scope = _scopeProvider.CreateWriteScope();
        CredentialDto? existing = scope.Database.SingleOrDefault<CredentialDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.CredentialsTableName} WHERE environmentId = @0",
            environmentId);

        var dto = new CredentialDto
        {
            EnvironmentId = environmentId,
            AuthenticationType = (int)AuthenticationType.ApiKey,
            CredentialReference = reference,
            ProtectedSecret = protectedSecret,
            UpdatedUtc = DateTime.UtcNow,
        };

        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(reference);
    }

    public Task<string?> GetApiKeyAsync(
        Guid environmentId,
        string credentialReference,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(credentialReference))
        {
            return Task.FromResult<string?>(null);
        }

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        CredentialDto? row = scope.Database.SingleOrDefault<CredentialDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.CredentialsTableName} WHERE environmentId = @0 AND credentialReference = @1",
            environmentId,
            credentialReference);

        if (row is null || string.IsNullOrWhiteSpace(row.ProtectedSecret))
        {
            return Task.FromResult<string?>(null);
        }

        try
        {
            return Task.FromResult<string?>(_protector.Unprotect(row.ProtectedSecret));
        }
        catch
        {
            return Task.FromResult<string?>(null);
        }
    }

    public Task DeleteAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute(
            $"DELETE FROM {EnvironmentManagerConstants.CredentialsTableName} WHERE environmentId = @0",
            environmentId);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<StoredCredentialMetadata?> GetMetadataAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        CredentialDto? row = scope.Database.SingleOrDefault<CredentialDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.CredentialsTableName} WHERE environmentId = @0",
            environmentId);
        if (row is null)
        {
            return Task.FromResult<StoredCredentialMetadata?>(null);
        }

        return Task.FromResult<StoredCredentialMetadata?>(new StoredCredentialMetadata(
            row.EnvironmentId,
            row.CredentialReference,
            (AuthenticationType)row.AuthenticationType,
            new DateTimeOffset(DateTime.SpecifyKind(row.UpdatedUtc, DateTimeKind.Utc)),
            HasSecret: !string.IsNullOrWhiteSpace(row.ProtectedSecret)));
    }
}

/// <summary>In-memory credential store for unit tests.</summary>
public sealed class InMemoryCredentialStore : IEnvironmentCredentialStore
{
    private readonly Dictionary<Guid, (string Reference, string ApiKey, DateTimeOffset UpdatedUtc)> _items = new();

    public Task<string> SaveApiKeyAsync(
        Guid environmentId,
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string reference = EnvironmentManagerConstants.CredentialReferencePrefix + environmentId.ToString("N");
        _items[environmentId] = (reference, apiKey, DateTimeOffset.UtcNow);
        return Task.FromResult(reference);
    }

    public Task<string?> GetApiKeyAsync(
        Guid environmentId,
        string credentialReference,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_items.TryGetValue(environmentId, out var item)
            && string.Equals(item.Reference, credentialReference, StringComparison.Ordinal))
        {
            return Task.FromResult<string?>(item.ApiKey);
        }

        return Task.FromResult<string?>(null);
    }

    public Task DeleteAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _items.Remove(environmentId);
        return Task.CompletedTask;
    }

    public Task<StoredCredentialMetadata?> GetMetadataAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_items.TryGetValue(environmentId, out var item))
        {
            return Task.FromResult<StoredCredentialMetadata?>(null);
        }

        return Task.FromResult<StoredCredentialMetadata?>(new StoredCredentialMetadata(
            environmentId,
            item.Reference,
            AuthenticationType.ApiKey,
            item.UpdatedUtc,
            HasSecret: !string.IsNullOrWhiteSpace(item.ApiKey)));
    }
}
