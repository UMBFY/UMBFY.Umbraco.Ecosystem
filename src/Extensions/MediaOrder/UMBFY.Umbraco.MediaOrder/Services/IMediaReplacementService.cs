using UMBFY.Umbraco.MediaOrder.Models;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaReplacementService
{
    /// <summary>
    /// Replaces the binary of an existing media item while preserving its identity (key and id).
    /// <para>
    /// Identity preservation does <b>not</b> guarantee URL or crop stability: Umbraco regenerates
    /// the stored file path from the new file name and existing crop coordinates may no longer map
    /// to the replacement's dimensions. Callers that depend on stable URLs/crops must account for this.
    /// </para>
    /// </summary>
    Task<MediaReplacementResult> ReplaceAsync(
        IUser user,
        Guid mediaKey,
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default);
}
