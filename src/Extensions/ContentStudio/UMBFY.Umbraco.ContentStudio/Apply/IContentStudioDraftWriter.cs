using Umbraco.Cms.Core.Models.ContentEditing;

namespace UMBFY.Umbraco.ContentStudio.Apply;

/// <summary>
/// Narrow draft-only content write surface. Production uses <see cref="UmbracoContentStudioDraftWriter"/> backed by
/// <c>IContentEditingService.UpdateAsync</c>. Unit tests may substitute a fake. Never publishes.
/// </summary>
public interface IContentStudioDraftWriter
{
    Task<ContentStudioDraftWriteResult> UpdateDraftAsync(
        Guid contentKey,
        ContentUpdateModel updateModel,
        Guid userKey,
        CancellationToken cancellationToken = default);
}

public sealed class ContentStudioDraftWriteResult
{
    public required bool Success { get; init; }
    public string? AfterContentVersionId { get; init; }
    public string? FailureKind { get; init; }
    public string? FailureMessage { get; init; }
}
