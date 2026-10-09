using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Idempotent, non-destructive provisioning of SK-05/SK-06 Element Types and demo Block Grid schema.
/// </summary>
public interface IStarterKitComponentSchemaInstaller
{
    Task<ComponentSchemaInstallationResult> EnsureInstalledAsync(CancellationToken cancellationToken = default);
}

public sealed record ComponentSchemaInstallationResult(
    bool Success,
    string Version,
    IReadOnlyList<string> Created,
    IReadOnlyList<string> Skipped,
    IReadOnlyList<string> Diagnostics);

public sealed class StarterKitComponentSchemaInstaller : IStarterKitComponentSchemaInstaller
{
    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly PropertyEditorCollection _propertyEditors;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly IConfigurationEditorJsonSerializer _serializer;
    private readonly ILogger<StarterKitComponentSchemaInstaller> _logger;

    public StarterKitComponentSchemaInstaller(
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        PropertyEditorCollection propertyEditors,
        IShortStringHelper shortStringHelper,
        IConfigurationEditorJsonSerializer serializer,
        ILogger<StarterKitComponentSchemaInstaller> logger)
    {
        _contentTypes = contentTypes;
        _dataTypes = dataTypes;
        _propertyEditors = propertyEditors;
        _shortStringHelper = shortStringHelper;
        _serializer = serializer;
        _logger = logger;
    }

    public async Task<ComponentSchemaInstallationResult> EnsureInstalledAsync(
        CancellationToken cancellationToken = default)
    {
        List<string> created = [];
        List<string> skipped = [];
        List<string> diagnostics = [];

        try
        {
            IDataType textBox = await RequireEditorDataTypeAsync(
                    Constants.PropertyEditors.Aliases.TextBox,
                    cancellationToken)
                .ConfigureAwait(false);
            IDataType textArea = await RequireEditorDataTypeAsync(
                    Constants.PropertyEditors.Aliases.TextArea,
                    cancellationToken)
                .ConfigureAwait(false);

            IContentType contentElement = await EnsureElementAsync(
                    ComponentSchemaAliases.TextSectionContentKey,
                    ComponentSchemaAliases.TextSectionContent,
                    "UMBFY Text Section",
                    "Text section content element.",
                    "icon-article",
                    [
                        ("heading", "Heading", textBox, 0),
                        ("introduction", "Introduction", textBox, 1),
                        ("body", "Body", textArea, 2),
                        ("buttonsJson", "Buttons JSON", textArea, 3),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IContentType settingsElement = await EnsureElementAsync(
                    ComponentSchemaAliases.TextSectionSettingsKey,
                    ComponentSchemaAliases.TextSectionSettings,
                    "UMBFY Text Section Settings",
                    "Text section appearance settings.",
                    "icon-settings",
                    [
                        ("variant", "Variant", textBox, 0),
                        ("backgroundToken", "Background Token", textBox, 1),
                        ("textToken", "Text Token", textBox, 2),
                        ("alignment", "Alignment", textBox, 3),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            _ = await EnsureElementAsync(
                    ComponentSchemaAliases.ButtonElementKey,
                    ComponentSchemaAliases.Button,
                    "UMBFY Button",
                    "Reusable button element for button groups.",
                    "icon-link",
                    [
                        ("label", "Label", textBox, 0),
                        ("url", "URL", textBox, 1),
                        ("styleVariant", "Style", textBox, 2),
                        ("size", "Size", textBox, 3),
                        ("shape", "Shape", textBox, 4),
                        ("colorToken", "Color Token", textBox, 5),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IContentType heroContent = await EnsureElementAsync(
                    ComponentSchemaAliases.HeroContentKey,
                    ComponentSchemaAliases.HeroContent,
                    "UMBFY Hero",
                    "Hero section content.",
                    "icon-picture",
                    [
                        ("eyebrow", "Eyebrow", textBox, 0),
                        ("heading", "Heading", textBox, 1),
                        ("description", "Description", textArea, 2),
                        ("supportingText", "Supporting Text", textBox, 3),
                        ("mediaUrl", "Media URL", textBox, 4),
                        ("mediaAlt", "Media Alt", textBox, 5),
                        ("buttonsJson", "Buttons JSON", textArea, 6),
                        ("headingLevel", "Heading Level", textBox, 7),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IContentType heroSettings = await EnsureElementAsync(
                    ComponentSchemaAliases.HeroSettingsKey,
                    ComponentSchemaAliases.HeroSettings,
                    "UMBFY Hero Settings",
                    "Hero appearance settings.",
                    "icon-settings",
                    [
                        ("variant", "Variant", textBox, 0),
                        ("backgroundToken", "Background Token", textBox, 1),
                        ("textToken", "Text Token", textBox, 2),
                        ("alignment", "Alignment", textBox, 3),
                        ("overlay", "Overlay", textBox, 4),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            _ = await EnsureElementAsync(
                    ComponentSchemaAliases.HeaderSettingsKey,
                    ComponentSchemaAliases.HeaderSettings,
                    "UMBFY Header Settings",
                    "Site header settings element.",
                    "icon-navigation",
                    [
                        ("variant", "Variant", textBox, 0),
                        ("sticky", "Sticky", textBox, 1),
                        ("showCta", "Show CTA", textBox, 2),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            _ = await EnsureElementAsync(
                    ComponentSchemaAliases.FooterSettingsKey,
                    ComponentSchemaAliases.FooterSettings,
                    "UMBFY Footer Settings",
                    "Site footer settings element.",
                    "icon-footer",
                    [
                        ("variant", "Variant", textBox, 0),
                        ("copyright", "Copyright", textBox, 1),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            _ = await EnsureElementAsync(
                    ComponentSchemaAliases.ColumnsSettingsKey,
                    ComponentSchemaAliases.ColumnsSettings,
                    "UMBFY Columns Settings",
                    "Column layout settings.",
                    "icon-thumbnail-list",
                    [
                        ("layout", "Layout", textBox, 0),
                        ("gap", "Gap", textBox, 1),
                        ("mobileStackOrder", "Mobile Stack Order", textBox, 2),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            _ = await EnsureElementAsync(
                    ComponentSchemaAliases.SocialLinkKey,
                    ComponentSchemaAliases.SocialLink,
                    "UMBFY Social Link",
                    "Social link item.",
                    "icon-chat",
                    [
                        ("platformId", "Platform", textBox, 0),
                        ("url", "URL", textBox, 1),
                        ("label", "Label", textBox, 2),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            _ = await EnsureElementAsync(
                    ComponentSchemaAliases.SiteSettingsKey,
                    ComponentSchemaAliases.SiteSettings,
                    "UMBFY Site Settings",
                    "Minimal site-scoped settings for Header/Footer (SK-06).",
                    "icon-settings-alt",
                    [
                        ("siteName", "Site Name", textBox, 0),
                        ("brandText", "Brand Text", textBox, 1),
                        ("copyright", "Copyright", textBox, 2),
                        ("themeId", "Theme Id", textBox, 3),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType blockGrid = await EnsureBlockGridDataTypeAsync(
                    contentElement.Key,
                    settingsElement.Key,
                    heroContent.Key,
                    heroSettings.Key,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            await EnsureDemoDocumentTypeAsync(
                    blockGrid,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            await EnsureSk06DemoDocumentTypeAsync(
                    blockGrid,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            diagnostics.Add("schema-version:" + ComponentSchemaAliases.SchemaInstallerVersion);
            return new ComponentSchemaInstallationResult(
                true,
                ComponentSchemaAliases.SchemaInstallerVersion,
                created,
                skipped,
                diagnostics);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SK-06 schema installation failed");
            diagnostics.Add(
                "error=" + ex.GetType().FullName +
                "; message=" + Truncate(ex.Message, 240) +
                "; created=" + created.Count +
                "; skipped=" + skipped.Count);
            return new ComponentSchemaInstallationResult(
                false,
                ComponentSchemaAliases.SchemaInstallerVersion,
                created,
                skipped,
                diagnostics);
        }
    }

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "(none)";
        }

        return value.Length <= max ? value : value[..max];
    }

    private async Task<IDataType> RequireEditorDataTypeAsync(string editorAlias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDataType? existing = (await _dataTypes.GetByEditorAliasAsync(editorAlias).ConfigureAwait(false))
            .FirstOrDefault();
        if (existing is null)
        {
            throw new InvalidOperationException($"Required data editor '{editorAlias}' is unavailable.");
        }

        return existing;
    }

    private async Task<IContentType> EnsureElementAsync(
        Guid key,
        string alias,
        string name,
        string description,
        string icon,
        (string Alias, string Name, IDataType DataType, int Sort)[] properties,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType? byKey = _contentTypes.Get(key);
        IContentType? byAlias = _contentTypes.Get(alias);
        if (byKey is not null)
        {
            skipped.Add(alias);
            return byKey;
        }

        if (byAlias is not null)
        {
            // Collision: existing customized type with same alias — do not overwrite.
            skipped.Add(alias + ":alias-collision-preserved");
            return byAlias;
        }

        var element = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Key = key,
            Alias = alias,
            Name = name,
            Description = description,
            Icon = icon,
            IsElement = true,
            AllowedAsRoot = false,
        };

        foreach ((string propAlias, string propName, IDataType dataType, int sort) in properties)
        {
            var property = new PropertyType(_shortStringHelper, dataType, propAlias)
            {
                Name = propName,
                Mandatory = false,
                SortOrder = sort,
            };
            element.AddPropertyType(property, "content", "Content");
        }

        Attempt<ContentTypeOperationStatus> result =
            await _contentTypes.CreateAsync(element, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException($"Failed to create element '{alias}': {result.Result}");
        }

        created.Add(alias);
        return _contentTypes.Get(key)
            ?? throw new InvalidOperationException($"Element '{alias}' created but could not be reloaded.");
    }

    private async Task<IDataType> EnsureBlockGridDataTypeAsync(
        Guid contentElementKey,
        Guid settingsElementKey,
        Guid heroContentKey,
        Guid heroSettingsKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDataType? existing = await _dataTypes.GetAsync(ComponentSchemaAliases.DemoBlockGridDataTypeKey)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            IDataType repaired = await EnsureBlockGridEditorUiAliasAsync(existing, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            return repaired;
        }

        IDataType? template = (await _dataTypes
                .GetByEditorAliasAsync(Constants.PropertyEditors.Aliases.BlockGrid)
                .ConfigureAwait(false))
            .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.EditorUiAlias));
        template ??= (await _dataTypes
                .GetByEditorAliasAsync(Constants.PropertyEditors.Aliases.BlockGrid)
                .ConfigureAwait(false))
            .FirstOrDefault();
        IDataEditor? editor = template?.Editor;
        if (editor is null &&
            !_propertyEditors.TryGet(Constants.PropertyEditors.Aliases.BlockGrid, out editor))
        {
            throw new InvalidOperationException("Block Grid data editor is unavailable.");
        }

        var configuration = new BlockGridConfiguration
        {
            GridColumns = 12,
            Blocks =
            [
                new BlockGridConfiguration.BlockGridBlockConfiguration
                {
                    ContentElementTypeKey = contentElementKey,
                    SettingsElementTypeKey = settingsElementKey,
                    AllowAtRoot = true,
                    AllowInAreas = false,
                    Areas = Array.Empty<BlockGridConfiguration.BlockGridAreaConfiguration>(),
                },
                new BlockGridConfiguration.BlockGridBlockConfiguration
                {
                    ContentElementTypeKey = heroContentKey,
                    SettingsElementTypeKey = heroSettingsKey,
                    AllowAtRoot = true,
                    AllowInAreas = false,
                    Areas = Array.Empty<BlockGridConfiguration.BlockGridAreaConfiguration>(),
                },
            ],
        };

        IDictionary<string, object> configurationData = editor
            .GetConfigurationEditor()
            .FromConfigurationObject(configuration, _serializer);

        string editorUiAlias = !string.IsNullOrWhiteSpace(template?.EditorUiAlias)
            ? template!.EditorUiAlias!
            : ComponentSchemaAliases.BlockGridPropertyEditorUiAlias;

        var dataType = new DataType(editor, _serializer, Constants.System.Root)
        {
            Key = ComponentSchemaAliases.DemoBlockGridDataTypeKey,
            Name = ComponentSchemaAliases.DemoBlockGridDataType,
            DatabaseType = template?.DatabaseType ?? ValueStorageType.Ntext,
            ConfigurationData = configurationData,
            EditorUiAlias = editorUiAlias,
        };

        Attempt<IDataType, DataTypeOperationStatus> createdAttempt =
            await _dataTypes.CreateAsync(dataType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!createdAttempt.Success || createdAttempt.Result is null)
        {
            throw new InvalidOperationException($"Block Grid data type create failed: {createdAttempt.Status}");
        }

        created.Add("datatype:" + ComponentSchemaAliases.DemoBlockGridDataType);
        return createdAttempt.Result;
    }

    /// <summary>
    /// Repairs package-owned Block Grid data types missing <see cref="IDataType.EditorUiAlias"/>
    /// (SK-05/0.6.x created editor alias only; backoffice requires UI alias).
    /// </summary>
    private async Task<IDataType> EnsureBlockGridEditorUiAliasAsync(
        IDataType existing,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.IsNullOrWhiteSpace(existing.EditorUiAlias))
        {
            skipped.Add("datatype:" + ComponentSchemaAliases.DemoBlockGridDataType);
            return existing;
        }

        existing.EditorUiAlias = ComponentSchemaAliases.BlockGridPropertyEditorUiAlias;
        Attempt<IDataType, DataTypeOperationStatus> updated =
            await _dataTypes.UpdateAsync(existing, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!updated.Success || updated.Result is null)
        {
            _logger.LogWarning(
                "Could not repair Block Grid EditorUiAlias on {DataType}: {Status}",
                ComponentSchemaAliases.DemoBlockGridDataType,
                updated.Status);
            skipped.Add("datatype:" + ComponentSchemaAliases.DemoBlockGridDataType);
            return existing;
        }

        created.Add("datatype-ui:" + ComponentSchemaAliases.DemoBlockGridDataType);
        return updated.Result;
    }

    private async Task EnsureDemoDocumentTypeAsync(
        IDataType blockGrid,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string alias = ComponentSchemaAliases.DemoDocumentType;
        if (_contentTypes.Get(ComponentSchemaAliases.DemoDocumentTypeKey) is not null ||
            _contentTypes.Get(alias) is not null)
        {
            skipped.Add(alias);
            return;
        }

        var documentType = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Key = ComponentSchemaAliases.DemoDocumentTypeKey,
            Alias = alias,
            Name = "UMBFY SK-05 Demo Page",
            Description = "Disposable demo page for Starter Kit component framework validation.",
            Icon = "icon-document",
            IsElement = false,
            AllowedAsRoot = true,
        };

        var blocks = new PropertyType(_shortStringHelper, blockGrid, ComponentSchemaAliases.DemoBlockGridProperty)
        {
            Name = "Blocks",
            Mandatory = false,
            SortOrder = 0,
        };
        documentType.AddPropertyType(blocks, "content", "Content");

        Attempt<ContentTypeOperationStatus> result =
            await _contentTypes.CreateAsync(documentType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException($"Demo document type create failed: {result.Result}");
        }

        created.Add(alias);
    }

    private async Task EnsureSk06DemoDocumentTypeAsync(
        IDataType blockGrid,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string alias = ComponentSchemaAliases.DemoSk06DocumentType;
        if (_contentTypes.Get(ComponentSchemaAliases.DemoSk06DocumentTypeKey) is not null ||
            _contentTypes.Get(alias) is not null)
        {
            skipped.Add(alias);
            return;
        }

        var documentType = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Key = ComponentSchemaAliases.DemoSk06DocumentTypeKey,
            Alias = alias,
            Name = "UMBFY SK-06 Foundation Demo Page",
            Description = "Disposable demo page for Header/Hero/Footer foundation validation.",
            Icon = "icon-document",
            IsElement = false,
            AllowedAsRoot = true,
        };

        var blocks = new PropertyType(_shortStringHelper, blockGrid, ComponentSchemaAliases.DemoBlockGridProperty)
        {
            Name = "Blocks",
            Mandatory = false,
            SortOrder = 0,
        };
        documentType.AddPropertyType(blocks, "content", "Content");

        Attempt<ContentTypeOperationStatus> result =
            await _contentTypes.CreateAsync(documentType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException($"SK-06 demo document type create failed: {result.Result}");
        }

        created.Add(alias);
    }
}
