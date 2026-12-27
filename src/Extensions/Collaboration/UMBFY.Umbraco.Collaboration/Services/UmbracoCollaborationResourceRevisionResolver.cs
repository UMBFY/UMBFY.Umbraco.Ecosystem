using System.Globalization;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Resources;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// Maps Umbraco content/media version and persisted update date to opaque Collaboration revision tokens.
/// </summary>
public sealed class UmbracoCollaborationResourceRevisionResolver : ICollaborationResourceRevisionResolver
{
    private readonly IContentServiceBase<IContent> _contentService;
    private readonly IContentServiceBase<IMedia> _mediaService;
    private readonly ILogger<UmbracoCollaborationResourceRevisionResolver> _logger;

    public UmbracoCollaborationResourceRevisionResolver(
        IContentService contentService,
        IMediaService mediaService,
        ILogger<UmbracoCollaborationResourceRevisionResolver> logger)
    {
        ArgumentNullException.ThrowIfNull(contentService);
        ArgumentNullException.ThrowIfNull(mediaService);
        _contentService = (IContentServiceBase<IContent>)(object)contentService;
        _mediaService = (IContentServiceBase<IMedia>)(object)mediaService;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task<ResourceRevision?> TryResolveAsync(
        CollaborationResource resource,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resource);
        cancellationToken.ThrowIfCancellationRequested();

        if (!Guid.TryParse(resource.Identifier, out Guid key) || key == Guid.Empty)
        {
            return Task.FromResult<ResourceRevision?>(null);
        }

        try
        {
            ResourceRevision? revision = resource.Type switch
            {
                CollaborationResourceType.Content => _contentService.GetById(key) is { } content
                    ? FromUmbracoVersion(content.VersionId, content.UpdateDate) : null,
                CollaborationResourceType.Media => _mediaService.GetById(key) is { } media
                    ? FromUmbracoVersion(media.VersionId, media.UpdateDate) : null,
                _ => null,
            };

            return Task.FromResult(revision);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "UMBFY Collaboration could not resolve the persisted revision for {ResourceKey}.",
                resource.Key);
            return Task.FromResult<ResourceRevision?>(null);
        }
    }

    /// <summary>
    /// Umbraco can save an existing draft/version in place. Include its persisted
    /// update date so another save of the same VersionId does not appear unchanged.
    /// Tokens remain bounded and opaque; no content values are included.
    /// </summary>
    public static ResourceRevision? FromUmbracoVersion(int versionId, DateTime updateDate)
        => versionId > 0 && updateDate != default
            ? ResourceRevision.TryCreate(FormattableString.Invariant($"{versionId}:{updateDate.Ticks}"))
            : null;

    /// <summary>Legacy mapping for callers that only have a version id.</summary>
    public static ResourceRevision? FromUmbracoVersionId(int versionId) =>
        versionId > 0
            ? ResourceRevision.TryCreate(versionId.ToString(CultureInfo.InvariantCulture))
            : null;
}
