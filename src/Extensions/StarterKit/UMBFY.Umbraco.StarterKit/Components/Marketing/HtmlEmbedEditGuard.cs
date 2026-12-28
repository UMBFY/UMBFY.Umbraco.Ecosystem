using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// HTML Embed (0.101): only the user groups in <c>UMBFY:StarterKit:HtmlEmbed:EditorGroups</c> (default administrators)
/// may add or change a block's code. Anyone may still move, hide or delete the block or edit its heading: a save is
/// refused only when it contains HTML Embed code the saved page did not have. Saves without a backoffice user (imports,
/// migrations) are trusted. The code only ever runs in an opaque-origin frame (ADR-0017); this guard decides who may
/// put third-party code on the site at all.
/// </summary>
public sealed class HtmlEmbedEditGuard : INotificationHandler<ContentSavingNotification>
{
    private const string Category = "HTML Embed";

    private static readonly string Key = ComponentSchemaAliases.HtmlEmbedContentKey.ToString("D");

    private readonly IContentService _content;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly IOptionsMonitor<StarterKitOptions> _options;

    public HtmlEmbedEditGuard(IContentService content, IBackOfficeSecurityAccessor security, IOptionsMonitor<StarterKitOptions> options)
    {
        _content = content;
        _security = security;
        _options = options;
    }

    public void Handle(ContentSavingNotification notification)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null || IsEditor(user, _options.CurrentValue.HtmlEmbed.EditorGroups))
        {
            return;
        }

        foreach (IContent content in notification.SavedEntities)
        {
            HashSet<string> code = Collect(content);
            if (code.Count == 0)
            {
                continue;
            }

            HashSet<string> saved = content.HasIdentity ? Collect(_content.GetById(content.Id)) : [];
            if (code.Any(c => !saved.Contains(c)))
            {
                notification.CancelOperation(new EventMessage(
                    Category,
                    $"\"{content.Name}\" was not saved: only administrators can add or change the code of an HTML Embed block. " +
                    "You can still move, hide or delete the block and edit its heading.",
                    EventMessageType.Error));
                return;
            }
        }
    }

    internal static bool IsEditor(IUser user, IEnumerable<string> groups) =>
        user.Groups.Any(g => groups.Contains(g.Alias, StringComparer.OrdinalIgnoreCase));

    /// <summary>The (trimmed) code of every HTML Embed block in the entity's edited values, at any nesting depth.</summary>
    internal static HashSet<string> Collect(IContent? content)
    {
        HashSet<string> found = new(StringComparer.Ordinal);
        if (content is null)
        {
            return found;
        }

        foreach (IProperty property in content.Properties)
        {
            foreach (IPropertyValue value in property.Values)
            {
                CollectFromValue(value.EditedValue as string, found);
            }
        }

        return found;
    }

    /// <summary>Reads Block Grid / Block List JSON (and JSON nested inside it as strings) for HTML Embed code.</summary>
    internal static void CollectFromValue(string? raw, HashSet<string> found)
    {
        if (string.IsNullOrEmpty(raw) || !raw.Contains(Key, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(raw);
            Walk(doc.RootElement, found, 0);
        }
        catch (JsonException)
        {
            // Not JSON: not a block value.
        }
    }

    private static void Walk(JsonElement element, HashSet<string> found, int depth)
    {
        if (depth > 64)
        {
            return;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (element.TryGetProperty("contentTypeKey", out JsonElement type) &&
                    type.ValueKind == JsonValueKind.String &&
                    string.Equals(type.GetString(), Key, StringComparison.OrdinalIgnoreCase) &&
                    HtmlOf(element) is { Length: > 0 } html)
                {
                    found.Add(html);
                }

                foreach (JsonProperty child in element.EnumerateObject())
                {
                    Walk(child.Value, found, depth + 1);
                }

                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    Walk(item, found, depth + 1);
                }

                break;
            case JsonValueKind.String:
                CollectFromValue(element.GetString(), found);
                break;
        }
    }

    /// <summary>The block's <c>html</c> value: Umbraco 15+ <c>values</c> array, or a flat property in older JSON.</summary>
    private static string? HtmlOf(JsonElement block)
    {
        if (block.TryGetProperty("values", out JsonElement values) && values.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement v in values.EnumerateArray())
            {
                if (v.TryGetProperty("alias", out JsonElement alias) && alias.GetString() == "html" &&
                    v.TryGetProperty("value", out JsonElement value) && value.ValueKind == JsonValueKind.String)
                {
                    return value.GetString()?.Trim();
                }
            }
        }

        return block.TryGetProperty("html", out JsonElement flat) && flat.ValueKind == JsonValueKind.String
            ? flat.GetString()?.Trim()
            : null;
    }
}
