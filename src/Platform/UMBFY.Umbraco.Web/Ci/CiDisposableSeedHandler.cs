using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.EnvironmentManager;
using UMBFY.Umbraco.Hub;
using UMBFY.Umbraco.MediaOrder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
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
public sealed class CiDisposableSeedHandler
{
    public static readonly Guid DataTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000001");
    public static readonly Guid TemplateKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000002");
    public static readonly Guid DocumentTypeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000003");
    public static readonly Guid HomeKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000010");
    public static readonly Guid ArticleKey = Guid.Parse("c1d1a001-0000-4000-8000-000000000011");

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
    private readonly ITemplateService _templates;
    private readonly IContentService _content;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly IConfigurationEditorJsonSerializer _serializer;
    private readonly ICoreScopeProvider _scopes;
    private readonly IUserService _users;
    private readonly IBackOfficeUserManager _backOfficeUsers;

    public CiDisposableSeedHandler(
        IRuntimeState runtime,
        IUmbracoVersion umbracoVersion,
        ValidationHostMarker host,
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        ITemplateService templates,
        IContentService content,
        IShortStringHelper shortStringHelper,
        IConfigurationEditorJsonSerializer serializer,
        ICoreScopeProvider scopes,
        IUserService users,
        IBackOfficeUserManager backOfficeUsers)
    {
        _runtime = runtime;
        _umbracoVersion = umbracoVersion;
        _host = host;
        _contentTypes = contentTypes;
        _dataTypes = dataTypes;
        _templates = templates;
        _content = content;
        _shortStringHelper = shortStringHelper;
        _serializer = serializer;
        _scopes = scopes;
        _users = users;
        _backOfficeUsers = backOfficeUsers;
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
        var collaborationEditors = await EnsureCollaborationEditorsAsync(cancellationToken).ConfigureAwait(false);
        await WriteManifestAsync(collaborationEditors, cancellationToken).ConfigureAwait(false);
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

        const string markup = """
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

    // Browser scenarios exercise Collaboration, not Umbraco's user-creation endpoint.
    // Seed distinct, least-privilege editors before the host is exposed to Playwright.
    // Use the same eager write lock as content seeding to avoid SQLite read-to-write
    // upgrade contention with hosted package jobs. Never include passwords in the manifest.
    private async Task<Dictionary<string, object>> EnsureCollaborationEditorsAsync(CancellationToken cancellationToken)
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

        var scenarios = new (string Scenario, string Email, string Name)[]
        {
            ("mentions", "ci-collaboration-editor@umbfy.test", "CI Collaboration Editor"),
            ("fieldRequests", "ci-field-request-editor@umbfy.test", "CI Field Editor"),
            ("tasks", "ci-editorial-task@umbfy.test", "CI Task Editor"),
            ("reminders", "ci-reminders@umbfy.test", "CI Reminder Editor"),
            ("deadlines", "ci-deadlines@umbfy.test", "CI Deadline Editor"),
        };

        foreach (var (scenario, email, name) in scenarios)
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
                            UserGroupKeys = new HashSet<Guid> { Guid.Parse("44dc260e-b4d4-4dd9-9081-eec5598f1641") },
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

    private async Task WriteManifestAsync(Dictionary<string, object> collaborationEditors, CancellationToken cancellationToken)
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
            packages = new[]
            {
                Package(_host.HubPackageId, typeof(IHubModule)),
                Package(_host.MediaOrderPackageId, typeof(IMediaOrderModule)),
                Package(_host.CollaborationPackageId, typeof(ICollaborationModule)),
                Package(_host.ContentGuardPackageId, typeof(IContentGuardModule)),
                Package(_host.EnvironmentManagerPackageId, typeof(IEnvironmentManagerModule)),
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
