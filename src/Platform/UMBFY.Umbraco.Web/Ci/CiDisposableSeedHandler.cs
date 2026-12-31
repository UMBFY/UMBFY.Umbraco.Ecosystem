using System.Reflection;
using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Microsoft.AspNetCore.Identity;
using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.SiteTransfer;
using UMBFY.Umbraco.Hub;
using UMBFY.Umbraco.MediaOrder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;

namespace UMBFY.Umbraco.Web;

/// <summary>
/// Seeds one home page and one article into a fresh disposable database.
/// This runs inside the validation host project references. It does not prove a clean NuGet install.
/// </summary>
public sealed partial class CiDisposableSeedHandler
{
    public static readonly Guid DataTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000001");
    public static readonly Guid TemplateKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000002");
    public static readonly Guid DocumentTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000003");
    public static readonly Guid HomeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000010");
    public static readonly Guid ArticleKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000011");
    private static readonly Guid VariantTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000004");
    private static readonly Guid BlockElementTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000031");
    private static readonly Guid BlockPageTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000032");
    private static readonly Guid BlockPageKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000033");
    private static readonly Guid BlockListTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000034");
    private static readonly Guid BlockGridTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000035");
    private const string BlockPageAlias = "ciBlockPage";
    private static readonly Guid VariantPageKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000012");
    private static readonly Guid EditorGroupKey = Guid.Parse("44dc260e-b4d4-4dd9-9081-eec5598f1641");
    private static readonly Guid EnglishEditorGroupKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000021");
    private static readonly Guid ArabicEditorGroupKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000022");
    private const string VariantTypeAlias = "ciVariantPage";
    private sealed record CollaborationVariantFixture(Guid Key, string EnglishCulture, string ArabicCulture, Guid EnglishGroup, Guid ArabicGroup);

    public const string DocumentTypeAlias = "ciPage";
    public const string TemplateAlias = "ciPage";
    public const string HomeName = "UMBFY CI Home";
    public const string ArticleName = "CI Article";
    public const string HomeSummary = "Synthetic home for CI.";
    public const string ArticleSummary = "Synthetic article for CI.";
    public const string HomePath = "/";
    public const string ArticlePath = "/ci-article/";

    private const string DataTypeName = "UMBFY CI Text";

    private readonly IRuntimeState _runtime;
    private readonly IUmbracoVersion _umbracoVersion;
    private readonly ValidationHostMarker _host;
    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly DataEditorCollection _editors;
    private readonly ITemplateService _templates;
    private readonly IContentService _content;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly IConfigurationEditorJsonSerializer _serializer;
    private readonly ICoreScopeProvider _scopes;
    private readonly IUserService _users;
    private readonly IBackOfficeUserManager _backOfficeUsers;
    private readonly ILanguageService _languages;
    private readonly IUserGroupService _userGroups;
#if UMBFY_INQIVO_PREVIEW
    private readonly IStarterKitComponentSchemaInstaller? _starterKitSchema;
#endif

    public CiDisposableSeedHandler(
        IRuntimeState runtime,
        IUmbracoVersion umbracoVersion,
        ValidationHostMarker host,
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        DataEditorCollection editors,
        ITemplateService templates,
        IContentService content,
        IShortStringHelper shortStringHelper,
        IConfigurationEditorJsonSerializer serializer,
        ICoreScopeProvider scopes,
        IUserService users,
        IBackOfficeUserManager backOfficeUsers, ILanguageService languages, IUserGroupService userGroups,
        IStarterKitComponentSchemaInstaller? starterKitSchema = null)
    {
        _runtime = runtime;
        _umbracoVersion = umbracoVersion;
        _host = host;
        _contentTypes = contentTypes;
        _dataTypes = dataTypes;
        _editors = editors;
        _templates = templates;
        _content = content;
        _shortStringHelper = shortStringHelper;
        _serializer = serializer;
        _scopes = scopes;
        _users = users;
        _backOfficeUsers = backOfficeUsers;
        _languages = languages;
        _userGroups = userGroups;
#if UMBFY_INQIVO_PREVIEW
        _starterKitSchema = starterKitSchema;
#else
        _ = starterKitSchema;
#endif
    }

    /// <summary>
    /// Packages create their tables while this runs. Umbraco reads before it writes here, and SQLite never lets a
    /// transaction that has read become the writer once somebody else has written: Umbraco then retries for minutes.
    /// So the lock comes first. Each item commits on its own.
    /// </summary>
    private async Task<T> LockedAsync<T>(Func<Task<T>> create)
    {
        using ICoreScope scope = _scopes.CreateCoreScope();
        scope.EagerWriteLock(Constants.Locks.KeyValues);
        T result = await create().ConfigureAwait(false);
        scope.Complete();
        return result;
    }

    public async Task SeedForHostAsync(CancellationToken cancellationToken)
    {
        if (!CiDisposableConfiguration.IsEnabled)
        {
            return;
        }

        if (_runtime.Level != RuntimeLevel.Run)
        {
            throw new InvalidOperationException($"CI seed is waiting for runtime Run. Current level is {_runtime.Level}.");
        }

        await SeedAsync(cancellationToken).ConfigureAwait(false);
        Console.Out.Flush();
    }

    private async Task SeedAsync(CancellationToken cancellationToken)
    {
        IDataType text = await EnsureTextDataTypeAsync(cancellationToken).ConfigureAwait(false);
        ITemplate template = await EnsureTemplateAsync(cancellationToken).ConfigureAwait(false);
        await EnsureDocumentTypeAsync(text, template, cancellationToken).ConfigureAwait(false);
        IContent home = await EnsurePublishedAsync(HomeKey, HomeName, Constants.System.Root, null, HomeName, HomeSummary, cancellationToken)
            .ConfigureAwait(false);
        await EnsurePublishedAsync(ArticleKey, ArticleName, home.Id, home, ArticleName, ArticleSummary, cancellationToken)
            .ConfigureAwait(false);
        UnpublishStarterRoots();
        // Only the dedicated Collaboration browser validation host gets additional language fixtures.
        CollaborationVariantFixture? variant = string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("UMBFY_CI_COLLABORATION_EDITOR_PASSWORD"))
            ? null : await EnsureCollaborationVariantAsync(text, cancellationToken).ConfigureAwait(false);
        var collaborationEditors = await EnsureCollaborationEditorsAsync(variant, cancellationToken).ConfigureAwait(false);
        Guid? blockPage = variant is null ? null : await EnsureCollaborationBlocksAsync(text, cancellationToken).ConfigureAwait(false);
        var inqivoEditors = new Dictionary<string, object>(StringComparer.Ordinal);
#if UMBFY_INQIVO_PREVIEW
        inqivoEditors = await EnsureInqivoEditorsAsync(cancellationToken).ConfigureAwait(false);
#endif
        await WriteManifestAsync(collaborationEditors, variant, blockPage, inqivoEditors, cancellationToken).ConfigureAwait(false);
        Console.WriteLine("[UMBFY] Disposable CI content is published. Seed manifest written. Credentials are not included.");
    }

    private async Task<IDataType> EnsureTextDataTypeAsync(CancellationToken cancellationToken)
    {
        IDataType? existing = await _dataTypes.GetAsync(DataTypeKey).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        IDataType? template = (await _dataTypes.GetByEditorAliasAsync(Constants.PropertyEditors.Aliases.TextBox).ConfigureAwait(false))
            .FirstOrDefault();
        if (template?.Editor is null)
        {
            throw new InvalidOperationException("TextBox property editor is unavailable.");
        }

        var dataType = new DataType(template.Editor, _serializer, Constants.System.Root)
        {
            Key = DataTypeKey,
            Name = DataTypeName,
            DatabaseType = ValueStorageType.Nvarchar,
            // The editor alias Umbraco.TextBox is not a backoffice UI alias. Without this,
            // the document workspace shows "property editor UI could not be found".
            EditorUiAlias = string.IsNullOrWhiteSpace(template.EditorUiAlias) ||
                string.Equals(template.EditorUiAlias, Constants.PropertyEditors.Aliases.TextBox, StringComparison.Ordinal)
                ? "Umb.PropertyEditorUi.TextBox"
                : template.EditorUiAlias,
        };
        Attempt<IDataType, DataTypeOperationStatus> created =
            await LockedAsync(() => _dataTypes.CreateAsync(dataType, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!created.Success || created.Result is null)
        {
            throw new InvalidOperationException($"CI text data type create failed: {created.Status}");
        }

        return created.Result;
    }

    private async Task<ITemplate> EnsureTemplateAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ITemplate? existing = await _templates.GetAsync(TemplateKey).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        string markup = """
            @inherits Umbraco.Cms.Web.Common.Views.UmbracoViewPage
            @{
                Layout = null;
                var title = Model.Value<string>("title");
                if (string.IsNullOrWhiteSpace(title)) { title = Model.Name; }
                var summary = Model.Value<string>("summary") ?? string.Empty;
            }
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1" />
            <title>@title</title>
            </head>
            <body>
            <main id="ci-page" data-testid="ci-ready">
            <h1 data-testid="ci-title">@title</h1>
            <p data-testid="ci-summary">@summary</p>
            <nav aria-label="CI pages">
            @foreach (var child in Model.Children())
            {
                <a data-testid="ci-nav" href="@child.Url()">@child.Name</a>
            }
            </nav>
            </main>
            </body>
            </html>
            """;

#if UMBFY_INQIVO_PREVIEW
        // Only the disposable Inqivo validation host gets an embeddable fixture. The query selector is test-only.
        if (CiDisposableConfiguration.IsEnabled && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("UMBFY_CI_INQIVO_EDITOR_PASSWORD")))
        {
            markup = markup.Replace("</head>", """
                @if (System.Guid.TryParse(Context.Request.Query["inqivoForm"].ToString(), out _)
                    || System.Guid.TryParseExact(Model.Value<string>("inqivoForm"), "D", out _)
                    || System.Guid.TryParseExact(Model.Value<string>("inqivoFormSecondary"), "D", out _) || Model.HasValue("inqivoBlocks"))
                {
                    <link rel="stylesheet" href="/App_Plugins/UMBFY.Inqivo/public-form.css" />
                    <link rel="stylesheet" href="/App_Plugins/UMBFY.StarterKit/umbfy-site.css" />
                    <style>
                        body { font-family: system-ui, sans-serif; line-height: 1.5; margin: 0; background: #f3f6f7; color: #18333b; }
                        main { box-sizing: border-box; max-width: 50rem; margin: 2.5rem auto; padding: clamp(1rem, 5vw, 2.5rem); background: white; border-radius: .75rem; }
                        main > nav { margin-bottom: 1.5rem; }
                        main > nav a { color: #174c53; }
                        main > h1 { font-size: 1.2rem; margin-top: 0; }
                    </style>
                }
                </head>
                """, StringComparison.Ordinal).Replace("</main>", """
                @if (System.Guid.TryParse(Context.Request.Query["inqivoForm"].ToString(), out var formId))
                {
                    @await Component.InvokeAsync("InqivoForm", new { formId, instance = "ci-contact" })
                }
                @if (System.Guid.TryParseExact(Model.Value<string>("inqivoForm"), "D", out var selectedForm))
                {
                    @await Component.InvokeAsync("InqivoForm", new { formId = selectedForm, instance = "ci-picker-primary" })
                }
                @if (System.Guid.TryParseExact(Model.Value<string>("inqivoFormSecondary"), "D", out var secondaryForm))
                {
                    @await Component.InvokeAsync("InqivoForm", new { formId = secondaryForm, instance = "ci-picker-secondary" })
                }
                @if (Model.HasValue("inqivoBlocks"))
                {
                    @await UMBFY.Umbraco.StarterKit.SiteBuilder.UmbfyHtmlHelperExtensions.UmbfyBlocksAsync(Html, Model, "inqivoBlocks")
                }
                </main>
                """, StringComparison.Ordinal);
        }
#endif

        Attempt<ITemplate, TemplateOperationStatus> created = await LockedAsync(() => _templates.CreateAsync(
                "CI Page",
                TemplateAlias,
                markup,
                Constants.Security.SuperUserKey,
                TemplateKey))
            .ConfigureAwait(false);
        if (!created.Success || created.Result is null)
        {
            throw new InvalidOperationException($"CI template create failed: {created.Status}");
        }

        return created.Result;
    }

    private async Task EnsureDocumentTypeAsync(IDataType text, ITemplate template, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(DocumentTypeKey) is not null)
        {
            return;
        }

        var documentType = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Key = DocumentTypeKey,
            Alias = DocumentTypeAlias,
            Name = "CI Page",
            Description = "Synthetic document type for disposable CI. Not a product schema.",
            Icon = "icon-document",
            AllowedAsRoot = true,
            IsElement = false,
        };
        documentType.AddPropertyType(TextProperty(text, "title", "Title", 0), "content", "Content");
        documentType.AddPropertyType(TextProperty(text, "summary", "Summary", 1), "content", "Content");
#if UMBFY_INQIVO_PREVIEW
        if (CiDisposableConfiguration.IsEnabled && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("UMBFY_CI_INQIVO_EDITOR_PASSWORD")))
        {
            IDataType picker = await EnsureInqivoPickerDataTypeAsync().ConfigureAwait(false);
            documentType.AddPropertyType(TextProperty(picker, "inqivoForm", "Inqivo form", 2), "content", "Content");
            documentType.AddPropertyType(TextProperty(picker, "inqivoFormSecondary", "Second Inqivo form", 3), "content", "Content");
            // Use the actual package-owned grid, never a duplicate test-only element type.
            if (_contentTypes.Get(ComponentSchemaAliases.InqivoFormContentKey) is null ||
                await _dataTypes.GetAsync(ComponentSchemaAliases.DemoBlockGridDataTypeKey).ConfigureAwait(false) is null)
            {
                ComponentSchemaInstallationResult result = await (_starterKitSchema ??
                    throw new InvalidOperationException("CI requires the Starter Kit schema installer."))
                    .EnsureInstalledAsync(cancellationToken).ConfigureAwait(false);
                if (!result.Success) throw new InvalidOperationException("CI Starter Kit schema install failed: " + string.Join("; ", result.Diagnostics));
            }

            IDataType grid = await _dataTypes.GetAsync(ComponentSchemaAliases.DemoBlockGridDataTypeKey).ConfigureAwait(false)
                ?? throw new InvalidOperationException("CI requires the Starter Kit page grid.");
            if (_contentTypes.Get(ComponentSchemaAliases.InqivoFormContentKey) is null)
                throw new InvalidOperationException("CI requires the optional Inqivo Form element.");
            documentType.AddPropertyType(TextProperty(grid, "inqivoBlocks", "Inqivo blocks", 4), "content", "Content");
        }
#endif
        documentType.AllowedTemplates = [template];
        documentType.SetDefaultTemplate(template);
        documentType.AllowedContentTypes =
        [
            new ContentTypeSort(DocumentTypeKey, 0, DocumentTypeAlias),
        ];

        Attempt<ContentTypeOperationStatus> created =
            await LockedAsync(() => _contentTypes.CreateAsync(documentType, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!created.Success)
        {
            throw new InvalidOperationException($"CI document type create failed: {created.Result}");
        }
    }

#if UMBFY_INQIVO_PREVIEW
    private async Task<IDataType> EnsureInqivoPickerDataTypeAsync()
    {
        Guid key = Guid.Parse("c1d1a002-0000-4000-8000-000000000020");
        IDataType? existing = await _dataTypes.GetAsync(key).ConfigureAwait(false);
        if (existing is not null) return existing;
        IDataEditor editor = _editors.FirstOrDefault(candidate => candidate.Alias == "Umbraco.Plain.String")
            ?? throw new InvalidOperationException("CI requires the plain string property editor.");
        var dataType = new DataType(editor, _serializer, Constants.System.Root)
        {
            Key = key, Name = "CI Inqivo Form Picker", DatabaseType = ValueStorageType.Nvarchar,
            EditorUiAlias = "UMBFY.Inqivo.PropertyEditorUi.FormPicker",
        };
        var created = await LockedAsync(() => _dataTypes.CreateAsync(dataType, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!created.Success || created.Result is null) throw new InvalidOperationException($"CI picker data type creation failed: {created.Status}");
        return created.Result;
    }
#endif

    private PropertyType TextProperty(IDataType text, string alias, string name, int sortOrder) =>
        new(_shortStringHelper, text, alias)
        {
            Name = name,
            Mandatory = false,
            SortOrder = sortOrder,
        };

    private async Task<IContent> EnsurePublishedAsync(
        Guid key,
        string name,
        int parentId,
        IContent? parent,
        string title,
        string summary,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContent? existing = _content.GetById(key);
        if (existing is { Published: true })
        {
            return existing;
        }

        // Content create/save/publish still take the legacy int user id. Guid overloads are not on IContentService in Umbraco 18.
#pragma warning disable CS0618
        // An earlier attempt can have saved the page and then lost the database before it was published.
        IContent content = existing ?? (parent is null
            ? _content.Create(name, parentId, DocumentTypeAlias, Constants.Security.SuperUserId)
            : _content.Create(name, parent, DocumentTypeAlias, Constants.Security.SuperUserId));
        content.Key = key;
        ITemplate? template = await _templates.GetAsync(TemplateAlias).ConfigureAwait(false);
        if (template is not null)
        {
            content.TemplateId = template.Id;
        }

        content.SetValue("title", title);
        content.SetValue("summary", summary);
#if UMBFY_INQIVO_PREVIEW
        if (key == ArticleKey && !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("UMBFY_CI_INQIVO_EDITOR_PASSWORD")))
        {
            content.SetValue("inqivoBlocks", SavedInqivoBlocks());
        }
#endif
        OperationResult saved = await LockedAsync(() => Task.FromResult(_content.Save(content, Constants.Security.SuperUserId))).ConfigureAwait(false);
        if (!saved.Success)
        {
            throw new InvalidOperationException($"CI content save failed for '{name}': {saved.Result}");
        }

        PublishResult published = await LockedAsync(() => Task.FromResult(_content.Publish(content, [], Constants.Security.SuperUserId)))
            .ConfigureAwait(false);
#pragma warning restore CS0618
        if (!published.Success)
        {
            throw new InvalidOperationException($"CI content publish failed for '{name}': {published.Result}");
        }

        return content;
    }

    /// <summary>
    /// The Clean starter kit publishes its own root. That view needs generated models,
    /// so it returns HTTP 500 while ModelsBuilder is off. Leave only the synthetic root published.
    /// </summary>
    private void UnpublishStarterRoots()
    {
#pragma warning disable CS0618
        foreach (IContent root in _content.GetRootContent())
        {
            if (root.Key == HomeKey || !root.Published)
            {
                continue;
            }

            PublishResult unpublished = _content.Unpublish(root, "*", Constants.Security.SuperUserId);
            if (!unpublished.Success)
            {
                throw new InvalidOperationException($"CI could not unpublish starter root '{root.Name}': {unpublished.Result}");
            }

            Console.WriteLine($"[UMBFY] Unpublished non-CI root '{root.Name}' so the synthetic home is the site root.");
        }
#pragma warning restore CS0618
    }

    private async Task<CollaborationVariantFixture> EnsureCollaborationVariantAsync(IDataType text, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ILanguage[] configured = (await _languages.GetAllAsync().ConfigureAwait(false)).ToArray();
        ILanguage english = configured.FirstOrDefault(l => l.IsDefault && l.IsoCode.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Disposable CI requires a default English language.");
        ILanguage? arabic = configured.FirstOrDefault(l => string.Equals(l.IsoCode, "ar-SA", StringComparison.OrdinalIgnoreCase));
        if (arabic is null)
        {
            var created = await LockedAsync(() => _languages.CreateAsync(new Language("ar-SA", "Arabic (Saudi Arabia)"), Constants.Security.SuperUserKey)).ConfigureAwait(false);
            if (!created.Success || created.Result is null)
                throw new InvalidOperationException($"CI Arabic language creation failed: {created.Status}");
            arabic = created.Result;
        }

        if (_contentTypes.Get(VariantTypeKey) is null)
        {
            var type = new ContentType(_shortStringHelper, Constants.System.Root)
            {
                Key = VariantTypeKey,
                Alias = VariantTypeAlias,
                Name = "CI Multilingual Page",
                Description = "Disposable Collaboration validation only.",
                Icon = "icon-document",
                AllowedAsRoot = true,
                IsElement = false,
                Variations = ContentVariation.Culture,
            };
            var title = TextProperty(text, "title", "Title", 0);
            title.Variations = ContentVariation.Culture;
            type.AddPropertyType(title, "content", "Content");
            type.AddPropertyType(TextProperty(text, "summary", "Shared summary", 1), "content", "Content");
            var created = await LockedAsync(() => _contentTypes.CreateAsync(type, Constants.Security.SuperUserKey)).ConfigureAwait(false);
            if (!created.Success) throw new InvalidOperationException($"CI multilingual type creation failed: {created.Result}");
        }

#pragma warning disable CS0618
        IContent? page = _content.GetById(VariantPageKey);
        if (page is null)
        {
            page = _content.Create("CI multilingual page", Constants.System.Root, VariantTypeAlias, Constants.Security.SuperUserId);
            page.Key = VariantPageKey;
            page.SetCultureName("CI English page", english.IsoCode);
            page.SetCultureName("CI Arabic page", arabic.IsoCode);
            page.SetValue("title", "English title", english.IsoCode);
            page.SetValue("title", "Arabic title", arabic.IsoCode);
            page.SetValue("summary", "Invariant shared summary");
            IContent savedPage = page;
            var saved = await LockedAsync(() => Task.FromResult(_content.Save(savedPage, Constants.Security.SuperUserId))).ConfigureAwait(false);
            if (!saved.Success) throw new InvalidOperationException($"CI multilingual page save failed: {saved.Result}");
        }
#pragma warning restore CS0618

        IUserGroup editor = await _userGroups.GetAsync(EditorGroupKey).ConfigureAwait(false)
            ?? throw new InvalidOperationException("CI base editor group is unavailable.");
        Guid englishGroup = await EnsureLanguageGroupAsync(EnglishEditorGroupKey, "CI English collaboration", english.Id, editor, page.Id).ConfigureAwait(false);
        Guid arabicGroup = await EnsureLanguageGroupAsync(ArabicEditorGroupKey, "CI Arabic collaboration", arabic.Id, editor, page.Id).ConfigureAwait(false);
        return new(page.Key, english.IsoCode, arabic.IsoCode, englishGroup, arabicGroup);
    }

    private async Task<Guid> EnsureCollaborationBlocksAsync(IDataType text, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(BlockElementTypeKey) is null)
        {
            var element = new ContentType(_shortStringHelper, Constants.System.Root)
            {
                Key = BlockElementTypeKey, Alias = "ciTextBlock", Name = "CI Text block",
                Icon = "icon-document", IsElement = true,
            };
            element.AddPropertyType(TextProperty(text, "heading", "Heading", 0), "content", "Content");
            var created = await LockedAsync(() => _contentTypes.CreateAsync(element, Constants.Security.SuperUserKey)).ConfigureAwait(false);
            if (!created.Success) throw new InvalidOperationException($"CI block element creation failed: {created.Result}");
        }

        IDataType list = await EnsureBlockDataTypeAsync(BlockListTypeKey, "Umbraco.BlockList", "Umb.PropertyEditorUi.BlockList", false).ConfigureAwait(false);
        IDataType grid = await EnsureBlockDataTypeAsync(BlockGridTypeKey, "Umbraco.BlockGrid", "Umb.PropertyEditorUi.BlockGrid", true).ConfigureAwait(false);
        if (_contentTypes.Get(BlockPageTypeKey) is null)
        {
            var type = new ContentType(_shortStringHelper, Constants.System.Root)
            {
                Key = BlockPageTypeKey, Alias = BlockPageAlias, Name = "CI Block collaboration page",
                Icon = "icon-document", AllowedAsRoot = true,
            };
            type.AddPropertyType(TextProperty(text, "summary", "Summary", 0), "content", "Content");
            type.AddPropertyType(TextProperty(list, "cards", "Cards", 1), "content", "Content");
            type.AddPropertyType(TextProperty(grid, "sections", "Sections", 2), "content", "Content");
            var created = await LockedAsync(() => _contentTypes.CreateAsync(type, Constants.Security.SuperUserKey)).ConfigureAwait(false);
            if (!created.Success) throw new InvalidOperationException($"CI block page type creation failed: {created.Result}");
        }
#pragma warning disable CS0618
        IContent? existing = _content.GetById(BlockPageKey);
        if (existing is null)
        {
            IContent page = _content.Create("CI Block collaboration", Constants.System.Root, BlockPageAlias, Constants.Security.SuperUserId);
            page.Key = BlockPageKey;
            page.SetValue("summary", "Synthetic block collaboration fixture.");
            page.SetValue("cards", SavedBlocks("Umbraco.BlockList", false));
            page.SetValue("sections", SavedBlocks("Umbraco.BlockGrid", true));
            var saved = await LockedAsync(() => Task.FromResult(_content.Save(page, Constants.Security.SuperUserId))).ConfigureAwait(false);
            if (!saved.Success) throw new InvalidOperationException($"CI block page save failed: {saved.Result}");
        }
#pragma warning restore CS0618
        return BlockPageKey;
    }

    private async Task<IDataType> EnsureBlockDataTypeAsync(Guid key, string editorAlias, string uiAlias, bool grid)
    {
        IDataType? existing = await _dataTypes.GetAsync(key).ConfigureAwait(false);
        if (existing is not null) return existing;
        IDataEditor editor = _editors.FirstOrDefault(candidate => candidate.Alias == editorAlias)
            ?? throw new InvalidOperationException($"CI requires the {editorAlias} property editor.");
        var block = new
        {
            contentElementTypeKey = BlockElementTypeKey,
            settingsElementTypeKey = (Guid?)null,
            label = "{{heading}}",
            allowAtRoot = true,
            allowInAreas = true,
            columnSpanOptions = new[] { new { columnSpan = 12 } },
            areas = Array.Empty<object>(),
        };
        var dataType = new DataType(editor, _serializer, Constants.System.Root)
        {
            Key = key, Name = grid ? "CI Block Grid" : "CI Block List",
            DatabaseType = ValueStorageType.Ntext, EditorUiAlias = uiAlias,
            ConfigurationData = new Dictionary<string, object>
            {
                ["blocks"] = JsonSerializer.SerializeToElement(new[] { block }),
                ["validationLimit"] = JsonSerializer.SerializeToElement(new { min = (int?)null, max = (int?)null }),
            },
        };
        if (grid) dataType.ConfigurationData["gridColumns"] = 12;
        var created = await LockedAsync(() => _dataTypes.CreateAsync(dataType, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!created.Success || created.Result is null) throw new InvalidOperationException($"CI block data type creation failed: {created.Status}");
        return created.Result;
    }

#if UMBFY_INQIVO_PREVIEW
    private static string SavedInqivoBlocks()
    {
        Guid[] keys = [Guid.NewGuid(), Guid.NewGuid()];
        Guid[] settings = [Guid.NewGuid(), Guid.NewGuid()];
        return JsonSerializer.Serialize(new
        {
            layout = new Dictionary<string, object[]> { ["Umbraco.BlockGrid"] = keys.Select((key, index) =>
                (object)new { contentKey = key, settingsKey = settings[index], columnSpan = 12, rowSpan = 1, areas = Array.Empty<object>() }).ToArray() },
            contentData = keys.Select(key => new
            {
                key, contentTypeKey = ComponentSchemaAliases.InqivoFormContentKey,
                values = Array.Empty<object>(),
            }),
            settingsData = settings.Select(key => new
            {
                key, contentTypeKey = ComponentSchemaAliases.InqivoFormSettingsKey,
                values = Array.Empty<object>(),
            }),
            expose = keys.Select(key => new { contentKey = key, culture = (string?)null, segment = (string?)null }),
        });
    }
#endif

    private static string SavedBlocks(string editor, bool grid)
    {
        Guid[] keys = [Guid.NewGuid(), Guid.NewGuid()];
        object[] layout = keys.Select(key => grid
            ? (object)new { contentKey = key, settingsKey = (Guid?)null, columnSpan = 12, rowSpan = 1, areas = Array.Empty<object>() }
            : new { contentKey = key, settingsKey = (Guid?)null }).ToArray();
        return JsonSerializer.Serialize(new
        {
            layout = new Dictionary<string, object[]> { [editor] = layout },
            contentData = keys.Select((key, index) => new
            {
                key, contentTypeKey = BlockElementTypeKey,
                values = new[] { new { alias = "heading", culture = (string?)null, segment = (string?)null, value = $"CI Block {index + 1}" } },
            }),
            settingsData = Array.Empty<object>(),
            expose = keys.Select(key => new { contentKey = key, culture = (string?)null, segment = (string?)null }),
        });
    }

    private async Task<Guid> EnsureLanguageGroupAsync(Guid key, string name, int languageId, IUserGroup editor, int startContentId)
    {
        IUserGroup? existing = await _userGroups.GetAsync(key).ConfigureAwait(false);
        if (existing is not null) return existing.Key;
        var group = new UserGroup(_shortStringHelper)
        {
            Key = key,
            Name = name,
            Alias = name,
            Icon = "icon-users",
            StartContentId = startContentId,
            StartMediaId = editor.StartMediaId,
            Permissions = new HashSet<string>(editor.Permissions),
            HasAccessToAllLanguages = false,
        };
        foreach (string section in editor.AllowedSections) group.AddAllowedSection(section);
        group.AddAllowedLanguage(languageId);
        var created = await LockedAsync(() => _userGroups.CreateAsync(group, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!created.Success || created.Result is null)
            throw new InvalidOperationException($"CI language editor group creation failed: {created.Status}");
        return created.Result.Key;
    }

    // Browser scenarios exercise Collaboration, not Umbraco's user-creation endpoint.
    // Seed distinct, least-privilege editors before the host is exposed to Playwright.
    // Use the same eager write lock as content seeding to avoid SQLite read-to-write
    // upgrade contention with hosted package jobs. Never include passwords in the manifest.
    private async Task<Dictionary<string, object>> EnsureCollaborationEditorsAsync(CollaborationVariantFixture? variant, CancellationToken cancellationToken)
    {
        var editors = new Dictionary<string, object>(StringComparer.Ordinal);
        string? password = Environment.GetEnvironmentVariable("UMBFY_CI_COLLABORATION_EDITOR_PASSWORD");
        if (string.IsNullOrWhiteSpace(password))
        {
            return editors;
        }

        if (_backOfficeUsers is not UserManager<BackOfficeIdentityUser> manager)
        {
            throw new InvalidOperationException("CI backoffice user manager is unavailable.");
        }

        var scenarios = new List<(string Scenario, string Email, string Name, Guid Group)>
        {
            ("mentions", "ci-collaboration-editor@umbfy.test", "CI Collaboration Editor", EditorGroupKey),
            ("fieldRequests", "ci-field-request-editor@umbfy.test", "CI Field Editor", EditorGroupKey),
            ("tasks", "ci-editorial-task@umbfy.test", "CI Task Editor", EditorGroupKey),
            ("reminders", "ci-reminders@umbfy.test", "CI Reminder Editor", EditorGroupKey),
            ("deadlines", "ci-deadlines@umbfy.test", "CI Deadline Editor", EditorGroupKey),
        };

        if (variant is not null)
        {
            scenarios.Add(("english", "ci-english@umbfy.test", "CI English Editor", variant.EnglishGroup));
            scenarios.Add(("arabic", "ci-arabic@umbfy.test", "CI Arabic Editor", variant.ArabicGroup));
        }

        foreach (var (scenario, email, name, group) in scenarios)
        {
            cancellationToken.ThrowIfCancellationRequested();
            // A transient seed retry may find an editor created by an earlier attempt.
            await LockedAsync(async () =>
            {
                if (_users.GetByEmail(email) is null)
                {
                    Attempt<UserCreationResult, UserOperationStatus> created = await _users.CreateAsync(
                        Constants.Security.SuperUserKey,
                        new UserCreateModel
                        {
                            Email = email,
                            UserName = email,
                            Name = name,
                            Kind = UserKind.Default,
                            UserGroupKeys = new HashSet<Guid> { group },
                        },
                        approveUser: true).ConfigureAwait(false);
                    if (!created.Success)
                    {
                        throw new InvalidOperationException($"CI editor create failed for {scenario}: {created.Status}");
                    }
                }

                return true;
            }).ConfigureAwait(false);

            await LockedAsync(async () =>
            {
                BackOfficeIdentityUser identity = await manager.FindByEmailAsync(email).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"CI editor identity is unavailable for {scenario}.");
                if (!await manager.CheckPasswordAsync(identity, password).ConfigureAwait(false))
                {
                    IdentityResult result = await manager.HasPasswordAsync(identity).ConfigureAwait(false)
                        ? await manager.ResetPasswordAsync(identity, await manager.GeneratePasswordResetTokenAsync(identity).ConfigureAwait(false), password).ConfigureAwait(false)
                        : await manager.AddPasswordAsync(identity, password).ConfigureAwait(false);
                    if (!result.Succeeded)
                    {
                        throw new InvalidOperationException($"CI editor password was rejected for {scenario}.");
                    }
                }

                return true;
            }).ConfigureAwait(false);

            var user = _users.GetByEmail(email)
                ?? throw new InvalidOperationException($"CI editor is unavailable for {scenario}.");
            editors.Add(scenario, new { email, key = user.Key });
        }

        return editors;
    }

    private async Task WriteManifestAsync(Dictionary<string, object> collaborationEditors, CollaborationVariantFixture? variant, Guid? blockPage, Dictionary<string, object> inqivoEditors, CancellationToken cancellationToken)
    {
        string? path = Environment.GetEnvironmentVariable("UMBFY_CI_SEED_MANIFEST");
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("UMBFY_CI_SEED_MANIFEST is required when disposable CI seeding is enabled.");
        }

        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var manifest = new
        {
            hostKind = "validation-host-project-reference",
            installationProof = "development-host-project-reference",
            installationProofNote = "Packages are the project references built into the validation host. This manifest does not prove a clean NuGet install.",
            publishGuard = "disabled-for-disposable-host",
            publishGuardNote = "Publish Guard is off because a fresh index is indeterminate and the product fail-closes that state. This run does not prove Publish Guard policy.",
            umbracoVersion = _umbracoVersion.Version.ToString(),
            umbracoChannel = CompiledUmbracoChannel.Value,
            publicUrl = Environment.GetEnvironmentVariable("UMBFY_CI_PUBLIC_URL"),
            homePath = HomePath,
            articlePath = ArticlePath,
            homeKey = HomeKey,
            articleKey = ArticleKey,
            homeName = HomeName,
            articleName = ArticleName,
            homeSummary = HomeSummary,
            articleSummary = ArticleSummary,
            collaborationEditors,
            inqivoEditors,
            collaborationBlockPage = blockPage,
            collaborationVariant = variant is null ? null : new { key = variant.Key, englishCulture = variant.EnglishCulture, arabicCulture = variant.ArabicCulture },
            packages = new[]
            {
                Package(_host.HubPackageId, typeof(IHubModule)),
                Package(_host.MediaOrderPackageId, typeof(IMediaOrderModule)),
                Package(_host.CollaborationPackageId, typeof(ICollaborationModule)),
                Package(_host.ContentGuardPackageId, typeof(IContentGuardModule)),
                Package(_host.SiteTransferPackageId, typeof(ISiteTransferModule)),
#if UMBFY_INQIVO_PREVIEW
                Package(UMBFY.Umbraco.Inqivo.InqivoConstants.PackageId, typeof(UMBFY.Umbraco.Inqivo.IInqivoModule)),
#endif
            },
        };

        await using FileStream stream = System.IO.File.Create(path);
        await JsonSerializer.SerializeAsync(stream, manifest, new JsonSerializerOptions { WriteIndented = true }, cancellationToken)
            .ConfigureAwait(false);
    }

    private static object Package(string id, Type type) => new
    {
        id,
        version = type.Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? type.Assembly.GetName().Version?.ToString()
            ?? "unknown",
    };
}
