using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.PageContent;
using Editors = Umbraco.Cms.Core.Constants.PropertyEditors.Aliases;

namespace UMBFY.Umbraco.ContentStudio.Translation;

/// <summary>One property as Umbraco stores it. For a shared property both values are the same.</summary>
public sealed record StoredProperty(ComponentPropertyIntelligence Type, bool Varies, object? Source, object? Target);

/// <summary>A value to store. <see cref="Shared"/> means it belongs to no language.</summary>
public sealed record StoredWrite(string Alias, bool Shared, object? Value);

/// <summary>
/// Finds the texts of a page and builds the stored values for another language. Reading and writing use the same code, so
/// a text that is found is also a text that can be put back. Works on Umbraco's stored block format; anything that is not
/// text is copied unchanged, and a block's settings are never read as text, so a page looks the same in every language.
/// With the same language on both sides the texts are improved where they stand.
/// </summary>
public sealed partial class TranslationMap
{
    public const string PageGroup = "$page";
    public const string PageNameId = "$name";

    private const string PageGroupName = "";

    private readonly ComponentIntelligenceCatalogue _catalogue;
    private readonly string _source;
    private readonly string _target;
    private readonly bool _replace;
    private readonly bool _rewrite;
    private readonly IReadOnlyDictionary<string, string> _translations;
    private readonly List<TranslationText> _texts = [];
    private readonly List<TranslationSkipped> _skipped = [];
    private readonly List<StoredWrite> _writes = [];
    private int _used;
    private bool _kept;
    private int _depth;

    private TranslationMap(
        ComponentIntelligenceCatalogue catalogue, string source, string target, bool replace, IReadOnlyDictionary<string, string> translations)
    {
        _catalogue = catalogue;
        _source = source;
        _target = target;
        _replace = replace;
        _rewrite = string.Equals(source, target, StringComparison.OrdinalIgnoreCase);
        _translations = translations;
    }

    public IReadOnlyList<TranslationText> Texts => _texts;
    public IReadOnlyList<TranslationSkipped> Skipped => _skipped;

    /// <summary>What to store when <c>translations</c> are applied.</summary>
    public IReadOnlyList<StoredWrite> Writes => _writes;

    /// <param name="catalogue">The live schema.</param>
    /// <param name="properties">The page's properties.</param>
    /// <param name="source">The culture to translate from.</param>
    /// <param name="target">The culture to translate to.</param>
    /// <param name="replace">Whether a target language that has its own blocks may be rebuilt from the original.</param>
    /// <param name="roles">Mapped roles by property alias.</param>
    /// <param name="translations">Accepted translations by text id. Empty when only reading.</param>
    public static TranslationMap Create(
        ComponentIntelligenceCatalogue catalogue,
        IReadOnlyList<StoredProperty> properties,
        string source,
        string target,
        bool replace,
        IReadOnlyDictionary<string, string>? roles = null,
        IReadOnlyDictionary<string, string>? translations = null)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(properties);
        var map = new TranslationMap(catalogue, source, target, replace, translations ?? new Dictionary<string, string>());
        foreach (StoredProperty property in properties)
            map.Property(property, roles?.GetValueOrDefault(property.Type.Alias));
        return map;
    }

    private void Property(StoredProperty property, string? role)
    {
        var place = new Place(property.Type.Alias, PageGroup, PageGroupName, property.Type.Name);
        if (IsBlank(property.Source))
            return;

        if (_rewrite)
        {
            int before = _used;
            place = place with { Shared = _source.Length > 0 && !property.Varies };
            if (property.Source is string current
                && Value(property.Type, current, current, place, ownLanguage: true, role) is { } improved
                && _used > before)
            {
                _writes.Add(new StoredWrite(property.Type.Alias, !property.Varies, improved));
            }

            return;
        }

        if (property.Varies)
        {
            int texts = _texts.Count;
            int used = _used;
            object? value = property.Source is string text
                ? Value(property.Type, text, property.Target as string, place, ownLanguage: true, role)
                : Copy(property.Source!, property.Target, property.Type, place);

            // Without an accepted text there is nothing to show, and copied blocks would only be empty ones.
            if (value is not null && !Equals(value, property.Target) && (_texts.Count == texts || _used > used))
                _writes.Add(new StoredWrite(property.Type.Alias, Shared: false, value));
            return;
        }

        // One value for all languages: only blocks inside it can have their own languages.
        if (property.Source is string shared
            && Value(property.Type, shared, shared, place, ownLanguage: false, role) is { } changed
            && changed != shared)
        {
            _writes.Add(new StoredWrite(property.Type.Alias, Shared: true, changed));
        }
    }

    /// <summary>
    /// The value for the target language, or null to leave the field empty.
    /// <paramref name="ownLanguage"/> is false while the value is still shared by every language.
    /// </summary>
    private string? Value(ComponentPropertyIntelligence type, string source, string? target, Place place, bool ownLanguage, string? role = null)
    {
        // "You fill it" keeps AI from better words, but a person's text still belongs in the translation.
        if (!_kept && (type.Use == BlockFieldFiller.Never || (_rewrite && type.Use == BlockFieldFiller.You)))
        {
            // The blocks inside are still walked through, because a copy for another language needs that language's marks.
            _kept = true;
            string? same = Value(type, source, target, place, ownLanguage, role);
            _kept = false;
            return same;
        }

        switch (type.Kind)
        {
            case PropertyEditorKind.ShortText or PropertyEditorKind.LongText when IsCopy(type, source):
                if (ownLanguage)
                    return Text(type, source, target, place, role);
                Skip(place, TranslationSkipReasons.Shared);
                return source;

            case PropertyEditorKind.RichText:
                return RichText(type, source, target, place, ownLanguage, role);

            case PropertyEditorKind.BlockList or PropertyEditorKind.BlockGrid:
            case var _ when type.PropertyEditorAlias == Editors.SingleBlock:
                if (ReadObject(source) is not { } blocks || blocks["contentData"] is not JsonArray)
                    return Unreadable(source, target, place, ownLanguage);
                if (_rewrite)
                {
                    RewriteBlocks(blocks, place);
                    return blocks.ToJsonString(StoredJson);
                }

                if (!ownLanguage)
                {
                    SharedBlocks(blocks, place);
                    return blocks.ToJsonString(StoredJson);
                }

                JsonObject? existing = target is null ? null : ReadObject(target);
                if (!_replace && existing is not null && Keys(existing).Except(Keys(blocks)).Any())
                {
                    Skip(place, TranslationSkipReasons.OwnBlocks);
                    return target;
                }

                OwnBlocks(blocks, existing, place);
                return blocks.ToJsonString(StoredJson);

            case PropertyEditorKind.MultiUrlPicker when ownLanguage:
                return Links(type, source, target, place);

            // One text per line, such as a list of benefits.
            case var _ when type.PropertyEditorAlias == Editors.MultipleTextstring && TextTemplate.HasLetters(source):
                if (ownLanguage)
                    return Text(type, source, target, place, role, TranslationText.LinesKind);
                Skip(place, TranslationSkipReasons.Shared);
                return source;

            default:
                return ownLanguage ? (string?)Copy(source, target, type, place) : source;
        }
    }

    private string? Text(ComponentPropertyIntelligence type, string source, string? target, Place place, string? role, string? kind = null)
    {
        if (_kept)
            return string.IsNullOrWhiteSpace(target) ? source : target;
        _texts.Add(new TranslationText
        {
            Id = place.Id,
            GroupId = place.GroupId,
            GroupName = place.GroupName,
            Name = place.Name,
            Kind = kind ?? type.Kind,
            Role = role,
            MaxChars = type.Constraints?.MaxChars,
            Help = PageContentFieldPlanner.Help(type),
            Source = source,
            Existing = _rewrite ? string.Empty : target ?? string.Empty,
            Shared = place.Shared,
        });
        if (!_translations.TryGetValue(place.Id, out string? translated))
        {
            // A block with an empty field looks broken, so it shows the original words until they are translated.
            return !string.IsNullOrWhiteSpace(target) ? target : _depth > 0 ? source : null;
        }

        _used++;
        return translated;
    }

    /// <summary>The words on links and buttons. Where they lead stays the same.</summary>
    private string? Links(ComponentPropertyIntelligence type, string source, string? target, Place place)
    {
        bool own = !string.IsNullOrWhiteSpace(target);
        if (ReadArray(own ? target! : source) is not { } links || ReadArray(source) is not { } original || original.Count != links.Count)
            return (string?)Copy(source, target, type, place);
        if (!own)
            Skip(place, TranslationSkipReasons.Copied);

        int used = _used;
        for (int i = 0; i < links.Count; i++)
        {
            string name = TextOf(original[i]?["name"]);
            if (links[i] is not JsonObject link || !TextTemplate.HasLetters(name) || name.Contains("://", StringComparison.Ordinal))
                continue;
            string? changed = Text(type, name, own ? TextOf(link["name"]) : null, place with { Id = $"{place.Id}#{i}" }, null, PropertyEditorKind.ShortText);
            if (changed is not null)
                link["name"] = changed;
        }

        return _used > used || !own ? links.ToJsonString(StoredJson) : target;
    }

    /// <summary>Stored as markup plus the blocks inside it; older values are only the markup.</summary>
    private string? RichText(ComponentPropertyIntelligence type, string source, string? target, Place place, bool ownLanguage, string? role)
    {
        JsonObject? value = source.TrimStart().StartsWith('{') ? ReadObject(source) : null;
        string markup = value is null ? source : TextOf(value["markup"]);
        JsonObject? existing = target?.TrimStart().StartsWith('{') == true ? ReadObject(target) : null;
        string? existingMarkup = existing is null ? target : TextOf(existing["markup"]);

        string? translated = markup;
        if (TextTemplate.Html(markup).Parts.Any(p => p.HasWords))
        {
            if (ownLanguage)
                translated = Text(type, markup, existingMarkup, place, role);
            else
                Skip(place, TranslationSkipReasons.Shared);
        }

        if (value is null)
            return translated;

        if (value["blocks"] is JsonObject blocks && blocks["contentData"] is JsonArray { Count: > 0 })
        {
            if (_rewrite)
                RewriteBlocks(blocks, place);
            else if (ownLanguage)
                OwnBlocks(blocks, existing?["blocks"] as JsonObject, place);
            else
                SharedBlocks(blocks, place);
        }

        value["markup"] = translated ?? string.Empty;
        return translated is null && value["blocks"] is not JsonObject ? null : value.ToJsonString(StoredJson);
    }

    /// <summary>The texts this language shows, changed in place. Other languages, segments and the structure stay as they are.</summary>
    private void RewriteBlocks(JsonObject blocks, Place place)
    {
        foreach ((JsonObject block, ComponentIntelligenceEntry? type, Place blockPlace, bool settings) in Blocks(blocks, place))
        {
            if (settings)
                continue;
            foreach (JsonObject entry in (block["values"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (entry["segment"] is null && IsSharedOr(_source, entry))
                    Replace(entry, entry["value"], type, blockPlace with { Shared = place.Shared && entry["culture"] is null }, ownLanguage: true);
            }
        }
    }

    /// <summary>Blocks that belong to one language: the whole value is a copy of the original with the texts replaced.</summary>
    private void OwnBlocks(JsonObject blocks, JsonObject? existing, Place place)
    {
        var varying = new HashSet<string>(StringComparer.Ordinal);
        foreach ((JsonObject block, ComponentIntelligenceEntry? type, Place blockPlace, bool settings) in Blocks(blocks, place))
        {
            if (!settings && PageContentFieldPlanner.VariesByCulture(type?.Variations))
                varying.Add(KeyOf(block));
            if (block["values"] is not JsonArray values)
                continue;
            JsonObject? before = existing is null ? null : Find(existing, block, settings);
            foreach (JsonObject entry in values.OfType<JsonObject>().ToArray())
            {
                if (!IsSharedOr(_source, entry))
                {
                    values.Remove(entry);
                    continue;
                }

                string alias = TextOf(entry["alias"]);
                JsonNode? beforeValue = (before?["values"] as JsonArray)?.OfType<JsonObject>()
                    .FirstOrDefault(v => TextOf(v["alias"]) == alias && IsSharedOr(_target, v))?["value"];

                // The schema decides, because values stored before an element type got language variants have no culture.
                if (entry["culture"] is not null || Varies(type, alias))
                    entry["culture"] = _target;
                if (!settings && !Replace(entry, beforeValue, type, blockPlace, ownLanguage: true))
                    values.Remove(entry);
            }
        }

        if (blocks["expose"] is not JsonArray expose)
            return;
        foreach (JsonObject entry in expose.OfType<JsonObject>().ToArray())
        {
            if (!IsSharedOr(_source, entry))
                expose.Remove(entry);
            else if (entry["culture"] is not null || varying.Contains(KeyOf(entry, "contentKey")))
                entry["culture"] = _target;
        }
    }

    /// <summary>Blocks shared by all languages: the target language gets its own values next to the original ones.</summary>
    private void SharedBlocks(JsonObject blocks, Place place)
    {
        string property = place.Id.Split('/')[0] + "/";
        bool accepted = _translations.Keys.Any(id => id.StartsWith(property, StringComparison.Ordinal));
        foreach ((JsonObject block, ComponentIntelligenceEntry? type, Place blockPlace, bool settings) in Blocks(blocks, place))
        {
            if (block["values"] is not JsonArray values)
                continue;
            int texts = _texts.Count;
            var changes = new List<Action>();
            foreach (JsonObject entry in values.OfType<JsonObject>().ToArray())
            {
                if (entry["segment"] is not null)
                    continue;
                if (entry["culture"] is null)
                {
                    if (!settings)
                        Replace(entry, entry["value"], type, blockPlace, ownLanguage: false);
                    continue;
                }

                if (!Is(entry["culture"], _source))
                    continue;
                string alias = TextOf(entry["alias"]);
                JsonObject? own = values.OfType<JsonObject>().FirstOrDefault(v =>
                    TextOf(v["alias"]) == alias && v["segment"] is null && Is(v["culture"], _target));
                var added = (JsonObject)entry.DeepClone();
                added["culture"] = _target;
                if (!settings && !Replace(added, own?["value"], type, blockPlace, ownLanguage: true))
                    continue;
                if (own is null)
                    changes.Add(() => values.Add(added));
                else
                    changes.Add(() => own["value"] = added["value"]?.DeepClone());
            }

            // A block appears in a language only when it is exposed. Once one text of the grid is accepted all blocks
            // appear, because a page without some of its blocks is another design. Without any the page stays as it was.
            if (_texts.Count > texts && !accepted)
                continue;
            foreach (Action change in changes)
                change();
            if (!settings)
                Expose(blocks, block);
        }
    }

    private void Expose(JsonObject blocks, JsonObject block)
    {
        if (blocks["expose"] is not JsonArray expose)
            return;
        JsonObject[] own = [.. expose.OfType<JsonObject>().Where(e => SameKey(e["contentKey"], block["key"]) && e["segment"] is null)];
        if (own.FirstOrDefault(e => Is(e["culture"], _source)) is { } source && !own.Any(e => Is(e["culture"], _target)))
        {
            var added = (JsonObject)source.DeepClone();
            added["culture"] = _target;
            expose.Add(added);
        }
    }

    /// <summary>Replaces the value of one block field, in the form it was stored. False when the field is to be left out.</summary>
    private bool Replace(JsonObject entry, JsonNode? existing, ComponentIntelligenceEntry? blockType, Place block, bool ownLanguage)
    {
        string alias = TextOf(entry["alias"]);
        JsonNode? stored = entry["value"];
        ComponentPropertyIntelligence? type = blockType?.Properties.FirstOrDefault(p => p.Alias == alias);
        if (stored is null || type is null)
            return true;

        // Values of nested editors are stored as an object or as its text, depending on the editor and version.
        string source = Stored(stored)!;
        _depth++;
        string? changed = Value(type, source, Stored(existing), block.Field(alias, type.Name), ownLanguage);
        _depth--;
        if (changed is null)
            return false;
        if (changed != source)
            entry["value"] = stored is JsonValue ? (stored.GetValueKind() == JsonValueKind.String ? changed : JsonNode.Parse(changed)) : JsonNode.Parse(changed);
        return true;
    }

    private object? Copy(object source, object? target, ComponentPropertyIntelligence type, Place place)
    {
        if (!IsBlank(target) && (_depth == 0 || IsOwnChoice(type, source, target)))
            return target;
        if (type.Kind is not (PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.Boolean or PropertyEditorKind.Numeric or PropertyEditorKind.DateTime))
            Skip(place, TranslationSkipReasons.Copied);
        return source;
    }

    /// <summary>
    /// Whether the value a block already has in the other language stays: a picture, a link or something a person wrote.
    /// Everything else in a block decides how it looks, and that follows the original.
    /// </summary>
    private static bool IsOwnChoice(ComponentPropertyIntelligence type, object source, object? target) => type.Kind switch
    {
        PropertyEditorKind.MediaPicker or PropertyEditorKind.ContentPicker or PropertyEditorKind.MultiUrlPicker => true,
        PropertyEditorKind.ShortText or PropertyEditorKind.LongText => source is not string text || !IsCode(type.Alias, text),
        PropertyEditorKind.Unknown or PropertyEditorKind.Unsupported => target is string words && Words().IsMatch(words),
        _ => false,
    };

    private string? Unreadable(string source, string? target, Place place, bool ownLanguage)
    {
        Skip(place, TranslationSkipReasons.Unreadable);
        return ownLanguage ? target : source;
    }

    private void Skip(Place place, string reason)
    {
        // Keeping it as it is was the person's own choice, so there is nothing to check.
        if (!_kept)
            _skipped.Add(new TranslationSkipped(place.GroupName, place.Name, reason));
    }

    /// <summary>Every block with its settings, in the order the page shows them.</summary>
    private IEnumerable<(JsonObject Block, ComponentIntelligenceEntry? Type, Place Place, bool Settings)> Blocks(JsonObject value, Place place)
    {
        string order = value["layout"]?.ToJsonString() ?? string.Empty;
        IEnumerable<JsonObject> content = (value["contentData"] as JsonArray ?? []).OfType<JsonObject>()
            .OrderBy(b => order.IndexOf(TextOf(b["key"]), StringComparison.OrdinalIgnoreCase));
        foreach (JsonObject block in content.ToArray())
        {
            ComponentIntelligenceEntry? type = Type(block);
            yield return (block, type, place.Block(KeyOf(block), type?.Name ?? string.Empty), false);
        }

        foreach (JsonObject block in (value["settingsData"] as JsonArray ?? []).OfType<JsonObject>().ToArray())
        {
            ComponentIntelligenceEntry? type = Type(block);
            yield return (block, type, place.Block(KeyOf(block), type?.Name ?? string.Empty), true);
        }
    }

    private ComponentIntelligenceEntry? Type(JsonObject block) =>
        Guid.TryParse(TextOf(block["contentTypeKey"]), out Guid key) ? _catalogue.ElementTypes.FirstOrDefault(e => e.Key == key) : null;

    private static JsonObject? Find(JsonObject value, JsonObject block, bool settings) =>
        (value[settings ? "settingsData" : "contentData"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(b => SameKey(b["key"], block["key"]));

    private static IEnumerable<string> Keys(JsonObject value) =>
        (value["contentData"] as JsonArray ?? []).OfType<JsonObject>().Select(b => KeyOf(b));

    /// <summary>Written for a reader, and not an address, a code or a setting.</summary>
    private bool IsCopy(ComponentPropertyIntelligence type, string text) =>
        type.PropertyEditorAlias != Editors.EmailAddress
        && (type.Use == BlockFieldFiller.Ai || !PageContentFieldPlanner.IsTechnical(type.Alias))
        && (type.Use == BlockFieldFiller.Ai || !IsCode(type.Alias, text))
        && TextTemplate.HasLetters(text)

        // Better words for a picture need someone who sees it, and a fixed pattern leaves no room for other words.
        && !(_rewrite && (PageContentFieldPlanner.IsAltTextAlias(type.Alias) || !string.IsNullOrWhiteSpace(type.ValidationRegExp)))
        && (text.Any(char.IsWhiteSpace) || !(text.Contains("://", StringComparison.Ordinal) || text.Contains('@') || text[0] is '/' or '#'));

    /// <summary>A choice that is typed as text, such as <c>split-left</c>, a date or the size of a picture.</summary>
    private static bool IsCode(string alias, string text) =>
        !text.Any(char.IsWhiteSpace) && (DesignAliases().IsMatch(alias) || (Codes().IsMatch(text) && !WordAliases().IsMatch(alias)));

    [GeneratedRegex("^([a-z0-9]+([-_][a-z0-9]+)+|[0-9]{4}-[0-9]{2}-[0-9]{2}T.*)$")]
    private static partial Regex Codes();

    [GeneratedRegex("([Ll]ayout|[Vv]ariant|[Aa]lignment|[Pp]osition|[Tt]heme|[Rr]atio|[Ww]idth|[Hh]eight|[Ss]ize|[Cc]oordinates|^internalName)$")]
    private static partial Regex DesignAliases();

    // "e-mail" on a button is a word, "split-left" in a field called "look" is not.
    [GeneratedRegex("title|label|text|head|name|caption|question|answer|badge|description|message", RegexOptions.IgnoreCase)]
    private static partial Regex WordAliases();

    [GeneratedRegex(@"\p{L}\s+\p{L}")]
    private static partial Regex Words();

    private static bool IsBlank(object? value) => value is null || (value is string text && string.IsNullOrWhiteSpace(text));

    private static bool IsSharedOr(string culture, JsonObject entry) => entry["culture"] is null || Is(entry["culture"], culture);

    private static bool Is(JsonNode? culture, string expected) => string.Equals(TextOf(culture), expected, StringComparison.OrdinalIgnoreCase);

    private static bool SameKey(JsonNode? left, JsonNode? right) =>
        Guid.TryParse(TextOf(left), out Guid a) && Guid.TryParse(TextOf(right), out Guid b) && a == b;

    private static bool Varies(ComponentIntelligenceEntry? block, string alias) =>
        PageContentFieldPlanner.VariesByCulture(block?.Variations)
        && PageContentFieldPlanner.VariesByCulture(block?.Properties.FirstOrDefault(p => p.Alias == alias)?.Variations);

    private static string KeyOf(JsonObject block, string name = "key") =>
        Guid.TryParse(TextOf(block[name]), out Guid key) ? key.ToString("N") : string.Empty;

    private static string TextOf(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text ?? string.Empty : string.Empty;

    private static string? Stored(JsonNode? node) => node switch
    {
        null => null,
        JsonValue value when value.TryGetValue(out string? text) => text,
        _ => node.ToJsonString(StoredJson),
    };

    private static JsonObject? ReadObject(string json) => Read(json) as JsonObject;

    private static JsonArray? ReadArray(string json) => Read(json) as JsonArray;

    private static JsonNode? Read(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static readonly JsonSerializerOptions StoredJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private sealed record Place(string Id, string GroupId, string GroupName, string Name, bool Shared = false)
    {
        /// <summary>A block inside another block belongs to the outer one's group.</summary>
        public Place Block(string key, string name) => GroupId == PageGroup
            ? new Place($"{Id}/{key}", key, name, string.Empty, Shared)
            : this with { Id = $"{Id}/{key}" };

        public Place Field(string alias, string name) => this with { Id = $"{Id}/{alias}", Name = Name.Length == 0 ? name : $"{Name}: {name}" };
    }
}
