using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>A picture that exists, that the user may see and that the field accepts.</summary>
public sealed record PagePictureValue(Guid MediaKey, string MediaTypeAlias, string AltText);

/// <summary>The site's media library, limited to what one user may see.</summary>
public interface IPictureLibrary
{
    Task<PagePictureSize?> GetSizeAsync(Guid pickerDataTypeKey);

    /// <summary>Pictures whose name, tags or alternative text share words with <paramref name="words"/>; best first.</summary>
    Task<IReadOnlyList<PagePictureSuggestion>> SuggestAsync(
        IUser user,
        Guid pickerDataTypeKey,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken = default);

    /// <summary>The media type of an item this field accepts, or null when it is missing, in the bin, not visible to the user or not accepted.</summary>
    Task<string?> ResolveTypeAsync(IUser user, Guid pickerDataTypeKey, Guid mediaKey, CancellationToken cancellationToken = default);

    /// <summary>Whether the user may add an image where this field accepts it from.</summary>
    Task<bool> CanAddAsync(IUser user, Guid pickerDataTypeKey, CancellationToken cancellationToken = default);

    /// <summary>Adds an image with the given key. True when it exists afterwards, also when an earlier call added it.</summary>
    Task<bool> AddAsync(
        IUser user,
        Guid pickerDataTypeKey,
        Guid mediaKey,
        string name,
        byte[] content,
        string mediaType,
        CancellationToken cancellationToken = default);
}
