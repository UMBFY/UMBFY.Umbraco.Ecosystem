using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Tells whether a content type the installer is about to save is a stale copy. On a fresh host a background
/// reader can put a copy read before an earlier save back into the content type cache. Saving such a copy after
/// that save removed one of its properties (e.g. a section's own "description", moved into the Intro Text
/// composition) drops the property: Umbraco updates its row by an id that no longer exists. Separate so the rule
/// can be unit tested.
/// </summary>
public interface IStarterKitContentTypeFreshness
{
    /// <summary>The ids of the property types stored for the content type now, read from the database.</summary>
    IReadOnlySet<int> StoredPropertyTypeIds(int contentTypeId);
}

public sealed class StarterKitContentTypeFreshness : IStarterKitContentTypeFreshness
{
    private readonly IScopeProvider _scopes;

    public StarterKitContentTypeFreshness(IScopeProvider scopes) => _scopes = scopes;

    public IReadOnlySet<int> StoredPropertyTypeIds(int contentTypeId)
    {
        // Runs inside the installer's write-locked scope, so it reads the committed state of this transaction.
        using IScope scope = _scopes.CreateScope(autoComplete: true);
        return scope.Database.Fetch<int>("SELECT id FROM cmsPropertyType WHERE contentTypeId = @0", contentTypeId).ToHashSet();
    }

    /// <summary>
    /// The alias of a property the copy still holds but the database no longer has, or null when the copy is
    /// current. New properties (no id yet) never count.
    /// </summary>
    public static string? RemovedSinceRead(IContentType type, IReadOnlySet<int> stored) =>
        type.HasIdentity
            ? type.PropertyTypes.FirstOrDefault(p => p.HasIdentity && !stored.Contains(p.Id))?.Alias
            : null;
}
