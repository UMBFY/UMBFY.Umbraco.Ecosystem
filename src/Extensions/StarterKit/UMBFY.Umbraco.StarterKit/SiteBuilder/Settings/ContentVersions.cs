using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

/// <summary>
/// Content changes made by upgrades that must respect what is live and what is still an unpublished edit
/// (SK-08.10 / SK-08.11). Loads documents through <see cref="IIdKeyMap"/> (stable across Umbraco 17 and 18).
/// </summary>
public sealed class ContentVersions
{
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;

    public ContentVersions(IContentService content, IIdKeyMap idKeys)
    {
        _content = content;
        _idKeys = idKeys;
    }

    public IContent? ById(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }

    /// <summary>
    /// Changes the live version and the unpublished draft separately (<c>change(content, published)</c>). A node with
    /// unpublished edits is published from its live values plus the change, then its edits are put back on top
    /// (still unpublished). A node without edits is published with the change, and keeps the draft change as an
    /// unpublished edit only where it differs. An unpublished node only gets the draft change.
    /// </summary>
    public void Update(IContent node, int userId, Action<IContent, bool> change)
    {
        IContent content = ById(node.Key) ?? node;
        if (!PublishedContentCompat.IsPublished(content))
        {
            change(content, false);
            _content.Save(content, userId);
            return;
        }

        if (!PublishedContentCompat.HasDraftChanges(content))
        {
            change(content, true);
            _content.Save(content, userId);
            Publish(content, userId);

            // The draft side of the change can differ from the live side (e.g. an unpublished value): keep it as
            // a pending draft, without adding a version when it changes nothing.
            IContent published = ById(content.Key) ?? content;
            Dictionary<string, object?> before = Snapshot(published);
            change(published, false);
            if (published.Properties.Any(p => !SameValue(before[p.Alias], published.GetValue(p.Alias))))
            {
                _content.Save(published, userId);
            }

            return;
        }

        string? draftName = content.Name;
        Dictionary<string, object?> draft = Snapshot(content);
        foreach (IProperty property in content.Properties)
        {
            content.SetValue(property.Alias, content.GetValue(property.Alias, published: true));
        }

        content.Name = PublishedContentCompat.PublishName(content) ?? draftName;
        change(content, true);
        _content.Save(content, userId);
        Publish(content, userId);

        IContent latest = ById(content.Key) ?? content;
        foreach ((string alias, object? value) in draft)
        {
            latest.SetValue(alias, value);
        }

        latest.Name = draftName;
        change(latest, false);
        _content.Save(latest, userId);
    }

    public void Publish(IContent content, int userId)
    {
        PublishResult result = _content.Publish(content, ["*"], userId);
        if (!result.Success)
        {
            throw new InvalidOperationException($"'{content.Name}' could not be published ({result.Result}).");
        }
    }

    private static Dictionary<string, object?> Snapshot(IContent content) =>
        content.Properties.ToDictionary(p => p.Alias, p => content.GetValue(p.Alias), StringComparer.Ordinal);

    internal static bool SameValue(object? a, object? b) =>
        Equals(a, b) || string.Equals(a?.ToString(), b?.ToString(), StringComparison.Ordinal);
}
