using Microsoft.AspNetCore.Identity;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;

namespace UMBFY.Umbraco.Web.DockerE2e;

/// <summary>
/// Creates and mutates only the disposable umbfyDockerE2e* schema used by the Docker harness.
/// Disabled unless UMBFY:DockerE2E:Enabled is true in Development.
/// </summary>
public sealed class DockerE2eSchemaService
{
    public const string DocumentTypeAlias = "umbfyDockerE2eDoc";
    public const string ElementAlias = "umbfyDockerE2eElement";
    public const string CompositionAlias = "umbfyDockerE2eSeo";
    public const string TemplateAlias = "umbfyDockerE2eTemplate";
    public const string DataTypeName = "UMBFY Docker E2E Text";
    public const string DictionaryKeyName = "umbfy.docker.e2e.greeting";
    public const string LanguageIso = "sv-SE";
    public const string TitlePropertyAlias = "title";

    private static readonly Guid DataTypeKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111101");
    private static readonly Guid TemplateKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111102");
    private static readonly Guid LanguageKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111103");
    private static readonly Guid DictionaryKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111104");
    private static readonly Guid CompositionKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111105");
    private static readonly Guid SeoPropertyKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111106");
    private static readonly Guid ElementKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111107");
    private static readonly Guid ElementPropertyKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111108");
    private static readonly Guid DocumentTypeKey = Guid.Parse("d0c4e2e1-1111-4111-8111-111111111109");
    private static readonly Guid TitlePropertyKey = Guid.Parse("d0c4e2e1-1111-4111-8111-11111111110a");
    private static readonly Guid CompositionGroupKey = Guid.Parse("d0c4e2e1-1111-4111-8111-11111111110b");
    private static readonly Guid ElementGroupKey = Guid.Parse("d0c4e2e1-1111-4111-8111-11111111110c");
    private static readonly Guid DocumentGroupKey = Guid.Parse("d0c4e2e1-1111-4111-8111-11111111110d");

    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly IRuntimeState _runtimeState;
    private readonly IDataTypeService _dataTypes;
    private readonly ITemplateService _templates;
    private readonly ILanguageService _languages;
    private readonly IDictionaryItemService _dictionary;
    private readonly IContentTypeService _contentTypes;
    private readonly IUserService _users;
    private readonly IBackOfficeUserManager _backOfficeUsers;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly IConfigurationEditorJsonSerializer _serializer;
    private readonly ILogger<DockerE2eSchemaService> _logger;

    public DockerE2eSchemaService(
        IConfiguration configuration,
        IHostEnvironment hostEnvironment,
        IRuntimeState runtimeState,
        IDataTypeService dataTypes,
        ITemplateService templates,
        ILanguageService languages,
        IDictionaryItemService dictionary,
        IContentTypeService contentTypes,
        IUserService users,
        IBackOfficeUserManager backOfficeUsers,
        IShortStringHelper shortStringHelper,
        IConfigurationEditorJsonSerializer serializer,
        ILogger<DockerE2eSchemaService> logger)
    {
        _configuration = configuration;
        _hostEnvironment = hostEnvironment;
        _runtimeState = runtimeState;
        _dataTypes = dataTypes;
        _templates = templates;
        _languages = languages;
        _dictionary = dictionary;
        _contentTypes = contentTypes;
        _users = users;
        _backOfficeUsers = backOfficeUsers;
        _shortStringHelper = shortStringHelper;
        _serializer = serializer;
        _logger = logger;
    }

    public bool IsEnabled =>
        _hostEnvironment.IsDevelopment()
        && _configuration.GetValue("UMBFY:DockerE2E:Enabled", false);

    public async Task SeedIfEnabledAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled || _runtimeState.Level != RuntimeLevel.Run || !_configuration.GetValue("UMBFY:DockerE2E:SeedOnStartup", true))
        {
            return;
        }

        await SeedAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<DockerE2eSchemaStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType? documentType = _contentTypes.Get(DocumentTypeAlias);
        IPropertyType? title = documentType?.PropertyTypes.FirstOrDefault(p =>
            string.Equals(p.Alias, TitlePropertyAlias, StringComparison.Ordinal));
        return new DockerE2eSchemaStatus(
            IsEnabled,
            _runtimeState.Level.ToString(),
            await _dataTypes.GetAsync(DataTypeKey).ConfigureAwait(false) is not null,
            _contentTypes.Get(ElementAlias) is not null,
            _contentTypes.Get(CompositionAlias) is not null,
            documentType is not null,
            await _templates.GetAsync(TemplateAlias).ConfigureAwait(false) is not null,
            await _dictionary.GetAsync(DictionaryKey).ConfigureAwait(false) is not null,
            await _languages.GetAsync(LanguageIso).ConfigureAwait(false) is not null,
            title?.Mandatory ?? false);
    }

    public async Task<DockerE2eSchemaStatus> SeedAsync(CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureRuntimeRun();
        IDataType dataType = await EnsureDataTypeAsync().ConfigureAwait(false);
        ITemplate template = await EnsureTemplateAsync().ConfigureAwait(false);
        await EnsureLanguageAsync().ConfigureAwait(false);
        await EnsureDictionaryAsync().ConfigureAwait(false);
        IContentType composition = await EnsureCompositionAsync(dataType).ConfigureAwait(false);
        await EnsureElementAsync(dataType).ConfigureAwait(false);
        await EnsureDocumentTypeAsync(dataType, template, composition).ConfigureAwait(false);
        _logger.LogInformation("Docker E2E disposable schema is present.");
        return await GetStatusAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<DockerE2eSchemaStatus> MutateAsync(CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureRuntimeRun();
        IContentType documentType = _contentTypes.Get(DocumentTypeAlias)
            ?? throw new InvalidOperationException($"Document type '{DocumentTypeAlias}' was not found.");
        IPropertyType title = documentType.PropertyTypes.FirstOrDefault(p =>
            string.Equals(p.Alias, TitlePropertyAlias, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"Property '{TitlePropertyAlias}' was not found.");
        bool nextMandatory = !title.Mandatory;
        title.Mandatory = nextMandatory;
        title.MandatoryMessage = nextMandatory ? "Docker E2E title is required." : null;
        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(documentType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!update.Success)
        {
            throw new InvalidOperationException($"Document type update failed: {update.Result}");
        }

        return await GetStatusAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<DockerE2eSchemaStatus> RemoveDocumentTypeAsync(CancellationToken cancellationToken)
    {
        EnsureEnabled();
        EnsureRuntimeRun();
        IContentType? documentType = _contentTypes.Get(DocumentTypeAlias);
        if (documentType is not null)
        {
            ContentTypeOperationStatus deleted = await _contentTypes
                .DeleteAsync(documentType.Key, Constants.Security.SuperUserKey)
                .ConfigureAwait(false);
            if (deleted != ContentTypeOperationStatus.Success)
            {
                throw new InvalidOperationException($"Document type delete failed: {deleted}");
            }
        }

        return await GetStatusAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<DockerE2eApproverStatus> EnsureApproverAsync(
        string email,
        string userName,
        string? name,
        string password,
        CancellationToken cancellationToken)
    {
        EnsureEnabled();
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException("Approver identity is incomplete.");
        }

        if (!string.Equals(email.Trim(), userName.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Approver username must match the email address.");
        }

        if (_users.GetByEmail(email) is null)
        {
            Attempt<UserCreationResult, UserOperationStatus> created = await _users.CreateAsync(
                Constants.Security.SuperUserKey,
                new UserCreateModel
                {
                    Email = email.Trim(),
                    UserName = userName.Trim(),
                    Name = string.IsNullOrWhiteSpace(name) ? "Docker E2E Approver" : name.Trim(),
                    Kind = UserKind.Default,
                    UserGroupKeys = new HashSet<Guid> { Constants.Security.AdminGroupKey },
                },
                approveUser: true).ConfigureAwait(false);
            if (!created.Success)
            {
                throw new InvalidOperationException($"Approver create failed: {created.Status}");
            }
        }

        if (_backOfficeUsers is not UserManager<BackOfficeIdentityUser> manager)
        {
            throw new InvalidOperationException("Backoffice user manager is unavailable.");
        }

        BackOfficeIdentityUser identity = await manager.FindByEmailAsync(email).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Approver identity user was not created.");
        IdentityResult passwordResult = await manager.HasPasswordAsync(identity).ConfigureAwait(false)
            ? await manager.ResetPasswordAsync(identity, await manager.GeneratePasswordResetTokenAsync(identity).ConfigureAwait(false), password).ConfigureAwait(false)
            : await manager.AddPasswordAsync(identity, password).ConfigureAwait(false);
        if (!passwordResult.Succeeded)
        {
            throw new InvalidOperationException("Approver password was rejected by the identity policy.");
        }

        return new DockerE2eApproverStatus(true, email.Trim());
    }

    private async Task<IDataType> EnsureDataTypeAsync()
    {
        IDataType? existing = await _dataTypes.GetAsync(DataTypeKey).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        IDataType template = (await _dataTypes.GetByEditorAliasAsync(Constants.PropertyEditors.Aliases.TextBox).ConfigureAwait(false)).FirstOrDefault()
            ?? throw new InvalidOperationException("TextBox data type template was not found.");
        var dataType = new DataType(template.Editor, _serializer, Constants.System.Root)
        {
            Key = DataTypeKey,
            Name = DataTypeName,
            DatabaseType = template.DatabaseType,
        };
        Attempt<IDataType, DataTypeOperationStatus> created =
            await _dataTypes.CreateAsync(dataType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!created.Success || created.Result is null)
        {
            throw new InvalidOperationException($"Data type create failed: {created.Status}");
        }

        return created.Result;
    }

    private async Task<ITemplate> EnsureTemplateAsync()
    {
        ITemplate? existing = await _templates.GetAsync(TemplateAlias).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        Attempt<ITemplate, TemplateOperationStatus> created = await _templates.CreateAsync(
            "UMBFY Docker E2E Template",
            TemplateAlias,
            "@{\n    Layout = null;\n}\n<p>Docker E2E</p>\n",
            Constants.Security.SuperUserKey,
            TemplateKey).ConfigureAwait(false);
        if (!created.Success || created.Result is null)
        {
            throw new InvalidOperationException($"Template create failed: {created.Status}");
        }

        return created.Result;
    }

    private async Task EnsureLanguageAsync()
    {
        if (await _languages.GetAsync(LanguageIso).ConfigureAwait(false) is not null)
        {
            return;
        }

        var language = new Language(LanguageIso, "Swedish (Sweden)")
        {
            Key = LanguageKey,
            IsDefault = false,
            IsMandatory = false,
        };
        Attempt<ILanguage, LanguageOperationStatus> created =
            await _languages.CreateAsync(language, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!created.Success)
        {
            throw new InvalidOperationException($"Language create failed: {created.Status}");
        }
    }

    private async Task EnsureDictionaryAsync()
    {
        if (await _dictionary.GetAsync(DictionaryKey).ConfigureAwait(false) is not null)
        {
            return;
        }

        ILanguage? english = await _languages.GetAsync("en-US").ConfigureAwait(false);
        var item = new DictionaryItem(DictionaryKeyName) { Key = DictionaryKey };
        if (english is not null)
        {
            item.Translations = [new DictionaryTranslation(english, "Hello from Docker E2E")];
        }

        Attempt<IDictionaryItem, DictionaryItemOperationStatus> created =
            await _dictionary.CreateAsync(item, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!created.Success)
        {
            throw new InvalidOperationException($"Dictionary create failed: {created.Status}");
        }
    }

    private async Task<IContentType> EnsureCompositionAsync(IDataType dataType)
    {
        if (_contentTypes.Get(CompositionAlias) is IContentType existing)
        {
            return existing;
        }

        var composition = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Key = CompositionKey,
            Alias = CompositionAlias,
            Name = "UMBFY Docker E2E SEO",
            Description = "Disposable composition for Docker E2E schema transfer.",
            Icon = "icon-search",
            IsElement = true,
            AllowedAsRoot = false,
        };
        composition.AddPropertyType(new PropertyType(_shortStringHelper, dataType, "metaTitle")
        {
            Key = SeoPropertyKey,
            Name = "Meta title",
            SortOrder = 0,
        }, "content", "Content");
        AssignGroupKey(composition, "content", CompositionGroupKey);
        Attempt<ContentTypeOperationStatus> created =
            await _contentTypes.CreateAsync(composition, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!created.Success)
        {
            throw new InvalidOperationException($"Composition create failed: {created.Result}");
        }

        return _contentTypes.Get(CompositionAlias) ?? composition;
    }

    private async Task EnsureElementAsync(IDataType dataType)
    {
        if (_contentTypes.Get(ElementAlias) is not null)
        {
            return;
        }

        var element = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Key = ElementKey,
            Alias = ElementAlias,
            Name = "UMBFY Docker E2E Element",
            Description = "Disposable element type for Docker E2E schema transfer.",
            Icon = "icon-thumbnail-list",
            IsElement = true,
            AllowedAsRoot = false,
        };
        element.AddPropertyType(new PropertyType(_shortStringHelper, dataType, "heading")
        {
            Key = ElementPropertyKey,
            Name = "Heading",
            SortOrder = 0,
        }, "content", "Content");
        AssignGroupKey(element, "content", ElementGroupKey);
        Attempt<ContentTypeOperationStatus> created =
            await _contentTypes.CreateAsync(element, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!created.Success)
        {
            throw new InvalidOperationException($"Element type create failed: {created.Result}");
        }
    }

    private async Task EnsureDocumentTypeAsync(IDataType dataType, ITemplate template, IContentType composition)
    {
        if (_contentTypes.Get(DocumentTypeAlias) is not null)
        {
            return;
        }

        var documentType = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Key = DocumentTypeKey,
            Alias = DocumentTypeAlias,
            Name = "UMBFY Docker E2E Document",
            Description = "Disposable document type for Docker E2E schema transfer.",
            Icon = "icon-document",
            IsElement = false,
            AllowedAsRoot = true,
        };
        documentType.AddPropertyType(new PropertyType(_shortStringHelper, dataType, TitlePropertyAlias)
        {
            Key = TitlePropertyKey,
            Name = "Title",
            Mandatory = false,
            SortOrder = 0,
        }, "content", "Content");
        AssignGroupKey(documentType, "content", DocumentGroupKey);
        documentType.AddContentType(composition);
        documentType.AllowedTemplates = new[] { template };
        documentType.SetDefaultTemplate(template);
        Attempt<ContentTypeOperationStatus> created =
            await _contentTypes.CreateAsync(documentType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!created.Success)
        {
            throw new InvalidOperationException($"Document type create failed: {created.Result}");
        }
    }

    private static void AssignGroupKey(IContentType contentType, string alias, Guid key)
    {
        PropertyGroup? group = contentType.PropertyGroups.FirstOrDefault(g =>
            string.Equals(g.Alias, alias, StringComparison.Ordinal));
        if (group is not null)
        {
            group.Key = key;
        }
    }

    private void EnsureEnabled()
    {
        if (!IsEnabled)
        {
            throw new InvalidOperationException("Docker E2E schema control is disabled.");
        }
    }

    private void EnsureRuntimeRun()
    {
        if (_runtimeState.Level != RuntimeLevel.Run)
        {
            throw new InvalidOperationException($"Umbraco runtime is {_runtimeState.Level}.");
        }
    }
}

public sealed record DockerE2eApproverStatus(bool Ensured, string Email);

public sealed record DockerE2eSchemaStatus(
    bool Enabled,
    string RuntimeLevel,
    bool DataType,
    bool ElementType,
    bool Composition,
    bool DocumentType,
    bool Template,
    bool DictionaryItem,
    bool Language,
    bool TitleIsMandatory);
