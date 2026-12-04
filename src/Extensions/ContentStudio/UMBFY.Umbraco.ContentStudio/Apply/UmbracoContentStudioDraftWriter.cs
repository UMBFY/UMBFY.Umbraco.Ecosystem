using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.ContentStudio.Apply;

/// <summary>
/// Draft-only writer via <see cref="IContentEditingService.UpdateAsync"/>. Never publishes,
/// schedules, or unpublishes content.
/// </summary>
public sealed class UmbracoContentStudioDraftWriter : IContentStudioDraftWriter
{
    private readonly IContentEditingService _editing;

    public UmbracoContentStudioDraftWriter(IContentEditingService editing)
    {
        _editing = editing ?? throw new ArgumentNullException(nameof(editing));
    }

    public async Task<ContentStudioDraftWriteResult> UpdateDraftAsync(
        Guid contentKey,
        ContentUpdateModel updateModel,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updateModel);
        cancellationToken.ThrowIfCancellationRequested();

        Attempt<ContentUpdateResult, ContentEditingOperationStatus> attempt = await _editing
            .UpdateAsync(contentKey, updateModel, userKey)
            .ConfigureAwait(false);

        if (!attempt.Success || attempt.Result?.Content is null)
        {
            return new ContentStudioDraftWriteResult
            {
                Success = false,
                FailureKind = attempt.Status.ToString(),
                FailureMessage = Truncate($"Draft update failed: {attempt.Status}", 512),
            };
        }

        IContent content = attempt.Result.Content;
        return new ContentStudioDraftWriteResult
        {
            Success = true,
            AfterContentVersionId = content.VersionId.ToString(),
        };
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
