using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoGeneratedPictureStore : IGeneratedPictureStore
{
    private const string Pictures = ContentStudioPersistenceConstants.GeneratedPictureTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoGeneratedPictureStore(IScopeProvider scopeProvider) =>
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));

    public Task SaveAsync(GeneratedPictureDto picture, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(picture);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute($"DELETE FROM {Pictures} WHERE jobId = @0", picture.JobId);
        scope.Database.Insert(picture);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<GeneratedPictureDto?> GetAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult<GeneratedPictureDto?>(scope.Database.FirstOrDefault<GeneratedPictureDto>(
            $"SELECT * FROM {Pictures} WHERE jobId = @0 AND expiresUtc > @1", jobId, DateTime.UtcNow));
    }

    public Task<IReadOnlyList<GeneratedPictureDto>> ListWaitingAsync(Guid planProposalId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult<IReadOnlyList<GeneratedPictureDto>>(scope.Database.Fetch<GeneratedPictureDto>(
            $"""
             SELECT jobId, planProposalId, sectionId, slot, description, mediaType, mediaKey, createdUtc, expiresUtc
             FROM {Pictures}
             WHERE planProposalId = @0 AND mediaKey = @1 AND expiresUtc > @2
             ORDER BY createdUtc DESC
             """,
            planProposalId, Guid.Empty, DateTime.UtcNow));
    }

    public Task MarkApprovedAsync(Guid jobId, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute(
            $"UPDATE {Pictures} SET mediaKey = @0, content = @1 WHERE jobId = @2", mediaKey, Array.Empty<byte>(), jobId);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<int> DeleteExpiredAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int deleted = scope.Database.Execute($"DELETE FROM {Pictures} WHERE expiresUtc <= @0", nowUtc);
        scope.Complete();
        return Task.FromResult(deleted);
    }
}
