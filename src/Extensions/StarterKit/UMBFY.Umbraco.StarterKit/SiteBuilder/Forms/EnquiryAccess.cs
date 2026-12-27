using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

/// <summary>
/// Whose enquiries and signups a backoffice user may read. They are personal data, so a user whose content start
/// nodes cover one website (or part of one) sees only what was sent from pages they can open.
/// </summary>
public interface IEnquiryAccess
{
    /// <summary>
    /// The pages of <paramref name="pages"/> the user may open, or null when nothing needs filtering. A page that was
    /// deleted or is in the recycle bin counts as not open: only users with the whole content tree see its enquiries.
    /// </summary>
    Task<IReadOnlyCollection<Guid>?> VisiblePagesAsync(IUser? user, Func<Task<IReadOnlyCollection<Guid>>> pages);
}

public sealed class EnquiryAccess : IEnquiryAccess
{
    private readonly IEntityService _entities;
    private readonly AppCaches _caches;

    public EnquiryAccess(IEntityService entities, AppCaches caches)
    {
        _entities = entities;
        _caches = caches;
    }

    public async Task<IReadOnlyCollection<Guid>?> VisiblePagesAsync(IUser? user, Func<Task<IReadOnlyCollection<Guid>>> pages)
    {
        int[] starts = user?.CalculateContentStartNodeIds(_entities, _caches) ?? [];
        if (starts.Contains(Constants.System.Root))
        {
            return null;
        }

        string[] startPaths = starts
            .Select(id => _entities.Get(id, UmbracoObjectTypes.Document)?.Path)
            .OfType<string>()
            .ToArray();
        Guid[] keys = startPaths.Length == 0 ? [] : [.. await pages().ConfigureAwait(false)];
        // GetAll without keys means every document, so an empty list must not reach it.
        return keys.Length == 0
            ? []
            : [.. _entities.GetAll(UmbracoObjectTypes.Document, keys).Where(e => IsWithin(e.Path, startPaths)).Select(e => e.Key)];
    }

    internal static bool IsWithin(string path, IEnumerable<string> startPaths) =>
        startPaths.Any(start => path == start || path.StartsWith(start + ",", StringComparison.Ordinal));
}
