using System.Globalization;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Resources;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// Maps Umbraco content/media VersionId to opaque Collaboration revision tokens.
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
            int? versionId = resource.Type switch
            {
                CollaborationResourceType.Content => _contentService.GetById(key)?.VersionId,
                CollaborationResourceType.Media => _mediaService.GetById(key)?.VersionId,
                _ => null,
            };

            if (versionId is null or <= 0)
            {
                return Task.FromResult<ResourceRevision?>(null);
            }

            return Task.FromResult(ResourceRevision.TryCreate(
                versionId.Value.ToString(CultureInfo.InvariantCulture)));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "UMBFY Collaboration could not resolve VersionId for {ResourceKey}.",
                resource.Key);
            return Task.FromResult<ResourceRevision?>(null);
        }
    }

    /// <summary>Maps a known Umbraco version id from a post-success notification entity.</summary>
    public static ResourceRevision? FromUmbracoVersionId(int versionId) =>
        versionId > 0
            ? ResourceRevision.TryCreate(versionId.ToString(CultureInfo.InvariantCulture))
            : null;
}
