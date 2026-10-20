using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.StarterKit.Components.Schema;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>Turns typed countdown dates in stored content into the date, time and time zone picker's value (0.75).</summary>
public interface ICountdownDateUpgrade
{
    CountdownDateUpgradeResult Run();
}

public sealed record CountdownDateUpgradeResult(int PagesUpdated, bool IsComplete, IReadOnlyList<string> Messages);

/// <summary>
/// Every page whose blocks hold a Countdown with a text target date gets the picker's value, so editors see the
/// date in the picker (it showed empty for text). A page with no pending changes is published again (the visible
/// page is unchanged: the renderer reads both formats); a page with pending changes is only saved, so nothing an
/// editor has not published goes live.
/// </summary>
public sealed class CountdownDateUpgrade : ICountdownDateUpgrade
{
    private const int PageSize = 200;
    private readonly IContentService _content;
    private readonly IContentTypeService _contentTypes;
    private readonly ILogger<CountdownDateUpgrade> _logger;

    public CountdownDateUpgrade(IContentService content, IContentTypeService contentTypes, ILogger<CountdownDateUpgrade> logger)
    {
        _content = content;
        _contentTypes = contentTypes;
        _logger = logger;
    }

    public CountdownDateUpgradeResult Run()
    {
        List<string> messages = [];
        // The schema step moves the field to the picker only while it is on the package's text box; a site that
        // chose its own data type keeps it, and its typed values stay as they are.
        string? editor = _contentTypes.Get(ComponentSchemaAliases.CountdownContentKey)?.CompositionPropertyTypes
            .FirstOrDefault(p => p.Alias == CountdownDate.PropertyAlias)?.PropertyEditorAlias;
        if (editor != CountdownDate.EditorAlias)
        {
            return new CountdownDateUpgradeResult(0, true, messages);
        }

        int updated = 0;
        bool complete = true;
        foreach (IContent root in _content.GetRootContent())
        {
            foreach (IContent node in Descendants(root).Prepend(root))
            {
                try
                {
                    if (Upgrade(node))
                    {
                        updated++;
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    complete = false;
                    _logger.LogWarning(ex, "Could not upgrade countdown dates on {Key}", node.Key);
                    messages.Add($"Countdown dates on \"{node.Name}\" could not be upgraded: {ex.Message}");
                }
            }
        }

        if (updated > 0)
        {
            messages.Add($"Countdown target dates now use the date picker on {updated} page(s).");
        }

        return new CountdownDateUpgradeResult(updated, complete, messages);
    }

    private bool Upgrade(IContent node)
    {
        // Read before changing anything: SetValue marks the page as edited.
        bool republish = SiteBuilder.Published.PublishedContentCompat.IsPublished(node) &&
                         !SiteBuilder.Published.PublishedContentCompat.HasDraftChanges(node);
        bool changed = false;
        foreach (IProperty property in node.Properties)
        {
            foreach (IPropertyValue value in property.Values.ToList())
            {
                if (CountdownDate.ConvertBlockJson(value.EditedValue as string) is { } converted)
                {
                    node.SetValue(property.Alias, converted, value.Culture, value.Segment);
                    changed = true;
                }
            }
        }

        if (!changed)
        {
            return false;
        }

        _content.Save(node, SiteBuilder.Settings.WebsiteSettingsProvisioner.SystemUserId);
        if (republish)
        {
            PublishResult result = _content.Publish(node, ["*"], SiteBuilder.Settings.WebsiteSettingsProvisioner.SystemUserId);
            if (!result.Success)
            {
                _logger.LogWarning("Countdown dates on {Key} were saved but not published: {Status}", node.Key, result.Result);
            }
        }

        return true;
    }

    private IEnumerable<IContent> Descendants(IContent root)
    {
        long page = 0;
        long total;
        do
        {
            IEnumerable<IContent> batch = _content.GetPagedDescendants(root.Id, page++, PageSize, out total);
            foreach (IContent node in batch)
            {
                yield return node;
            }
        }
        while (page * PageSize < total);
    }
}
