using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.PageContent;

namespace UMBFY.Umbraco.ContentStudio.Translation;

/// <summary>One property as Umbraco stores it. For a shared property both values are the same.</summary>
public sealed record StoredProperty(ComponentPropertyIntelligence Type, bool Varies, object? Source, object? Target);

/// <summary>A value to store. <see cref="Shared"/> means it belongs to no language.</summary>
public sealed record StoredWrite(string Alias, bool Shared, object? Value);

/// <summary>
/// Finds the texts of a page and builds the stored values for another language. Reading and writing use the same code, so
/// a text that is found is also a text that can be put back. Works on Umbraco's stored block format; anything that is not
/// text is copied unchanged.
/// </summary>
public sealed class TranslationMap
{
    public const string PageGroup = "$page";
    public const string PageNameId = "$name";

    private const string PageGroupName = "";

    private readonly ComponentIntelligenceCatalogue _catalogue;
    private readonly string _source;
    private readonly string _target;
    private readonly bool _replace;
    private readonly IReadOnlyDictionary<string, string> _translations;
    private readonly List<TranslationText> _texts = [];
    private readonly List<TranslationSkipped> _skipped = [];
    private readonly List<StoredWrite> _writes = [];
    private int _used;

    private TranslationMap(
        ComponentIntelligenceCatalogue catalogue, string source, string target, bool replace, IReadOnlyDictionary<string, string> translations)
    {
        _catalogue = catalogue;
        _source = source;
        _target = target;
        _replace = replace;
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
                if (ReadObject(source) is not { } blocks || blocks["contentData"] is not JsonArray)
                    return Unreadable(source, target, place, ownLanguage);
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

            default:
                return ownLanguage ? (string?)Copy(source, target, type, place) : source;
        }
    }

    private string? Text(ComponentPropertyIntelligence type, string source, string? target, Place place, string? role)
    {
        _texts.Add(new TranslationText
        {
            Id = place.Id,
            GroupId = place.GroupId,
            GroupName = place.GroupName,
            Name = place.Name,
            Kind = type.Kind,
            Role = role,
            MaxChars = type.Constraints?.MaxChars,
            Source = source,
            Existing = target ?? string.Empty,
        });
        if (!_translations.TryGetValue(place.Id, out string? translated))
            return string.IsNullOrWhiteSpace(target) ? null : target;
        _used++;
        return translated;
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
            if (ownLanguage)
                OwnBlocks(blocks, existing?["blocks"] as JsonObject, place);
            else
                SharedBlocks(blocks, place);
        }

        value["markup"] = translated ?? string.Empty;
        return translated is null && value["blocks"] is not JsonObject ? null : value.ToJsonString(StoredJson);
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
                if (!Replace(entry, beforeValue, type, blockPlace, ownLanguage: true))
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
        foreach ((JsonObject block, ComponentIntelligenceEntry? type, Place blockPlace, bool settings) in Blocks(blocks, place))
        {
            if (block["values"] is not JsonArray values)
                continue;
            int texts = _texts.Count;
            int used = _used;
            foreach (JsonObject entry in values.OfType<JsonObject>().ToArray())
            {
                if (entry["segment"] is not null)
                    continue;
                if (entry["culture"] is null)
                {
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
                if (!Replace(added, own?["value"], type, blockPlace, ownLanguage: true))
                    continue;
                if (own is null)
                    values.Add(added);
                else
                    own["value"] = added["value"]?.DeepClone();
            }

            // A block appears in a language only when it is exposed. One without any accepted text stays hidden.
            if (!settings && (_texts.Count == texts || _used > used))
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
        string? changed = Value(type, source, Stored(existing), block.Field(alias, type.Name), ownLanguage);
        if (changed is null)
            return false;
        if (changed != source)
            entry["value"] = stored is JsonValue ? (stored.GetValueKind() == JsonValueKind.String ? changed : JsonNode.Parse(changed)) : JsonNode.Parse(changed);
        return true;
    }

    private object? Copy(object source, object? target, ComponentPropertyIntelligence type, Place place)
    {
        if (!IsBlank(target))
            return target;
        if (type.Kind is not (PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.Boolean or PropertyEditorKind.Numeric or PropertyEditorKind.DateTime))
            Skip(place, TranslationSkipReasons.Copied);
        return source;
    }

    private string? Unreadable(string source, string? target, Place place, bool ownLanguage)
    {
        Skip(place, TranslationSkipReasons.Unreadable);
        return ownLanguage ? target : source;
    }

    private void Skip(Place place, string reason) => _skipped.Add(new TranslationSkipped(place.GroupName, place.Name, reason));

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
    private static bool IsCopy(ComponentPropertyIntelligence type, string text) =>
        type.PropertyEditorAlias != global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.EmailAddress
        && !PageContentFieldPlanner.IsTechnical(type.Alias)
        && TextTemplate.HasLetters(text)
        && (text.Any(char.IsWhiteSpace) || !(text.Contains("://", StringComparison.Ordinal) || text.Contains('@') || text[0] is '/' or '#'));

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

    private static JsonObject? ReadObject(string json)
    {
        try
        {
            return JsonNode.Parse(json) as JsonObject;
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

    private sealed record Place(string Id, string GroupId, string GroupName, string Name)
    {
        /// <summary>A block inside another block belongs to the outer one's group.</summary>
        public Place Block(string key, string name) => GroupId == PageGroup
            ? new Place($"{Id}/{key}", key, name, string.Empty)
            : this with { Id = $"{Id}/{key}" };

        public Place Field(string alias, string name) => this with { Id = $"{Id}/{alias}", Name = Name.Length == 0 ? name : $"{Name}: {name}" };
    }
}
