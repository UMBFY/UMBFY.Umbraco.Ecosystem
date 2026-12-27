using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

public interface IStarterKitDataTypeInstaller
{
    Task<StarterKitDataTypeSet> EnsureDataTypesAsync(
        List<string> created,
        List<string> skipped,
        List<string> diagnostics,
        CancellationToken cancellationToken = default);

    Task<IDataType> EnsureBlockListAsync(
        Guid key,
        string name,
        Guid contentElementTypeKey,
        Guid folderKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default,
        string? blockLabel = null,
        int maxBlocks = 50);

    /// <summary>
    /// 0.80: a Block List offering several element types, each with its settings type. Created once; an existing data
    /// type (and anything a site changed on it) is kept.
    /// </summary>
    Task<IDataType> EnsureBlockListAsync(
        Guid key,
        string name,
        IReadOnlyList<(Guid Content, Guid? Settings)> blocks,
        Guid folderKey,
        int maxBlocks,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The picture of each package item in a Block List's "Add content" picker (<see cref="BlockListThumbnails"/>). A
    /// picture a site chose is kept; a data type that is missing or already right is not saved.
    /// </summary>
    Task EnsureBlockListThumbnailsAsync(Guid key, List<string> created, CancellationToken cancellationToken = default);

    /// <summary>0.76: what each entry of an existing Block List shows (no-op when the data type is missing or already labelled).</summary>
    Task EnsureBlockListLabelAsync(Guid key, string label, List<string> created, CancellationToken cancellationToken = default);

    Task<IDataType> EnsureBlockGridAsync(
        Guid folderKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default);
}

public sealed class StarterKitDataTypeSet
{
    public required IDataType TextBox { get; init; }
    public required IDataType TextArea { get; init; }
    public required IDataType Description { get; init; }
    public required IDataType RichText { get; init; }
    public required IDataType HeadingLevel { get; init; }
    public required IDataType Heading { get; init; }
    public required IDataType MediaSource { get; init; }
    public required IDataType HeroHeight { get; init; }
    public required IDataType ButtonSize { get; init; }
    public required IDataType ButtonShape { get; init; }
    public required IDataType IconPosition { get; init; }
    public required IDataType ContainerWidth { get; init; }
    public required IDataType SingleImage { get; init; }
    public required IDataType MultipleImages { get; init; }
    public required IDataType LogoMedia { get; init; }
    public required IDataType SingleLink { get; init; }
    public required IDataType NavigationLinks { get; init; }
    public required IDataType TrueFalse { get; init; }
    public required IDataType Integer { get; init; }
    public required IDataType Decimal { get; init; }
    public required IDataType RelatedContent { get; init; }
    public required IDataType Typography { get; init; }
    public required IDataType Background { get; init; }
    public required IDataType ButtonStyle { get; init; }
    public required IDataType SectionStyle { get; init; }
    public required IDataType Spacing { get; init; }
    public required IDataType Layout { get; init; }
    public required IDataType Responsive { get; init; }
    public required IDataType Tracking { get; init; }
    public required IDataType ThemeSelector { get; init; }

    /// <summary>
    /// Each component's own Style (variant) picker, keyed by its settings element type. Filled by the schema
    /// installer before any settings type is built, so a fresh install never creates the shared Component / Hero
    /// Variant data types (0.69).
    /// </summary>
    public IReadOnlyDictionary<Guid, IDataType> VariantPickers { get; internal set; } = new Dictionary<Guid, IDataType>();

    /// <summary>The Style picker for a component's settings type.</summary>
    public IDataType Variant(Guid settingsKey) =>
        VariantPickers.TryGetValue(settingsKey, out IDataType? picker)
            ? picker
            : throw new InvalidOperationException($"No Style picker for settings type {settingsKey}.");
}

public sealed partial class StarterKitDataTypeInstaller : IStarterKitDataTypeInstaller
{
    private readonly IDataTypeService _dataTypes;
    private readonly IStarterKitSchemaFolderInstaller _folders;
    private readonly PropertyEditorCollection _propertyEditors;
    private readonly IConfigurationEditorJsonSerializer _serializer;
    private readonly ILogger<StarterKitDataTypeInstaller> _logger;
    private readonly ICoreScopeProvider _scopes;

    public StarterKitDataTypeInstaller(
        IDataTypeService dataTypes,
        IStarterKitSchemaFolderInstaller folders,
        PropertyEditorCollection propertyEditors,
        IConfigurationEditorJsonSerializer serializer,
        ILogger<StarterKitDataTypeInstaller> logger,
        ICoreScopeProvider scopes)
    {
        _scopes = scopes;
        _dataTypes = dataTypes;
        _folders = folders;
        _propertyEditors = propertyEditors;
        _serializer = serializer;
        _logger = logger;
    }

    /// <summary>
    /// Saves a data type in a transaction that takes Umbraco's content-type write lock before anything else.
    /// </summary>
    /// <remarks>
    /// RELEASE-GATES §26: Umbraco's data type save takes no lock. It reads (the name and key checks) and then inserts.
    /// On SQLite (WAL, deferred transactions), a commit by any other connection between that read and that insert
    /// makes the insert fail with SQLITE_BUSY_SNAPSHOT on every retry, and Umbraco retries it for minutes. Taking a write
    /// lock first makes this transaction the writer from its first statement, so no other commit can land inside it.
    /// </remarks>
    private async Task<Attempt<IDataType, DataTypeOperationStatus>> CreateLockedAsync(IDataType dataType, Guid userKey)
    {
        using ICoreScope scope = _scopes.CreateCoreScope();
        scope.WriteLock(Constants.Locks.ContentTypes);
        Attempt<IDataType, DataTypeOperationStatus> result = await _dataTypes.CreateAsync(dataType, userKey).ConfigureAwait(false);
        scope.Complete();
        return result;
    }

    /// <inheritdoc cref="CreateLockedAsync"/>
    internal async Task<Attempt<IDataType, DataTypeOperationStatus>> UpdateLockedAsync(IDataType dataType, Guid userKey)
    {
        using ICoreScope scope = _scopes.CreateCoreScope();
        scope.WriteLock(Constants.Locks.ContentTypes);
        Attempt<IDataType, DataTypeOperationStatus> result = await _dataTypes.UpdateAsync(dataType, userKey).ConfigureAwait(false);
        scope.Complete();
        return result;
    }

    public async Task<StarterKitDataTypeSet> EnsureDataTypesAsync(
        List<string> created,
        List<string> skipped,
        List<string> diagnostics,
        CancellationToken cancellationToken = default)
    {
        IDataType textBox = await RequireBuiltinAsync(Constants.PropertyEditors.Aliases.TextBox, cancellationToken)
            .ConfigureAwait(false);
        IDataType textArea = await RequireBuiltinAsync(Constants.PropertyEditors.Aliases.TextArea, cancellationToken)
            .ConfigureAwait(false);

        IDataType description = await EnsureConfiguredAsync(
                StarterKitDataTypeCatalog.DescriptionKey,
                StarterKitDataTypeCatalog.DescriptionName,
                Constants.PropertyEditors.Aliases.TextArea,
                StarterKitDataTypeCatalog.TextAreaUiAlias,
                SchemaFolderCatalog.DtContentKey,
                configuration: null,
                ValueStorageType.Ntext,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        string richTextUi = await ResolveEditorUiAliasAsync(
                Constants.PropertyEditors.Aliases.RichText,
                StarterKitDataTypeCatalog.RichTextUiAlias,
                cancellationToken)
            .ConfigureAwait(false);
        IDataType richText = await EnsureRichTextToolbarAsync(await EnsureConfiguredAsync(
                StarterKitDataTypeCatalog.RichTextKey,
                StarterKitDataTypeCatalog.RichTextName,
                Constants.PropertyEditors.Aliases.RichText,
                richTextUi,
                SchemaFolderCatalog.DtContentKey,
                configuration: null,
                ValueStorageType.Ntext,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false), created, cancellationToken)
            .ConfigureAwait(false);

        IDataType headingLevel = await EnsureDropdownAsync(
                StarterKitDataTypeCatalog.HeadingLevelKey,
                StarterKitDataTypeCatalog.HeadingLevelName,
                SchemaFolderCatalog.DtContentKey,
                StarterKitDataTypeCatalog.HeadingLevelItems,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType heroHeight = await EnsureDropdownAsync(
                StarterKitDataTypeCatalog.HeroHeightKey,
                StarterKitDataTypeCatalog.HeroHeightName,
                SchemaFolderCatalog.DtContentKey,
                StarterKitDataTypeCatalog.HeroHeightItems,
                PropertyEditorCatalog.DropdownChipPicker,
                reconcile: true,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // Button Size / Shape / Icon Position: DropDown.Flexible storage + visual chip/checkbox UI.
        IDataType buttonSize = await EnsureDropdownAsync(
                StarterKitDataTypeCatalog.ButtonSizeKey,
                StarterKitDataTypeCatalog.ButtonSizeName,
                SchemaFolderCatalog.DtContentKey,
                StarterKitDataTypeCatalog.ButtonSizeItems,
                PropertyEditorCatalog.DropdownChipPicker,
                reconcile: true,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType buttonShape = await EnsureDropdownAsync(
                StarterKitDataTypeCatalog.ButtonShapeKey,
                StarterKitDataTypeCatalog.ButtonShapeName,
                SchemaFolderCatalog.DtContentKey,
                StarterKitDataTypeCatalog.ButtonShapeItems,
                PropertyEditorCatalog.DropdownChipPicker,
                reconcile: true,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType iconPosition = await EnsureDropdownAsync(
                StarterKitDataTypeCatalog.IconPositionKey,
                StarterKitDataTypeCatalog.IconPositionName,
                SchemaFolderCatalog.DtContentKey,
                StarterKitDataTypeCatalog.IconPositionItems,
                PropertyEditorCatalog.DropdownChipPicker,
                reconcile: true,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);


        IDataType containerWidth = await EnsureDropdownAsync(
                StarterKitDataTypeCatalog.ContainerWidthKey,
                StarterKitDataTypeCatalog.ContainerWidthName,
                SchemaFolderCatalog.DtLayoutResponsiveKey,
                StarterKitDataTypeCatalog.ContainerWidthItems,
                PropertyEditorCatalog.VisualChoice,
                reconcile: true,
                created,
                skipped,
                cancellationToken,
                visual: "media-width")
            .ConfigureAwait(false);

        IDataType singleImage = await EnsureMediaPickerAsync(
                StarterKitDataTypeCatalog.SingleImageKey,
                StarterKitDataTypeCatalog.SingleImageName,
                multiple: false,
                max: 1,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType multipleImages = await EnsureMediaPickerAsync(
                StarterKitDataTypeCatalog.MultipleImagesKey,
                StarterKitDataTypeCatalog.MultipleImagesName,
                multiple: true,
                max: 50,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType logoMedia = await EnsureMediaPickerAsync(
                StarterKitDataTypeCatalog.LogoMediaKey,
                StarterKitDataTypeCatalog.LogoMediaName,
                multiple: false,
                max: 1,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType singleLink = await EnsureMultiUrlAsync(
                StarterKitDataTypeCatalog.SingleLinkKey,
                StarterKitDataTypeCatalog.SingleLinkName,
                max: 1,
                SchemaFolderCatalog.DtLinksButtonsKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType navigationLinks = await EnsureMultiUrlAsync(
                StarterKitDataTypeCatalog.NavigationLinkListKey,
                StarterKitDataTypeCatalog.NavigationLinkListName,
                max: 20,
                SchemaFolderCatalog.DtLinksButtonsKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType trueFalse = await EnsureConfiguredAsync(
                StarterKitDataTypeCatalog.TrueFalseKey,
                StarterKitDataTypeCatalog.TrueFalseName,
                Constants.PropertyEditors.Aliases.Boolean,
                StarterKitDataTypeCatalog.ToggleUiAlias,
                SchemaFolderCatalog.DtContentKey,
                configuration: null,
                ValueStorageType.Integer,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType integer = await EnsureConfiguredAsync(
                StarterKitDataTypeCatalog.IntegerKey,
                StarterKitDataTypeCatalog.IntegerName,
                Constants.PropertyEditors.Aliases.Integer,
                StarterKitDataTypeCatalog.IntegerUiAlias,
                SchemaFolderCatalog.DtContentKey,
                configuration: null,
                ValueStorageType.Integer,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType decimalDt = await EnsureConfiguredAsync(
                StarterKitDataTypeCatalog.DecimalKey,
                StarterKitDataTypeCatalog.DecimalName,
                Constants.PropertyEditors.Aliases.Decimal,
                StarterKitDataTypeCatalog.DecimalUiAlias,
                SchemaFolderCatalog.DtContentKey,
                configuration: null,
                ValueStorageType.Decimal,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType relatedContent = await EnsureConfiguredAsync(
                StarterKitDataTypeCatalog.RelatedContentPickerKey,
                StarterKitDataTypeCatalog.RelatedContentPickerName,
                Constants.PropertyEditors.Aliases.ContentPicker,
                StarterKitDataTypeCatalog.DocumentPickerUiAlias,
                SchemaFolderCatalog.DtContentKey,
                configuration: null,
                ValueStorageType.Nvarchar,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType typography = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.TypographyPickerKey,
                StarterKitDataTypeCatalog.TypographyPickerName,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType heading = await EnsureConfiguredEditorAsync(
                StarterKitDataTypeCatalog.HeadingEditorKey,
                StarterKitDataTypeCatalog.HeadingEditorName,
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.HeadingEditor,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object> { ["elements"] = "h1,h2,h3,h4,h5,h6,p", ["defaultElement"] = "h2" },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType mediaSource = await EnsureConfiguredEditorAsync(
                StarterKitDataTypeCatalog.MediaSourceKey,
                StarterKitDataTypeCatalog.MediaSourceName,
                Constants.PropertyEditors.Aliases.PlainJson,
                PropertyEditorCatalog.MediaSource,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType background = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.BackgroundEditorKey,
                StarterKitDataTypeCatalog.BackgroundEditorName,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType buttonStyle = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.ButtonStylePickerKey,
                StarterKitDataTypeCatalog.ButtonStylePickerName,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType sectionStyle = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.SectionStyleKey,
                StarterKitDataTypeCatalog.SectionStyleName,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType spacing = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.SpacingPickerKey,
                StarterKitDataTypeCatalog.SpacingPickerName,
                SchemaFolderCatalog.DtLayoutResponsiveKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType layout = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.LayoutPickerKey,
                StarterKitDataTypeCatalog.LayoutPickerName,
                SchemaFolderCatalog.DtLayoutResponsiveKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);


        IDataType responsive = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.ResponsiveSettingsKey,
                StarterKitDataTypeCatalog.ResponsiveSettingsName,
                SchemaFolderCatalog.DtLayoutResponsiveKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType tracking = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.TrackingSettingsKey,
                StarterKitDataTypeCatalog.TrackingSettingsName,
                SchemaFolderCatalog.DtSeoTrackingKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType themeSelector = await EnsureUmbFyJsonAsync(
                StarterKitDataTypeCatalog.ThemeSelectorKey,
                StarterKitDataTypeCatalog.ThemeSelectorName,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        diagnostics.Add("datatype-catalog:" + StarterKitDataTypeCatalog.AllNamedKeys.Count);

        return new StarterKitDataTypeSet
        {
            TextBox = textBox,
            TextArea = textArea,
            Description = description,
            RichText = richText,
            HeadingLevel = headingLevel,
            Heading = heading,
            MediaSource = mediaSource,
            HeroHeight = heroHeight,
            ButtonSize = buttonSize,
            ButtonShape = buttonShape,
            IconPosition = iconPosition,
            ContainerWidth = containerWidth,
            SingleImage = singleImage,
            MultipleImages = multipleImages,
            LogoMedia = logoMedia,
            SingleLink = singleLink,
            NavigationLinks = navigationLinks,
            TrueFalse = trueFalse,
            Integer = integer,
            Decimal = decimalDt,
            RelatedContent = relatedContent,
            Typography = typography,
            Background = background,
            ButtonStyle = buttonStyle,
            SectionStyle = sectionStyle,
            Spacing = spacing,
            Layout = layout,
            Responsive = responsive,
            Tracking = tracking,
            ThemeSelector = themeSelector,
        };
    }

    public async Task<IDataType> EnsureBlockListAsync(
        Guid key,
        string name,
        Guid contentElementTypeKey,
        Guid folderKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default,
        string? blockLabel = null,
        int maxBlocks = 50)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDataType? existing = await _dataTypes.GetAsync(key).ConfigureAwait(false);
        if (existing is not null)
        {
            if (string.IsNullOrWhiteSpace(existing.EditorUiAlias))
            {
                existing.EditorUiAlias = StarterKitDataTypeCatalog.BlockListUiAlias;
                Attempt<IDataType, DataTypeOperationStatus> repaired =
                    await UpdateLockedAsync(existing, Constants.Security.SuperUserKey).ConfigureAwait(false);
                if (repaired.Success && repaired.Result is not null)
                {
                    created.Add("datatype-ui:" + name);
                    return repaired.Result;
                }
            }

            if (blockLabel is not null && !HasBlockLabel(existing, blockLabel))
            {
                return await WithBlockLabelAsync(existing, blockLabel, created, cancellationToken).ConfigureAwait(false);
            }

            skipped.Add("datatype:" + name);
            return existing;
        }

        var configuration = new BlockListConfiguration
        {
            Blocks =
            [
                new BlockListConfiguration.BlockConfiguration
                {
                    ContentElementTypeKey = contentElementTypeKey,
                },
            ],
            ValidationLimit = new BlockListConfiguration.NumberRange { Min = 0, Max = maxBlocks },
        };

        IDataType dataType = await CreateDataTypeAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.BlockList,
                StarterKitDataTypeCatalog.BlockListUiAlias,
                folderKey,
                configuration,
                ValueStorageType.Ntext,
                created,
                cancellationToken)
            .ConfigureAwait(false);
        return blockLabel is null
            ? dataType
            : await WithBlockLabelAsync(dataType, blockLabel, created, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IDataType> EnsureBlockListAsync(
        Guid key,
        string name,
        IReadOnlyList<(Guid Content, Guid? Settings)> blocks,
        Guid folderKey,
        int maxBlocks,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await _dataTypes.GetAsync(key).ConfigureAwait(false) is { } existing)
        {
            skipped.Add("datatype:" + name);
            return existing;
        }

        var configuration = new BlockListConfiguration
        {
            Blocks =
            [
                .. blocks.Select(b => new BlockListConfiguration.BlockConfiguration
                {
                    ContentElementTypeKey = b.Content,
                    SettingsElementTypeKey = b.Settings,
                }),
            ],
            ValidationLimit = new BlockListConfiguration.NumberRange { Min = 0, Max = maxBlocks },
        };

        return await CreateDataTypeAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.BlockList,
                StarterKitDataTypeCatalog.BlockListUiAlias,
                folderKey,
                configuration,
                ValueStorageType.Ntext,
                created,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task EnsureBlockListLabelAsync(Guid key, string label, List<string> created, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await _dataTypes.GetAsync(key).ConfigureAwait(false) is { } dataType && BlockNodes(dataType).Count > 0 && !HasBlockLabel(dataType, label))
        {
            await WithBlockLabelAsync(dataType, label, created, cancellationToken).ConfigureAwait(false);
        }
    }

    // The block label (what each entry shows in the list) is not part of Umbraco 17's typed
    // BlockListConfiguration, so it is written into the stored JSON configuration.
    private static JsonArray BlockNodes(IDataType dataType) =>
        dataType.ConfigurationData.TryGetValue("blocks", out object? blocks) && blocks is not null &&
        JsonSerializer.SerializeToNode(blocks) is JsonArray array
            ? array
            : [];

    public async Task EnsureBlockListThumbnailsAsync(Guid key, List<string> created, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyDictionary<Guid, string> thumbnails = BlockListThumbnails.For(key);
        if (thumbnails.Count == 0 || await _dataTypes.GetAsync(key).ConfigureAwait(false) is not { } dataType)
        {
            return;
        }

        JsonArray blocks = BlockNodes(dataType);
        if (!BlockListThumbnails.Apply(blocks, thumbnails))
        {
            return;
        }

        Dictionary<string, object> configuration = new(dataType.ConfigurationData) { ["blocks"] = blocks };
        await ReplaceConfigurationAsync(dataType, configuration, created, cancellationToken).ConfigureAwait(false);
        created.Add("block-thumbnails:" + dataType.Name);
    }

    private static bool HasBlockLabel(IDataType dataType, string label) =>
        BlockNodes(dataType).OfType<JsonObject>().All(b => (string?)b["label"] == label);

    private async Task<IDataType> WithBlockLabelAsync(IDataType dataType, string label, List<string> created, CancellationToken cancellationToken)
    {
        JsonArray blocks = BlockNodes(dataType);
        foreach (JsonObject block in blocks.OfType<JsonObject>())
        {
            block["label"] = label;
        }

        Dictionary<string, object> configuration = new(dataType.ConfigurationData) { ["blocks"] = blocks };
        return await ReplaceConfigurationAsync(dataType, configuration, created, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IDataType> EnsureBlockGridAsync(
        Guid folderKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid key = ComponentSchemaAliases.DemoBlockGridDataTypeKey;
        string name = ComponentSchemaAliases.DemoBlockGridDataType;

        IDataType? existing = await _dataTypes.GetAsync(key).ConfigureAwait(false);
        if (existing is not null)
        {
            if (string.IsNullOrWhiteSpace(existing.EditorUiAlias))
            {
                existing.EditorUiAlias = StarterKitDataTypeCatalog.BlockGridUiAlias;
                Attempt<IDataType, DataTypeOperationStatus> repaired =
                    await UpdateLockedAsync(existing, Constants.Security.SuperUserKey).ConfigureAwait(false);
                if (repaired.Success && repaired.Result is not null)
                {
                    created.Add("datatype-ui:" + name);
                    return repaired.Result;
                }
            }

            skipped.Add("datatype:" + name);
            return existing;
        }

        var configuration = new BlockGridConfiguration
        {
            GridColumns = 12,
            Blocks = Array.Empty<BlockGridConfiguration.BlockGridBlockConfiguration>(),
        };

        return await CreateDataTypeAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.BlockGrid,
                StarterKitDataTypeCatalog.BlockGridUiAlias,
                folderKey,
                configuration,
                ValueStorageType.Ntext,
                created,
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// 0.105: gives the package Rich Text its toolbar, status bar and editor extensions while it has no toolbar
    /// (every install before 0.105, and a fresh one). A toolbar a site has set up itself is never changed.
    /// </summary>
    internal async Task<IDataType> EnsureRichTextToolbarAsync(IDataType dataType, List<string> created, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!NeedsRichTextToolbar(dataType.ConfigurationData))
        {
            return dataType;
        }

        dataType.ConfigurationData = WithRichTextToolbar(dataType.ConfigurationData);
        Attempt<IDataType, DataTypeOperationStatus> update =
            await UpdateLockedAsync(dataType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (update.Success && update.Result is not null)
        {
            created.Add("datatype-config:" + dataType.Name);
            return update.Result;
        }

        _logger.LogWarning("Could not set the toolbar on {DataType}: {Status}", dataType.Name, update.Status);
        return dataType;
    }

    /// <summary>True when the configuration has no toolbar button at all.</summary>
    internal static bool NeedsRichTextToolbar(IDictionary<string, object> configuration)
    {
        if (!configuration.TryGetValue("toolbar", out object? toolbar) || toolbar is null)
        {
            return true;
        }

        string json = toolbar as string ?? JsonSerializer.Serialize(toolbar);
        return !json.Contains("Umb.Tiptap.Toolbar.", StringComparison.Ordinal);
    }

    /// <summary>The configuration with the package toolbar, status bar and extensions; other settings are kept.</summary>
    internal static Dictionary<string, object> WithRichTextToolbar(IDictionary<string, object> configuration)
    {
        Dictionary<string, object> result = new(configuration)
        {
            ["toolbar"] = StarterKitDataTypeCatalog.RichTextToolbar,
            ["statusbar"] = StarterKitDataTypeCatalog.RichTextStatusbar,
            ["extensions"] = StarterKitDataTypeCatalog.RichTextExtensions,
        };
        result.TryAdd("overlaySize", "medium");
        result.TryAdd("maxImageSize", 800);
        return result;
    }

    private async Task<IDataType> EnsureDropdownAsync(
        Guid key,
        string name,
        Guid folderKey,
        IReadOnlyList<string> items,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        var configuration = new DropDownFlexibleConfiguration
        {
            Multiple = false,
            Items = items.ToList(),
        };

        return await EnsureConfiguredAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.DropDownListFlexible,
                StarterKitDataTypeCatalog.DropdownUiAlias,
                folderKey,
                configuration,
                ValueStorageType.Nvarchar,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<IDataType> EnsureMediaPickerAsync(
        Guid key,
        string name,
        bool multiple,
        int max,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        var configuration = new MediaPicker3Configuration
        {
            Multiple = multiple,
            ValidationLimit = new MediaPicker3Configuration.NumberRange { Min = 0, Max = max },
        };

        return await EnsureConfiguredAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.MediaPicker3,
                StarterKitDataTypeCatalog.MediaPickerUiAlias,
                SchemaFolderCatalog.DtMediaKey,
                configuration,
                ValueStorageType.Ntext,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<IDataType> EnsureMultiUrlAsync(
        Guid key,
        string name,
        int max,
        Guid folderKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        var configuration = new MultiUrlPickerConfiguration
        {
            MinNumber = 0,
            MaxNumber = max,
        };

        return await EnsureConfiguredAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.MultiUrlPicker,
                StarterKitDataTypeCatalog.MultiUrlPickerUiAlias,
                folderKey,
                configuration,
                ValueStorageType.Ntext,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<IDataType> EnsureUmbFyJsonAsync(
        Guid key,
        string name,
        Guid folderKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        if (!StarterKitDataTypeCatalog.UmbFyEditorUiByDataTypeName.TryGetValue(name, out string? uiAlias))
        {
            throw new InvalidOperationException("Missing UMBFY editor UI alias for " + name);
        }

        return await EnsureConfiguredAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.PlainJson,
                uiAlias,
                folderKey,
                configuration: null,
                ValueStorageType.Ntext,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<IDataType> EnsureConfiguredAsync(
        Guid key,
        string name,
        string editorAlias,
        string editorUiAlias,
        Guid folderKey,
        object? configuration,
        ValueStorageType storageType,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDataType? existing = await _dataTypes.GetAsync(key).ConfigureAwait(false);
        if (existing is not null)
        {
            bool repaired = false;
            if (string.IsNullOrWhiteSpace(existing.EditorUiAlias) ||
                !string.Equals(existing.EditorUiAlias, editorUiAlias, StringComparison.Ordinal))
            {
                existing.EditorUiAlias = editorUiAlias;
                repaired = true;
            }

            if (repaired)
            {
                Attempt<IDataType, DataTypeOperationStatus> update =
                    await UpdateLockedAsync(existing, Constants.Security.SuperUserKey).ConfigureAwait(false);
                if (update.Success && update.Result is not null)
                {
                    created.Add("datatype-ui:" + name);
                    return update.Result;
                }

                _logger.LogWarning("Could not repair EditorUiAlias on {DataType}: {Status}", name, update.Status);
            }

            skipped.Add("datatype:" + name);
            return existing;
        }

        return await CreateDataTypeAsync(
                key,
                name,
                editorAlias,
                editorUiAlias,
                folderKey,
                configuration,
                storageType,
                created,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<IDataType> CreateDataTypeAsync(
        Guid key,
        string name,
        string editorAlias,
        string editorUiAlias,
        Guid folderKey,
        object? configuration,
        ValueStorageType storageType,
        List<string> created,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_propertyEditors.TryGet(editorAlias, out IDataEditor? editor) || editor is null)
        {
            // Fall back to an already-installed datatype of the same editor when the collection
            // has not yet surfaced the editor (rare on early boot).
            IDataType? template = (await _dataTypes.GetByEditorAliasAsync(editorAlias).ConfigureAwait(false))
                .FirstOrDefault();
            editor = template?.Editor;
            if (editor is null)
            {
                throw new InvalidOperationException($"Property editor '{editorAlias}' is unavailable.");
            }
        }

        int parentId = await _folders.ResolveDataTypeFolderIdAsync(folderKey, cancellationToken)
            .ConfigureAwait(false);

        IDictionary<string, object> configurationData = configuration is null
            ? new Dictionary<string, object>()
            : editor.GetConfigurationEditor().FromConfigurationObject(configuration, _serializer);

        var dataType = new DataType(editor, _serializer, parentId)
        {
            Key = key,
            Name = name,
            DatabaseType = storageType,
            ConfigurationData = configurationData,
            EditorUiAlias = editorUiAlias,
        };

        Attempt<IDataType, DataTypeOperationStatus> attempt =
            await CreateLockedAsync(dataType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!attempt.Success || attempt.Result is null)
        {
            throw new InvalidOperationException($"Failed to create data type '{name}': {attempt.Status}");
        }

        created.Add("datatype:" + name);
        return attempt.Result;
    }

    private async Task<IDataType> RequireBuiltinAsync(string editorAlias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDataType? existing = (await _dataTypes.GetByEditorAliasAsync(editorAlias).ConfigureAwait(false))
            .FirstOrDefault();
        if (existing is null)
        {
            throw new InvalidOperationException($"Required built-in data editor '{editorAlias}' is unavailable.");
        }

        return existing;
    }

    /// <summary>
    /// Resolves the property editor UI for a value editor. For Rich Text we always prefer TipTap
    /// (<paramref name="preferredUiAlias"/>) — copying the first site RichText UI often inherited
    /// TinyMCE on upgraded installs, so component Body fields never showed TipTap.
    /// </summary>
    private async Task<string> ResolveEditorUiAliasAsync(
        string editorAlias,
        string preferredUiAlias,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDataType[] existing = (await _dataTypes.GetByEditorAliasAsync(editorAlias).ConfigureAwait(false)).ToArray();
        if (existing.Any(t => string.Equals(t.EditorUiAlias, preferredUiAlias, StringComparison.Ordinal)))
        {
            return preferredUiAlias;
        }

        // Prefer the package choice (TipTap). Do not inherit TinyMCE / other host RichText UIs.
        if (!string.IsNullOrWhiteSpace(preferredUiAlias))
        {
            return preferredUiAlias;
        }

        IDataType? template = existing.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.EditorUiAlias));
        return template?.EditorUiAlias ?? preferredUiAlias;
    }
}
