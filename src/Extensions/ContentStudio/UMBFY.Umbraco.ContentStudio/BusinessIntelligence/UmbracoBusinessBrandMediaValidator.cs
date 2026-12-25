using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public sealed class UmbracoBusinessBrandMediaValidator : IBusinessBrandMediaValidator
{
    private readonly IMediaService _media;
    private readonly IIdKeyMap _idKeys;
    private readonly IContentStudioAccessService _access;

    public UmbracoBusinessBrandMediaValidator(
        IMediaService media,
        IIdKeyMap idKeys,
        IContentStudioAccessService access)
    {
        _media = media ?? throw new ArgumentNullException(nameof(media));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _access = access ?? throw new ArgumentNullException(nameof(access));
    }

    public async Task EnsureWritableLogoMediaAsync(
        IUser user,
        IReadOnlyList<Guid> logoMediaKeys,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(logoMediaKeys);
        foreach (Guid key in logoMediaKeys.Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (key == Guid.Empty)
                throw new BusinessProfileValidationException("Logo media keys must be non-empty Guids.");
            if (!MediaExists(key))
                throw new BusinessProfileValidationException($"Logo media '{key}' was not found.");
            if (!await _access.CanBrowseMediaAsync(user, key, cancellationToken).ConfigureAwait(false))
                throw new BusinessProfileForbiddenException($"Browse permission is required on logo media '{key}'.");
        }
    }

    public async Task<IReadOnlyList<Guid>> FilterReadableLogoMediaAsync(
        IUser user,
        IReadOnlyList<Guid> logoMediaKeys,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(logoMediaKeys);
        var visible = new List<Guid>(logoMediaKeys.Count);
        foreach (Guid key in logoMediaKeys.Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (key == Guid.Empty || !MediaExists(key))
                continue;
            if (await _access.CanBrowseMediaAsync(user, key, cancellationToken).ConfigureAwait(false))
                visible.Add(key);
        }

        return visible;
    }

    private bool MediaExists(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Media);
        if (!id.Success)
            return false;
        IMedia? media = _media.GetById(id.Result);
        return media is not null;
    }
}
