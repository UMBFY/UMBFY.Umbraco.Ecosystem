using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;

/// <summary>
/// Guards Theme nodes:
/// <list type="bullet">
/// <item>panels an administrator locked can only be changed by administrators (and only they change the locks);</item>
/// <item>a theme whose body text or dark sections are unreadable cannot be published (it can be saved as a draft);</item>
/// <item>a theme a website uses cannot be deleted by accident.</item>
/// </list>
/// </summary>
public sealed class ThemeNotificationHandler :
    INotificationHandler<ContentSavingNotification>,
    INotificationHandler<ContentPublishingNotification>,
    INotificationHandler<ContentMovingToRecycleBinNotification>
{
    private const string Category = "Theme";

    private readonly IContentService _content;
    private readonly IUmbfyMediaResolver _media;
    private readonly IThemeAuthorizationService _authorization;
    private readonly IWebsiteSettingsProvisioner _settings;
    private readonly ILogger<ThemeNotificationHandler> _logger;

    public ThemeNotificationHandler(
        IContentService content,
        IUmbfyMediaResolver media,
        IThemeAuthorizationService authorization,
        IWebsiteSettingsProvisioner settings,
        ILogger<ThemeNotificationHandler> logger)
    {
        _content = content;
        _media = media;
        _authorization = authorization;
        _settings = settings;
        _logger = logger;
    }

    /// <summary>
    /// ADR-0020: projects the theme's native properties onto a <see cref="ThemeRecipe"/> and writes it to the
    /// derived <c>design</c> snapshot. This is the only writer of that property, which is what keeps the native
    /// tabs the single editing surface. Locked panels are checked against the projected recipe, so an
    /// administrator's lock still holds now that editors change native properties rather than the JSON.
    /// </summary>
    public void Handle(ContentSavingNotification notification)
    {
        foreach (IContent content in notification.SavedEntities.Where(IsTheme))
        {
            ThemeRecipe projected = Project(content);

            if (LockViolation(content, projected) is { } message)
            {
                notification.CancelOperation(new EventMessage(Category, message, EventMessageType.Error));
                return;
            }

            content.SetValue(SiteBuilderAliases.ThemeDesign, projected.ToJson());
        }
    }

    /// <summary>
    /// Reads the theme's native property values and projects them. Theme nodes are invariant — every reader of
    /// <c>design</c> reads it without a culture, and a test holds the document type invariant — so the values
    /// are read without a culture too.
    /// </summary>
    private ThemeRecipe Project(IContent content)
    {
        Dictionary<string, string?> values = new(StringComparer.Ordinal);
        foreach (string alias in NativeThemeProperties.Aliases)
        {
            if (content.HasProperty(alias))
            {
                values[alias] = content.GetValue(alias)?.ToString();
            }
        }

        foreach (NativeThemeProperty files in NativeThemeProperties.All
                     .Where(p => p.Kind == NativeThemeValueKind.MediaFiles))
        {
            if (values.TryGetValue(files.Alias, out string? picked))
            {
                values[files.Alias] = ResolveFontFiles(picked);
            }
        }

        ThemeRecipe? previous = ThemeRecipe.Parse(content.GetValue<string>(SiteBuilderAliases.ThemeDesign));

        // Before the native properties are installed there is nothing to project from; leave the snapshot as it
        // is rather than overwrite a theme with defaults.
        return values.Count == 0 && previous is not null
            ? previous
            : ThemeRecipeProjection.Project(values, previous);
    }

    /// <summary>
    /// V1 issue #434: turns a font-files media picker's selection into the shape the recipe stores. The picker
    /// names Media items; the theme stores URLs, with the weight and style the file name gives. A file a
    /// browser cannot load (.ttf, .otf) and a key with no media behind it are dropped, so a wrong upload never
    /// produces an @font-face rule that 404s. An empty selection stays empty, which clears the files.
    /// </summary>
    private string? ResolveFontFiles(string? picked)
    {
        if (string.IsNullOrWhiteSpace(picked))
        {
            return picked;
        }

        List<RecipeFontFile> files = [];
        try
        {
            foreach (JsonNode? entry in JsonNode.Parse(picked)?.AsArray() ?? [])
            {
                string? key = entry?["mediaKey"]?.GetValue<string>() ?? entry?["key"]?.GetValue<string>();
                if (!Guid.TryParse(key, out Guid mediaKey) || _media.UrlForKey(mediaKey) is not { } url)
                {
                    continue;
                }

                if (FontFileNaming.Describe(url, out _) is { } described)
                {
                    files.Add(new RecipeFontFile { Url = described.Url, Weight = described.Weight, Style = described.Style });
                }
            }
        }
        catch (JsonException)
        {
            // A hand-edited value is not a selection: leave it to the projection, which keeps what is stored.
            return picked;
        }
        catch (InvalidOperationException)
        {
            return picked;
        }

        return JsonSerializer.Serialize(files, ThemeRecipe.Json);
    }

    public void Handle(ContentPublishingNotification notification)
    {
        foreach (IContent content in notification.PublishedEntities.Where(IsTheme))
        {
            ThemeRecipe? recipe = ThemeRecipe.Parse(content.GetValue<string>(SiteBuilderAliases.ThemeDesign));
            if (recipe is null)
            {
                continue;
            }

            ContrastCheck? blocking = ThemeContrastChecker.Check(recipe.Colors).FirstOrDefault(c => c.Blocking);
            if (blocking is not null)
            {
                notification.CancelOperation(new EventMessage(
                    Category,
                    $"\"{content.Name}\" can't be published yet: {blocking.Label.ToLowerInvariant()} is hard to read " +
                    $"(contrast {ColorMath.Format(blocking.Ratio)}:1, needs {ColorMath.Format(blocking.Required)}:1). " +
                    $"Use \"Fix\" in the Design tab or choose {blocking.Suggestion}.",
                    EventMessageType.Error));
                return;
            }
        }
    }

    public void Handle(ContentMovingToRecycleBinNotification notification)
    {
        foreach (MoveToRecycleBinEventInfo<IContent> move in notification.MoveInfoCollection.Where(m => IsTheme(m.Entity)))
        {
            IReadOnlyList<string> users = SettingsUsing(move.Entity);
            if (users.Count > 0)
            {
                notification.CancelOperation(new EventMessage(
                    Category,
                    $"This theme is used by {string.Join(", ", users.Select(u => "\"" + u + "\""))} and cannot be deleted. " +
                    "Choose another Theme on their Settings › Design tab first.",
                    EventMessageType.Error));
                return;
            }
        }
    }

    private static bool IsTheme(IContent content) =>
        string.Equals(content.ContentType.Alias, SiteBuilderAliases.ThemeDocumentType, StringComparison.Ordinal);

    /// <summary>The Website Settings (and Global Defaults) whose Theme is <paramref name="theme"/>.</summary>
    private List<string> SettingsUsing(IContent theme)
    {
        string udi = WebsiteSettingsProvisioner.Udi(theme.Key);
        List<string> names = [];
        if (_settings.FindSettingsRoot() is not { } root)
        {
            return names;
        }

        foreach (IContent settings in _content.GetPagedChildren(root.Id, 0, 500, out _))
        {
            if (string.Equals(settings.GetValue<string>(SiteBuilderAliases.SiteTheme)?.Trim(), udi, StringComparison.OrdinalIgnoreCase))
            {
                names.Add(settings.Name ?? "a website");
            }
        }

        return names;
    }

    /// <summary>
    /// A message when a non-administrator changes a locked panel (or the locks), else null. Changes
    /// made by code (imports, migrations) have no backoffice user and are not restricted.
    /// <paramref name="after"/> is the recipe projected from the native properties being saved.
    /// </summary>
    private string? LockViolation(IContent content, ThemeRecipe after)
    {
        if (!content.HasIdentity || _authorization.CurrentUser is not { } user || _authorization.CanPublish(user))
        {
            return null;
        }

        string? saved = _content.GetById(content.Id)?.GetValue<string>(SiteBuilderAliases.ThemeDesign);
        ThemeRecipe? before = ThemeRecipe.Parse(saved);
        if (before?.Locks is not { Count: > 0 } locks)
        {
            return null;
        }
        if (!SameSet(before.Locks, after.Locks))
        {
            return "Only administrators can change which parts of a theme are locked.";
        }

        List<string> changed = locks.Where(panel => !string.Equals(Panel(before, panel), Panel(after, panel), StringComparison.Ordinal)).ToList();
        if (changed.Count == 0)
        {
            return null;
        }

        _logger.LogInformation("Blocked change to locked theme panels {Panels} of {Theme}", string.Join(", ", changed), content.Name);
        return $"These parts of the theme are locked by an administrator: {string.Join(", ", changed.Select(Title))}. " +
               "Ask an administrator to change them, or undo your changes there.";
    }

    private static bool SameSet(List<string>? a, List<string>? b) =>
        new HashSet<string>(a ?? [], StringComparer.Ordinal).SetEquals(b ?? []);

    internal static string Panel(ThemeRecipe recipe, string panel) => panel switch
    {
        "colors" => JsonSerializer.Serialize(new { recipe.Colors, recipe.DarkMode }, ThemeRecipe.Json),
        "fonts" => JsonSerializer.Serialize(recipe.Fonts, ThemeRecipe.Json),
        "type" => JsonSerializer.Serialize(recipe.Type, ThemeRecipe.Json),
        "shape" => JsonSerializer.Serialize(recipe.Shape, ThemeRecipe.Json),
        // Spacing refines layout: a "layout" lock (possibly set before spacing existed) covers both.
        "layout" => JsonSerializer.Serialize(new { recipe.Layout, recipe.Logo, recipe.Spacing }, ThemeRecipe.Json),
        "motion" => JsonSerializer.Serialize(recipe.Motion, ThemeRecipe.Json),
        "advanced" => JsonSerializer.Serialize(recipe.Overrides, ThemeRecipe.Json),
        _ => string.Empty,
    };

    private static string Title(string panel) => panel switch
    {
        "colors" => "Colours",
        "fonts" => "Fonts",
        "type" => "Text sizes",
        "shape" => "Shapes & buttons",
        "layout" => "Layout & spacing",
        "motion" => "Motion",
        _ => "Advanced",
    };
}
