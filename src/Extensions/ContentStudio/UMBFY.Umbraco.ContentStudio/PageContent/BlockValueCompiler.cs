using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.PagePlanning;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>
/// Turns accepted sections into a native Block Grid or Block List value, in the format the backoffice editor sends.
/// The server creates every key and takes spans, areas and settings types from the live configuration; nothing
/// structural comes from the model.
/// </summary>
public sealed class BlockValueCompiler
{
    private const int DefaultGridColumns = 12;

    private readonly ComponentIntelligenceCatalogue _catalogue;
    private readonly string? _culture;
    private readonly Func<Guid> _newKey;
    private readonly IReadOnlyDictionary<(string SectionId, string Slot), PagePictureValue> _pictures;
    private readonly IReadOnlyDictionary<(string SectionId, string Slot), PageLinkValue> _links;

    /// <param name="catalogue">The live block configuration.</param>
    /// <param name="culture">The culture being written, or null when the document does not vary by culture.</param>
    /// <param name="newKey">Creates block keys; replaced in tests to make the output predictable.</param>
    /// <param name="pictures">The checked pictures the reviewer chose.</param>
    /// <param name="links">The checked links the reviewer chose.</param>
    public BlockValueCompiler(
        ComponentIntelligenceCatalogue catalogue,
        string? culture,
        Func<Guid>? newKey = null,
        IReadOnlyDictionary<(string SectionId, string Slot), PagePictureValue>? pictures = null,
        IReadOnlyDictionary<(string SectionId, string Slot), PageLinkValue>? links = null)
    {
        _catalogue = catalogue ?? throw new ArgumentNullException(nameof(catalogue));
        _culture = string.IsNullOrWhiteSpace(culture) ? null : culture.Trim();
        _newKey = newKey ?? Guid.NewGuid;
        _pictures = pictures ?? new Dictionary<(string SectionId, string Slot), PagePictureValue>();
        _links = links ?? new Dictionary<(string SectionId, string Slot), PageLinkValue>();
    }

    /// <summary>
    /// Compiles the sections of one property. <paramref name="written"/> holds the accepted sections by id; a planned
    /// section that is missing from it, or whose parent is missing, is left out.
    /// </summary>
    public JsonObject Compile(
        DocumentCompositionProperty property,
        IReadOnlyList<PagePlanSection> sections,
        IReadOnlyDictionary<string, PageContentSection> written)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(sections);
        ArgumentNullException.ThrowIfNull(written);

        BlockEditorIntelligence editor = _catalogue.BlockEditors.FirstOrDefault(e => e.DataTypeKey == property.DataTypeKey)
            ?? throw new PagePlanningValidationException($"The block editor of '{property.PropertyName}' was not found.");
        bool grid = editor.Kind == PropertyEditorKind.BlockGrid;

        PagePlanSection[] accepted =
            [.. sections.Where(s => written.ContainsKey(s.ClientTempId)).OrderBy(s => s.SortOrder)];
        var data = new BlockData();
        var layout = new JsonArray();
        foreach (PagePlanSection section in accepted.Where(s => string.IsNullOrEmpty(s.ParentClientTempId)))
            layout.Add(grid ? GridItem(section, areaColumns: null) : ListItem(section));

        return data.ToValue(property.PropertyEditorAlias, layout);

        JsonObject ListItem(PagePlanSection section) => Layout(section, Registration(section));

        JsonObject GridItem(PagePlanSection section, int? areaColumns)
        {
            BlockTypeIntelligence registration = Registration(section);
            JsonObject item = Layout(section, registration);
            item["columnSpan"] = section.ColumnSpan ?? DefaultColumnSpan(registration, areaColumns ?? editor.GridColumns ?? DefaultGridColumns);
            item["rowSpan"] = section.RowSpan ?? Math.Max(registration.RowMinSpan ?? 1, 1);

            var areas = new JsonArray();
            foreach (BlockAreaCapability area in registration.Areas)
            {
                int columns = area.ColumnSpan ?? registration.AreaGridColumns ?? editor.GridColumns ?? DefaultGridColumns;
                areas.Add(new JsonObject
                {
                    ["key"] = area.Key.ToString(),
                    ["items"] = new JsonArray(
                    [
                        .. accepted
                            .Where(s => s.ParentClientTempId == section.ClientTempId && s.AreaKey == area.Key)
                            .Select(s => (JsonNode)GridItem(s, columns)),
                    ]),
                });
            }

            item["areas"] = areas;
            return item;
        }

        JsonObject Layout(PagePlanSection section, BlockTypeIntelligence registration)
        {
            ComponentIntelligenceEntry element = Element(section.ContentElementTypeKey);
            PageContentFieldPlan plan = PageContentFieldPlanner.Plan(element, _catalogue);
            Guid contentKey = AddContent(
                data,
                element.Key,
                PageContentFieldPlanner.VariesByCulture(element.Variations),
                plan.Fields,
                written[section.ClientTempId].Values,
                plan.Pictures,
                plan.Links,
                section.ClientTempId,
                alias => alias);
            var item = new JsonObject { ["contentKey"] = contentKey.ToString() };
            AddSettings(data, item, registration.SettingsElementTypeKey);
            return item;
        }

        BlockTypeIntelligence Registration(PagePlanSection section) =>
            editor.Blocks.FirstOrDefault(b => b.ContentElementTypeKey == section.ContentElementTypeKey)
            ?? throw new PagePlanningValidationException(
                $"'{section.ContentElementTypeName}' is no longer allowed in '{property.PropertyName}'.");
    }

    /// <summary>The value of one field in the format its editor sends to Umbraco.</summary>
    public JsonNode EditorValue(PageContentField field, PageContentValue value)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(value);
        return field.Kind switch
        {
            PropertyEditorKind.BlockList => throw new ArgumentException("A list belongs to a section.", nameof(field)),
            PropertyEditorKind.RichText => new JsonObject { ["markup"] = value.Text, ["blocks"] = null },
            PropertyEditorKind.Dropdown => new JsonArray(value.Text),
            _ => JsonValue.Create(value.Text),
        };
    }

    private JsonObject ItemList(PageContentField field, PageContentValue value, string sectionId)
    {
        var data = new BlockData();
        var layout = new JsonArray();
        BlockEditorIntelligence? grid = field.ItemGridDataTypeKey is { } gridKey
            ? _catalogue.BlockEditors.FirstOrDefault(e => e.DataTypeKey == gridKey)
            : null;
        BlockTypeIntelligence? registration = grid?.Blocks.FirstOrDefault(b => b.ContentElementTypeKey == field.ItemElementTypeKey);
        for (int i = 0; i < value.Items.Count; i++)
        {
            int index = i;
            Guid key = AddContent(
                data, field.ItemElementTypeKey, field.ItemVariesByCulture, field.ItemFields, value.Items[i].Values,
                field.ItemPictures, field.ItemLinks, sectionId, alias => PagePictures.ItemSlot(field.Alias, index, alias));
            var entry = new JsonObject { ["contentKey"] = key.ToString() };
            AddSettings(data, entry, field.ItemSettingsElementTypeKey);
            if (registration is not null)
            {
                entry["columnSpan"] = DefaultColumnSpan(registration, grid!.GridColumns ?? DefaultGridColumns);
                entry["rowSpan"] = Math.Max(registration.RowMinSpan ?? 1, 1);
                entry["areas"] = new JsonArray(
                    [.. registration.Areas.Select(a => new JsonObject { ["key"] = a.Key.ToString(), ["items"] = new JsonArray() })]);
            }

            layout.Add(entry);
        }

        return data.ToValue(
            field.ItemGridDataTypeKey is null
                ? global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.BlockList
                : global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.BlockGrid,
            layout);
    }

    private Guid AddContent(
        BlockData data,
        Guid elementTypeKey,
        bool elementVaries,
        IReadOnlyList<PageContentField> fields,
        IReadOnlyList<PageContentValue> values,
        IReadOnlyList<PageContentPicture> pictures,
        IReadOnlyList<PageContentLink> links,
        string sectionId,
        Func<string, string> slot)
    {
        Guid key = _newKey();
        var stored = new JsonArray();
        foreach (PageContentValue value in values)
        {
            if (fields.FirstOrDefault(f => f.Key == value.Key) is not { } field)
            {
                // Somebody took this field back from AI after the text was written, so it stays for them to fill.
                if (_catalogue.ElementTypes.FirstOrDefault(e => e.Key == elementTypeKey)?.Properties.Any(p => p.Alias == value.Key
                        && p.Use is BlockFieldFiller.You or BlockFieldFiller.Never) == true)
                {
                    continue;
                }

                throw new PagePlanningValidationException($"The field '{value.Name}' no longer exists. Write the page again.");
            }

            Store(
                field.Alias,
                field.VariesByCulture,
                field.Kind == PropertyEditorKind.BlockList ? ItemList(field, value, sectionId) : EditorValue(field, value));
        }

        foreach (PageContentPicture picture in pictures)
        {
            if (!_pictures.TryGetValue((sectionId, slot(picture.Alias)), out PagePictureValue? chosen))
                continue;
            Store(picture.Alias, picture.VariesByCulture, new JsonArray(new JsonObject
            {
                ["key"] = _newKey().ToString(),
                ["mediaKey"] = chosen.MediaKey.ToString(),
                ["mediaTypeAlias"] = chosen.MediaTypeAlias,
                ["crops"] = new JsonArray(),
                ["focalPoint"] = null,
            }));
            if (picture.AltText is { } alt && chosen.AltText.Length > 0)
                Store(alt.Alias, alt.VariesByCulture, JsonValue.Create(chosen.AltText));
        }

        foreach (PageContentLink link in links)
        {
            if (_links.TryGetValue((sectionId, slot(link.Alias)), out PageLinkValue? target))
                Store(link.Alias, link.VariesByCulture, LinkValue(link, target));
        }

        data.Content.Add(new JsonObject
        {
            ["contentTypeKey"] = elementTypeKey.ToString(),
            ["key"] = key.ToString(),
            ["values"] = stored,
        });
        data.Expose.Add(new JsonObject
        {
            ["contentKey"] = key.ToString(),
            ["culture"] = elementVaries ? _culture : null,
            ["segment"] = null,
        });
        return key;

        void Store(string alias, bool varies, JsonNode editorValue) => stored.Add(new JsonObject
        {
            ["alias"] = alias,
            ["culture"] = varies ? _culture : null,
            ["segment"] = null,
            ["value"] = editorValue,
        });
    }

    private static JsonNode LinkValue(PageContentLink link, PageLinkValue target) =>
        link.EditorAlias switch
        {
            global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.MultiUrlPicker => new JsonArray(new JsonObject
            {
                ["type"] = target.DocumentKey is null ? "external" : "document",
                ["unique"] = target.DocumentKey?.ToString(),
                ["url"] = target.Url,
                ["name"] = target.Text,
            }),
            global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.MultiNodeTreePicker => new JsonArray(new JsonObject
            {
                ["type"] = "document",
                ["unique"] = target.DocumentKey?.ToString(),
            }),
            _ => JsonValue.Create(target.DocumentKey?.ToString() ?? string.Empty),
        };

    /// <summary>Like the backoffice, a block with a settings type always gets settings, left at the site's defaults.</summary>
    private void AddSettings(BlockData data, JsonObject layoutItem, Guid? settingsElementTypeKey)
    {
        if (settingsElementTypeKey is not { } typeKey || typeKey == Guid.Empty)
            return;

        Guid key = _newKey();
        layoutItem["settingsKey"] = key.ToString();
        data.Settings.Add(new JsonObject
        {
            ["contentTypeKey"] = typeKey.ToString(),
            ["key"] = key.ToString(),
            ["values"] = new JsonArray(),
        });
    }

    private ComponentIntelligenceEntry Element(Guid key) =>
        _catalogue.ElementTypes.FirstOrDefault(e => e.Key == key)
        ?? throw new PagePlanningValidationException("A planned block type no longer exists. Create a new plan.");

    /// <summary>The widest allowed span that fits, which is what the editor picks for a new block.</summary>
    private static int DefaultColumnSpan(BlockTypeIntelligence registration, int available)
    {
        int[] fitting = [.. registration.ColumnSpanOptions.Where(o => o > 0 && o <= available)];
        return fitting.Length > 0 ? fitting.Max() : available;
    }

    private sealed class BlockData
    {
        public JsonArray Content { get; } = [];
        public JsonArray Settings { get; } = [];
        public JsonArray Expose { get; } = [];

        public JsonObject ToValue(string editorAlias, JsonArray layout) => new()
        {
            ["layout"] = new JsonObject { [editorAlias] = layout },
            ["contentData"] = Content,
            ["settingsData"] = Settings,
            ["expose"] = Expose,
        };
    }
}
