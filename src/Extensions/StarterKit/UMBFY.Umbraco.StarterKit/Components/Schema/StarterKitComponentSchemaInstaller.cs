using Microsoft.AspNetCore.Mvc.ViewComponents;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using System.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Persistence.Repositories;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Idempotent, non-destructive provisioning of SK-05/SK-06/SK-07 Element Types, folders, and Data Types.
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

public sealed partial class StarterKitComponentSchemaInstaller : IStarterKitComponentSchemaInstaller
{
    private static readonly SemaphoreSlim InstallGate = new(1, 1);

    /// <summary>
    /// Added to the diagnostics when a run stopped because the database was busy, not because an item is wrong.
    /// Provisioning is idempotent and resumable, so the run is picked up again where it stopped.
    /// </summary>
    public const string TransientLockDiagnostic = "transient-database-lock";

    /// <summary>Added when a save was refused because the copy was stale; the run is repeated with fresh copies.</summary>
    public const string StaleCopyDiagnostic = "stale-content-type-copy";

    /// <summary>Passes after one that refused a stale copy (each re-reads every type, so one is normally enough).</summary>
    private const int StaleCopyRetries = 2;

    private readonly IStarterKitContentTypeFreshness? _freshness;
    private bool _staleCopyRefused;

    /// <summary>How long to wait before each resumed attempt after a busy database.</summary>
    private static readonly TimeSpan[] TransientLockBackoff =
        [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)];

    private readonly IContentTypeService _contentTypes;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly IStarterKitSchemaFolderInstaller _folders;
    private readonly IStarterKitDataTypeInstaller _dataTypes;
    private readonly IStarterKitSchemaValidator _validator;
    private readonly IStarterKitSiteBuilderDataTypes _siteDataTypes;
    private readonly IComponentRegistry _registry;
    private readonly IStarterKitSchemaRetirement _retirement;
    private readonly IOptions<StarterKitOptions> _options;
    private readonly ILogger<StarterKitComponentSchemaInstaller> _logger;
    private readonly IDictionaryItemService? _dictionary;
    private readonly ILanguageService? _languages;
    private readonly ICoreScopeProvider? _scopes;
    private readonly IContentTypeCommonRepository? _commonContentTypes;
    private readonly AppCaches? _appCaches;
    private readonly IViewComponentDescriptorCollectionProvider? _viewComponents;

    public StarterKitComponentSchemaInstaller(
        IContentTypeService contentTypes,
        IShortStringHelper shortStringHelper,
        IStarterKitSchemaFolderInstaller folders,
        IStarterKitDataTypeInstaller dataTypes,
        IStarterKitSchemaValidator validator,
        IStarterKitSiteBuilderDataTypes siteDataTypes,
        IComponentRegistry registry,
        IStarterKitSchemaRetirement retirement,
        IOptions<StarterKitOptions> options,
        ILogger<StarterKitComponentSchemaInstaller> logger,
        IDictionaryItemService? dictionary = null,
        ILanguageService? languages = null,
        ICoreScopeProvider? scopes = null,
        IContentTypeCommonRepository? commonContentTypes = null,
        AppCaches? appCaches = null,
        IStarterKitContentTypeFreshness? freshness = null,
        IViewComponentDescriptorCollectionProvider? viewComponents = null)
    {
        _freshness = freshness;
        _viewComponents = viewComponents;
        _contentTypes = contentTypes;
        _shortStringHelper = shortStringHelper;
        _folders = folders;
        _dataTypes = dataTypes;
        _validator = validator;
        _siteDataTypes = siteDataTypes;
        _registry = registry;
        _retirement = retirement;
        _options = options;
        _logger = logger;
        _dictionary = dictionary;
        _languages = languages;
        _scopes = scopes;
        _commonContentTypes = commonContentTypes;
        _appCaches = appCaches;
    }

    internal Task<Attempt<ContentTypeOperationStatus>> CreateTypeAsync(IContentType type) =>
        SaveContentTypeAsync(() => _contentTypes.CreateAsync(type, Constants.Security.SuperUserKey));

    internal Task<Attempt<ContentTypeOperationStatus>> UpdateTypeAsync(IContentType type) =>
        SaveContentTypeAsync(() => StaleCopyProperty(type) is { } removed
            ? Task.FromResult(RefuseStaleCopy(type, removed))
            : _contentTypes.UpdateAsync(type, Constants.Security.SuperUserKey));

    /// <summary>
    /// Inside the write lock: a property the copy holds but the database no longer has means the copy was read
    /// before a later save (a background reader refilled the cache with it). Saving it would drop that save's
    /// changes and lose the property, so it is not saved.
    /// </summary>
    private string? StaleCopyProperty(IContentType type) =>
        _freshness is null || !type.HasIdentity
            ? null
            : StarterKitContentTypeFreshness.RemovedSinceRead(type, _freshness.StoredPropertyTypeIds(type.Id));

    private Attempt<ContentTypeOperationStatus> RefuseStaleCopy(IContentType type, string removed)
    {
        _staleCopyRefused = true;
        _logger.LogWarning(
            "UMBFY Starter Kit schema: not saving an out-of-date copy of {Alias} (it still has '{Property}', which a later save moved); the run repeats with a fresh copy",
            type.Alias,
            removed);
        return Attempt.Fail(ContentTypeOperationStatus.NotFound);
    }

    private async Task<Attempt<ContentTypeOperationStatus>> SaveContentTypeAsync(
        Func<Task<Attempt<ContentTypeOperationStatus>>> change)
    {
        Attempt<ContentTypeOperationStatus> result = await LockedAsync(Constants.Locks.ContentTypes, change)
            .ConfigureAwait(false);
        if (result.Success || _staleCopyRefused)
        {
            // Umbraco clears these caches during the save, before the outer writer scope commits. A background
            // reader (e.g. Examine on a fresh host) can refill them from the pre-commit snapshot. Clear the
            // shared composition dataset first, then the document type dataset, after the writer scope is disposed.
            InvalidateContentTypeCaches();
        }

        return result;
    }

    private void InvalidateContentTypeCaches()
    {
        _commonContentTypes?.ClearCache();
        _appCaches?.IsolatedCaches.ClearCache<IContentType>();
    }

    internal async Task<IContentType> ReloadCreatedContentTypeAsync(
        Guid key,
        string alias,
        CancellationToken cancellationToken)
    {
        // A reader that was already loading when the post-commit invalidation ran may still finish with stale
        // data. Recover a bounded number of times; never save again or accept a different schema identity.
        for (int attempt = 0; attempt < 3; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IContentType? type = _contentTypes.Get(key) ?? _contentTypes.Get(alias);
            if (type?.Key == key)
            {
                return type;
            }

            if (attempt < 2)
            {
                _logger.LogDebug("Content type '{Alias}' is not visible after its save; refreshing the local caches.", alias);
                await Task.Delay(TimeSpan.FromMilliseconds(50 * (attempt + 1)), cancellationToken).ConfigureAwait(false);
                InvalidateContentTypeCaches();
            }
        }

        throw new InvalidOperationException($"'{alias}' created but could not be reloaded.");
    }

    /// <summary>Takes the write lock before Umbraco reads, so SQLite cannot refuse the write (RELEASE-GATES §26).</summary>
    private async Task<T> LockedAsync<T>(int lockId, Func<Task<T>> change)
    {
        using ICoreScope? scope = _scopes?.CreateCoreScope();
        scope?.WriteLock(lockId);
        T result = await change().ConfigureAwait(false);
        scope?.Complete();
        return result;
    }

    public async Task<ComponentSchemaInstallationResult> EnsureInstalledAsync(
        CancellationToken cancellationToken = default)
    {
        await InstallGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ComponentSchemaInstallationResult result = await EnsureInstalledCoreAsync(cancellationToken)
                .ConfigureAwait(false);

            // A fresh database (SQLite above all) can report "database is locked" part way through the several
            // hundred saves a first install makes. The run is additive and resumable, so pick it up again rather
            // than leave a half-provisioned site until the next restart.
            for (int attempt = 0;
                 !result.Success
                     && attempt < TransientLockBackoff.Length
                     && result.Diagnostics.Contains(TransientLockDiagnostic)
                     && !cancellationToken.IsCancellationRequested;
                 attempt++)
            {
                _logger.LogInformation(
                    "UMBFY Starter Kit schema: the database was busy after {Created} item(s); resuming in {Delay}",
                    result.Created.Count,
                    TransientLockBackoff[attempt]);
                await Task.Delay(TransientLockBackoff[attempt], cancellationToken).ConfigureAwait(false);
                result = await EnsureInstalledCoreAsync(cancellationToken).ConfigureAwait(false);
            }

            // A save refused as stale left its step undone: repeat the run (every step is additive), now with
            // fresh copies.
            for (int attempt = 0;
                 result.Diagnostics.Contains(StaleCopyDiagnostic)
                     && attempt < StaleCopyRetries
                     && !cancellationToken.IsCancellationRequested;
                 attempt++)
            {
                _logger.LogInformation("UMBFY Starter Kit schema: repeating the run after an out-of-date copy was not saved");
                InvalidateContentTypeCaches();
                result = await EnsureInstalledCoreAsync(cancellationToken).ConfigureAwait(false);
            }

            return result;
        }
        finally
        {
            InstallGate.Release();
        }
    }

    private async Task<ComponentSchemaInstallationResult> EnsureInstalledCoreAsync(
        CancellationToken cancellationToken)
    {
        List<string> created = [];
        List<string> skipped = [];
        List<string> diagnostics = [];
        _staleCopyRefused = false;

        try
        {
            await _folders.EnsureFoldersAsync(created, skipped, diagnostics, cancellationToken)
                .ConfigureAwait(false);

            StarterKitDataTypeSet dts = await _dataTypes
                .EnsureDataTypesAsync(created, skipped, diagnostics, cancellationToken)
                .ConfigureAwait(false);
            dts.VariantPickers = await EnsureVariantPickersAsync(created, skipped, cancellationToken).ConfigureAwait(false);

            // Shared items first (Block List allowed types)
            await EnsureButtonElementAsync(dts, created, skipped, cancellationToken).ConfigureAwait(false);
            await EnsureSharedItemsAsync(dts, created, skipped, cancellationToken).ConfigureAwait(false);

            IDataType buttonGroup = await _dataTypes.EnsureBlockListAsync(
                    ComponentSchemaAliases.ButtonGroupDataTypeKey,
                    StarterKitDataTypeCatalog.ButtonGroupName,
                    ComponentSchemaAliases.ButtonElementKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            // Upgrade pricing plans with structured Button Group once the data type exists.
            await EnsureElementAsync(
                    ComponentSchemaAliases.PricingPlanKey,
                    ComponentSchemaAliases.PricingPlan,
                    "UMBFY Pricing Plan",
                    "Typed pricing plan (no payment secrets).",
                    "icon-bill",
                    SchemaFolderCatalog.DocSharedItemsKey,
                    [
                        FullWidthProp("buttons", "Buttons", buttonGroup, "content", "Content", 8, "Call-to-action buttons for this plan."),
                    ],
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType featureItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.FeatureItemsKey,
                    StarterKitDataTypeCatalog.FeatureItemsName,
                    ComponentSchemaAliases.FeatureItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType cardItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.CardItemsKey,
                    StarterKitDataTypeCatalog.CardItemsName,
                    ComponentSchemaAliases.CardItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType faqItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.FaqItemsKey,
                    StarterKitDataTypeCatalog.FaqItemsName,
                    ComponentSchemaAliases.FaqItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType testimonialItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.TestimonialItemsKey,
                    StarterKitDataTypeCatalog.TestimonialItemsName,
                    ComponentSchemaAliases.TestimonialItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType statisticItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.StatisticItemsKey,
                    StarterKitDataTypeCatalog.StatisticItemsName,
                    ComponentSchemaAliases.StatisticItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType logoItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.LogoItemsKey,
                    StarterKitDataTypeCatalog.LogoItemsName,
                    ComponentSchemaAliases.LogoItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType pricingPlans = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.PricingPlansKey,
                    StarterKitDataTypeCatalog.PricingPlansName,
                    ComponentSchemaAliases.PricingPlanKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType galleryItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.GalleryItemsKey,
                    StarterKitDataTypeCatalog.GalleryItemsName,
                    ComponentSchemaAliases.GalleryItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType tabItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.TabItemsKey,
                    StarterKitDataTypeCatalog.TabItemsName,
                    ComponentSchemaAliases.TabItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType teamMembers = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.TeamMembersKey,
                    StarterKitDataTypeCatalog.TeamMembersName,
                    ComponentSchemaAliases.TeamMemberKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType stepItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.StepItemsKey,
                    StarterKitDataTypeCatalog.StepItemsName,
                    ComponentSchemaAliases.StepItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType scheduleSessions = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.ScheduleSessionsKey,
                    StarterKitDataTypeCatalog.ScheduleSessionsName,
                    ComponentSchemaAliases.ScheduleSessionKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType caseStudyItems = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.CaseStudyItemsKey,
                    StarterKitDataTypeCatalog.CaseStudyItemsName,
                    ComponentSchemaAliases.CaseStudyItemKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            IDataType socialLinks = await _dataTypes.EnsureBlockListAsync(
                    StarterKitDataTypeCatalog.SocialLinksKey,
                    StarterKitDataTypeCatalog.SocialLinksName,
                    ComponentSchemaAliases.SocialLinkKey,
                    SchemaFolderCatalog.DtLinksButtonsKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            await EnsureTextSectionAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);
            await EnsureHeroAsync(dts, buttonGroup, created, skipped, cancellationToken).ConfigureAwait(false);
            await EnsureMarketingComponentsAsync(
                    dts,
                    buttonGroup,
                    featureItems,
                    cardItems,
                    faqItems,
                    testimonialItems,
                    statisticItems,
                    logoItems,
                    pricingPlans,
                    galleryItems,
                    tabItems,
                    teamMembers,
                    stepItems,
                    scheduleSessions,
                    caseStudyItems,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            if (InqivoFormIntegration.IsAvailable(_viewComponents) && dts.VariantPickers.ContainsKey(ComponentSchemaAliases.InqivoFormSettingsKey))
            {
                await EnsureInqivoFormAsync(dts, created, skipped, cancellationToken).ConfigureAwait(false);
            }

            await EnsureElementCompositionsAsync(dts, buttonGroup, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            await EnsureVisualEditorsFullWidthAsync(created, cancellationToken).ConfigureAwait(false);

            // Created empty here; EnsureSiteBuilderAsync reconciles the blocks from BlockGridLayout.
            IDataType blockGrid = await _dataTypes.EnsureBlockGridAsync(
                    SchemaFolderCatalog.DtPageBuilderKey,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            await EnsureSiteBuilderAsync(dts, buttonGroup, socialLinks, blockGrid, created, skipped, diagnostics, cancellationToken)
                .ConfigureAwait(false);

            // 0.105: last, after every step that places Content fields: Intro, Content and Outro groups.
            await ArrangeContentGroupsAsync(created, cancellationToken).ConfigureAwait(false);

            // 0.106 (ADR-0023): opt-in, and only ever turned on.
            if (_options.Value.Multilingual.Enabled)
            {
                await EnsureCultureVariationAsync(created, diagnostics, cancellationToken).ConfigureAwait(false);
            }

            if (_options.Value.InstallDemoDocumentTypes)
            {
                await EnsureDemoDocumentTypeAsync(
                        ComponentSchemaAliases.DemoDocumentTypeKey,
                        ComponentSchemaAliases.DemoDocumentType,
                        "UMBFY SK-05 Demo Page",
                        "Disposable demo page for Starter Kit component framework validation.",
                        blockGrid,
                        created,
                        skipped,
                        cancellationToken)
                    .ConfigureAwait(false);

                await EnsureDemoDocumentTypeAsync(
                        ComponentSchemaAliases.DemoSk06DocumentTypeKey,
                        ComponentSchemaAliases.DemoSk06DocumentType,
                        "UMBFY SK-06 Foundation Demo Page",
                        "Disposable demo page for Header/Hero/Footer foundation validation.",
                        blockGrid,
                        created,
                        skipped,
                        cancellationToken)
                    .ConfigureAwait(false);

                await EnsureDemoDocumentTypeAsync(
                        ComponentSchemaAliases.DemoSk07DocumentTypeKey,
                        ComponentSchemaAliases.DemoSk07DocumentType,
                        "UMBFY SK-07 Marketing Demo Page",
                        "Disposable demo page for Feature Grid, CTA, and marketing Block Grid validation.",
                        blockGrid,
                        created,
                        skipped,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                diagnostics.Add("demo-document-types:skipped");
            }

            // 0.106: a picture for every item a block holds, after every step that creates or rebuilds a Block List.
            foreach (Guid listKey in BlockListThumbnails.All.Select(x => x.DataType).Distinct())
            {
                await _dataTypes.EnsureBlockListThumbnailsAsync(listKey, created, cancellationToken).ConfigureAwait(false);
            }

            // SK-10: remove what earlier versions installed but nothing renders (only when unused).
            await _retirement.RetireAsync(created, diagnostics, cancellationToken).ConfigureAwait(false);

            IReadOnlyList<string> validation = await _validator.ValidateAsync(cancellationToken).ConfigureAwait(false);
            diagnostics.AddRange(validation.Select(v => "validate:" + v));
            diagnostics.Add("schema-version:" + ComponentSchemaAliases.SchemaInstallerVersion);
            diagnostics.Add("legacy-aliases-preserved:" + string.Join(",", LegacyPropertyValueAdapters.InventoryLegacyAliases()));
            if (_staleCopyRefused)
            {
                // Not finished: a step's save was refused. Not stamped as done, so a later start repeats it too.
                diagnostics.Add(StaleCopyDiagnostic);
            }

            return new ComponentSchemaInstallationResult(
                !_staleCopyRefused,
                ComponentSchemaAliases.SchemaInstallerVersion,
                created,
                skipped,
                diagnostics);
        }
        catch (Exception ex)
        {
            if (ex is OperationCanceledException)
            {
                // Every step is idempotent and the stamp is written only after a full run, so a stopped run resumes
                // where it left off on the next start; it is not a failure of the schema.
                _logger.LogWarning(
                    "SK-07 schema installation stopped before it finished (the application is shutting down); it resumes on the next start. created={Created} skipped={Skipped}",
                    created.Count,
                    skipped.Count);
            }
            else
            {
                _logger.LogError(ex, "SK-07 schema architecture installation failed");
            }

            diagnostics.Add(
                "error=" + ex.GetType().FullName +
                "; message=" + Truncate(ex.Message, 240) +
                "; created=" + created.Count +
                "; skipped=" + skipped.Count);
            if (IsTransientDatabaseLock(ex))
            {
                diagnostics.Add(TransientLockDiagnostic);
            }

            return new ComponentSchemaInstallationResult(
                false,
                ComponentSchemaAliases.SchemaInstallerVersion,
                created,
                skipped,
                diagnostics);
        }
    }

    /// <summary>
    /// True when the failure is the database saying it is busy rather than anything wrong with the schema:
    /// SQLite's locked database, SQL Server's deadlock or lock timeout. Matched on the message so the package
    /// keeps no reference to a database provider.
    /// </summary>
    public static bool IsTransientDatabaseLock(Exception? exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            string message = current.Message;
            if (message.Contains("database is locked", StringComparison.OrdinalIgnoreCase)
                || message.Contains("database table is locked", StringComparison.OrdinalIgnoreCase)
                || message.Contains("deadlock", StringComparison.OrdinalIgnoreCase)
                || message.Contains("Timeout expired", StringComparison.OrdinalIgnoreCase)
                || message.Contains("Lock request time out", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private async Task EnsureButtonElementAsync(
        StarterKitDataTypeSet dts,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                ComponentSchemaAliases.ButtonElementKey,
                ComponentSchemaAliases.Button,
                "UMBFY Button",
                "Reusable button element for button groups.",
                "icon-link",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("link", "Link", dts.SingleLink, "content", "Content", 0, "Internal, external, or media link (max 1)."),
                    Prop("accessibleLabel", "Accessible Label", dts.TextBox, "content", "Content", 1, "Optional override when the link name is insufficient."),
                    Prop("label", "Label (legacy)", dts.TextBox, "advanced", "Advanced", 90, "Legacy text label. Prefer Link name.", isLegacy: true),
                    Prop("url", "URL (legacy)", dts.TextBox, "advanced", "Advanced", 91, "Legacy URL field. Prefer Link.", isLegacy: true),
                    Prop("styleVariant", "Style", dts.ButtonStyle, "appearance", "Appearance", 0),
                    Prop("size", "Size", dts.ButtonSize, "appearance", "Appearance", 2),
                    Prop("shape", "Shape", dts.ButtonShape, "appearance", "Appearance", 3),
                    Prop("iconKey", "Icon", dts.TextBox, "appearance", "Appearance", 4),
                    Prop("iconPosition", "Icon Position", dts.IconPosition, "appearance", "Appearance", 5),
                    Prop("tracking", "Tracking Settings", dts.Tracking, "tracking", "Tracking", 0),
                    Prop("interactionId", "Interaction Id", dts.TextBox, "advanced", "Advanced", 0),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task EnsureSharedItemsAsync(
        StarterKitDataTypeSet dts,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                ComponentSchemaAliases.FeatureItemKey,
                ComponentSchemaAliases.FeatureItem,
                "UMBFY Feature Item",
                "Reorderable feature / icon-list item.",
                "icon-checkbox",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("title", "Title", dts.TextBox, "content", "Content", 0),
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("iconKey", "Icon Key", dts.TextBox, "content", "Content", 2),
                    Prop("link", "Link", dts.SingleLink, "content", "Content", 3),
                    Prop("badge", "Badge", dts.TextBox, "content", "Content", 4),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.CardItemKey,
                ComponentSchemaAliases.CardItem,
                "UMBFY Card Item",
                "Card grid item.",
                "icon-thumbnail-list",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("title", "Title", dts.TextBox, "content", "Content", 0),
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("eyebrow", "Eyebrow", dts.TextBox, "content", "Content", 2),
                    Prop("badge", "Badge", dts.TextBox, "content", "Content", 3),
                    Prop("image", "Image", dts.SingleImage, "content", "Content", 4),
                    Prop("link", "Link", dts.SingleLink, "content", "Content", 5),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.FaqItemKey,
                ComponentSchemaAliases.FaqItem,
                "UMBFY FAQ Item",
                "FAQ question and answer.",
                "icon-help-alt",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("question", "Question", dts.TextBox, "content", "Content", 0),
                    Prop("answer", "Answer", dts.RichText, "content", "Content", 1),
                    Prop("anchorId", "Anchor Id", dts.TextBox, "advanced", "Advanced", 0),
                    Prop("initiallyOpen", "Initially Open", dts.TrueFalse, "content", "Content", 2),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.TestimonialItemKey,
                ComponentSchemaAliases.TestimonialItem,
                "UMBFY Testimonial Item",
                "Use only factual, permission-based quotes.",
                "icon-chat",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("quote", "Quote", dts.Description, "content", "Content", 0),
                    Prop("authorName", "Author", dts.TextBox, "content", "Content", 1),
                    Prop("role", "Role", dts.TextBox, "content", "Content", 2),
                    Prop("organization", "Organization", dts.TextBox, "content", "Content", 3),
                    Prop("avatar", "Avatar", dts.SingleImage, "content", "Content", 4),
                    Prop("rating", "Rating", dts.Integer, "content", "Content", 5),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.StatisticItemKey,
                ComponentSchemaAliases.StatisticItem,
                "UMBFY Statistic Item",
                "Statistic / counter item.",
                "icon-chart",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("value", "Value", dts.Decimal, "content", "Content", 0),
                    Prop("prefix", "Prefix", dts.TextBox, "content", "Content", 1),
                    Prop("suffix", "Suffix", dts.TextBox, "content", "Content", 2),
                    Prop("label", "Label", dts.TextBox, "content", "Content", 3),
                    FullWidthProp("description", "Description", dts.TextBox, "content", "Content", 4),
                    Prop("displayText", "Display Text", dts.TextBox, "content", "Content", 5),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.LogoItemKey,
                ComponentSchemaAliases.LogoItem,
                "UMBFY Logo Item",
                "Logo cloud entry — do not use third-party logos without permission.",
                "icon-picture",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("brandName", "Brand Name", dts.TextBox, "content", "Content", 0),
                    Prop("logo", "Logo", dts.LogoMedia, "content", "Content", 1),
                    Prop("altText", "Alt Text", dts.TextBox, "content", "Content", 2),
                    Prop("link", "Link", dts.SingleLink, "content", "Content", 3),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.PricingPlanKey,
                ComponentSchemaAliases.PricingPlan,
                "UMBFY Pricing Plan",
                "Typed pricing plan (no payment secrets).",
                "icon-bill",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("name", "Plan Name", dts.TextBox, "content", "Content", 0),
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("price", "Price", dts.Decimal, "content", "Content", 2),
                    Prop("currencyCode", "Currency (ISO)", dts.TextBox, "content", "Content", 3),
                    Prop("billingPeriod", "Billing Period", dts.TextBox, "content", "Content", 4),
                    Prop("displayPriceText", "Display Price Text", dts.TextBox, "content", "Content", 5),
                    Prop("highlighted", "Highlighted", dts.TrueFalse, "content", "Content", 6),
                    Prop("badge", "Badge", dts.TextBox, "content", "Content", 7),
                    Prop("yearlyPrice", "Yearly Price", dts.Decimal, "content", "Content", 10),
                    Prop("yearlyBillingPeriod", "Yearly Billing Period", dts.TextBox, "content", "Content", 11),
                    // buttons added earlier once Button Group DT exists (see EnsureInstalledCoreAsync).
                    Prop("featuresJson", "Features (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                    Prop("buttonsJson", "Buttons (legacy)", dts.TextArea, "advanced", "Advanced", 91, isLegacy: true),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.GalleryItemKey,
                ComponentSchemaAliases.GalleryItem,
                "UMBFY Gallery Item",
                "Gallery image item.",
                "icon-picture",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("image", "Image", dts.SingleImage, "content", "Content", 0),
                    Prop("altText", "Alt Text", dts.TextBox, "content", "Content", 1),
                    Prop("caption", "Caption", dts.TextBox, "content", "Content", 2),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.TabItemKey,
                ComponentSchemaAliases.TabItem,
                "UMBFY Tab Item",
                "Tab panel item.",
                "icon-layout-list",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("label", "Label", dts.TextBox, "content", "Content", 0),
                    Prop("content", "Content", dts.RichText, "content", "Content", 1),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.TeamMemberKey,
                ComponentSchemaAliases.TeamMember,
                "UMBFY Team Member",
                "Team member with photo, name and role.",
                "icon-user",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("name", "Name", dts.TextBox, "content", "Content", 0),
                    Prop("role", "Role", dts.TextBox, "content", "Content", 1),
                    Prop("bio", "Bio", dts.Description, "content", "Content", 2),
                    Prop("photo", "Photo", dts.SingleImage, "content", "Content", 3),
                    Prop("photoAlt", "Photo Alt", dts.TextBox, "content", "Content", 4),
                    Prop("link", "Link", dts.SingleLink, "content", "Content", 5),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.StepItemKey,
                ComponentSchemaAliases.StepItem,
                "UMBFY Step",
                "Process step item.",
                "icon-navigation-horizontal",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("title", "Title", dts.TextBox, "content", "Content", 0),
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("stepLabel", "Step Label", dts.TextBox, "content", "Content", 2, "Optional number or short label (defaults to the step order)."),
                    Prop("iconKey", "Icon", dts.TextBox, "content", "Content", 3),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.ScheduleSessionKey,
                ComponentSchemaAliases.ScheduleSession,
                "UMBFY Schedule Session",
                "Agenda session with time and optional speaker.",
                "icon-calendar-alt",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("day", "Day", dts.TextBox, "content", "Content", 0, "Day label for grouping (e.g. Day one)."),
                    Prop("time", "Time", dts.TextBox, "content", "Content", 1, "Time range shown to visitors (e.g. 9:30 – 10:30)."),
                    Prop("title", "Title", dts.TextBox, "content", "Content", 2),
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 3),
                    Prop("speaker", "Speaker", dts.TextBox, "content", "Content", 4),
                    Prop("speakerPhoto", "Speaker Photo", dts.SingleImage, "content", "Content", 5),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.CaseStudyItemKey,
                ComponentSchemaAliases.CaseStudyItem,
                "UMBFY Case Study Item",
                "Portfolio / case study card.",
                "icon-picture",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("title", "Title", dts.TextBox, "content", "Content", 0),
                    Prop("summary", "Summary", dts.Description, "content", "Content", 1),
                    Prop("category", "Category", dts.TextBox, "content", "Content", 2),
                    Prop("client", "Client", dts.TextBox, "content", "Content", 3),
                    Prop("image", "Image", dts.SingleImage, "content", "Content", 4),
                    Prop("imageAlt", "Image Alt", dts.TextBox, "content", "Content", 5),
                    Prop("link", "Link", dts.SingleLink, "content", "Content", 6),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.SocialLinkKey,
                ComponentSchemaAliases.SocialLink,
                "UMBFY Social Link",
                "Social link item.",
                "icon-chat",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop("platformId", "Platform", dts.TextBox, "content", "Content", 0),
                    Prop("link", "Link", dts.SingleLink, "content", "Content", 1),
                    Prop("url", "URL (legacy)", dts.TextBox, "advanced", "Advanced", 90, isLegacy: true),
                    Prop("label", "Label", dts.TextBox, "content", "Content", 2),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureTextSectionAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                ComponentSchemaAliases.TextSectionContentKey,
                ComponentSchemaAliases.TextSectionContent,
                "UMBFY Text Section",
                "Text section content element.",
                "icon-article",
                SchemaFolderCatalog.DocContentTextKey,
                [
                    // heading + buttons: umbfyBlockHeading / umbfyBlockActions compositions (v13).
                    Prop("introduction", "Introduction", dts.Description, "content", "Content", 1),
                    FullWidthProp("body", "Body", dts.RichText, "content", "Content", 2, "Formatted text (TipTap). Links, lists, headings and basic formatting are allowed."),
                    Prop("buttonsJson", "Buttons (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.TextSectionSettingsKey,
                ComponentSchemaAliases.TextSectionSettings,
                "UMBFY Text Section Settings",
                "Text section appearance settings.",
                "icon-settings",
                SchemaFolderCatalog.DocComponentSettingsKey,
                AppearanceProps(dts, ComponentSchemaAliases.TextSectionSettingsKey, includeTypography: true),
                created, skipped, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureHeroAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                ComponentSchemaAliases.HeroContentKey,
                ComponentSchemaAliases.HeroContent,
                "UMBFY Hero",
                "Hero section content.",
                "icon-picture",
                SchemaFolderCatalog.DocHeroesKey,
                [
                    // heading + buttons: umbfyBlockHeading / umbfyBlockActions compositions (v13).
                    FullWidthProp("description", "Description", dts.RichText, "content", "Content", 1, "Short supporting copy. Links and basic formatting are allowed."),
                    Prop("supportingText", "Supporting Text", dts.Description, "content", "Content", 2),
                    FullWidthProp("mediaSource", "Media", dts.MediaSource, "content", "Content", 3, "Image, video file, YouTube or Vimeo. One media item. For several, use the Hero Slider block."),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("media", "Media image (legacy)", dts.SingleImage, "advanced", "Advanced", 87, isLegacy: true),
                    Prop("mediaAlt", "Media Alt (legacy)", dts.TextBox, "advanced", "Advanced", 88, isLegacy: true),
                    Prop("videoUrl", "Video URL (legacy)", dts.TextBox, "advanced", "Advanced", 89, "Site-relative .mp4/.webm or legacy URL.", isLegacy: true),
                    Prop("headingLevel", "Heading Level (legacy)", dts.HeadingLevel, "advanced", "Advanced", 90, isLegacy: true),
                    Prop("mediaUrl", "Media URL (legacy)", dts.TextBox, "advanced", "Advanced", 90, isLegacy: true),
                    Prop("buttonsJson", "Buttons (legacy)", dts.TextArea, "advanced", "Advanced", 91, isLegacy: true),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);

        await EnsureElementAsync(
                ComponentSchemaAliases.HeroSettingsKey,
                ComponentSchemaAliases.HeroSettings,
                "UMBFY Hero Settings",
                "Hero appearance settings.",
                "icon-settings",
                SchemaFolderCatalog.DocComponentSettingsKey,
                [
                    // background / spacing / responsive: umbfyBlockChrome composition (v13).
                    // Overlay strength: Style → Background. Text Colour / Heading Style / Intro Text Style
                    // are retired on Hero (Heading Editor + Background cover look and contrast).
                    // 0.105: the Hero wrote its own tabs out by hand, so a fresh install put Alignment on Design
                    // while every upgraded site had it on Layout. Both now come from the shared maps.
                    Appearance("variant", dts.Variant(ComponentSchemaAliases.HeroSettingsKey)),
                    Prop("heroHeight", "Height", dts.HeroHeight, "layout", "Layout", SettingsOrder["heroHeight"],
                        "Small, Medium, Large, or Fit to viewport. With Card / Elevated / Inverted this sizes the floating panel; otherwise the full section band."),
                    Prop("backgroundToken", "Background Token (legacy)", dts.TextBox, "advanced", "Advanced", 90, isLegacy: true),
                    Appearance("alignment", dts.Layout),
                ],
                created, skipped, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureMarketingComponentsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        IDataType featureItems,
        IDataType cardItems,
        IDataType faqItems,
        IDataType testimonialItems,
        IDataType statisticItems,
        IDataType logoItems,
        IDataType pricingPlans,
        IDataType galleryItems,
        IDataType tabItems,
        IDataType teamMembers,
        IDataType stepItems,
        IDataType scheduleSessions,
        IDataType caseStudyItems,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureSectionPairAsync(
                ComponentSchemaAliases.FeatureGridContentKey,
                ComponentSchemaAliases.FeatureGridContent,
                "UMBFY Feature Grid",
                "Feature grid section.",
                "icon-grid",
                SchemaFolderCatalog.DocFeaturesKey,
                ComponentSchemaAliases.FeatureGridSettingsKey,
                ComponentSchemaAliases.FeatureGridSettings,
                "UMBFY Feature Grid Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("columns", "Columns", dts.Integer, "content", "Content", 2),
                    Prop("items", "Items", featureItems, "items", "Items", 0),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                    Prop("buttonsJson", "Buttons (legacy)", dts.TextArea, "advanced", "Advanced", 91, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.FeatureGridSettingsKey, includeGap: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.CardGridContentKey,
                ComponentSchemaAliases.CardGridContent,
                "UMBFY Card Grid",
                "Card grid section.",
                "icon-thumbnail-list",
                SchemaFolderCatalog.DocCardsKey,
                ComponentSchemaAliases.CardGridSettingsKey,
                ComponentSchemaAliases.CardGridSettings,
                "UMBFY Card Grid Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("columns", "Columns", dts.Integer, "content", "Content", 2),
                    Prop("items", "Items", cardItems, "items", "Items", 0),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                [
                    FullWidthProp("variant", "Variant", dts.Variant(ComponentSchemaAliases.CardGridSettingsKey), "appearance", "Appearance", 0),
                    Prop("backgroundToken", "Background Token (legacy)", dts.TextBox, "advanced", "Advanced", 90, isLegacy: true),
                    FullWidthProp("gap", "Gap", dts.Spacing, "appearance", "Appearance", 2),
                ],
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.ContentMediaContentKey,
                ComponentSchemaAliases.ContentMediaContent,
                "UMBFY Content + Media",
                "Content and media split section.",
                "icon-picture",
                SchemaFolderCatalog.DocContentTextKey,
                ComponentSchemaAliases.ContentMediaSettingsKey,
                ComponentSchemaAliases.ContentMediaSettings,
                "UMBFY Content + Media Settings",
                [
                    FullWidthProp("body", "Body", dts.RichText, "content", "Content", 1, "Formatted text (TipTap). Links, lists, headings and basic formatting are allowed."),
                    Prop("media", "Media", dts.SingleImage, "content", "Content", 2),
                    Prop("mediaAlt", "Media Alt", dts.TextBox, "content", "Content", 3),
                    FullWidthProp(SiteBuilder.SiteBuilderAliases.ContentMediaVideo, "Video", dts.MediaSource, "content", "Content", 4, "Optional: a video file, YouTube or Vimeo shown instead of the image. The image (or the video's own poster) is shown until it plays."),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("buttonsJson", "Buttons (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                [
                    FullWidthProp("variant", "Variant", dts.Variant(ComponentSchemaAliases.ContentMediaSettingsKey), "appearance", "Appearance", 0),
                    Prop("backgroundToken", "Background Token (legacy)", dts.TextBox, "advanced", "Advanced", 90, isLegacy: true),
                    Prop("mediaWidth", "Media Width", dts.ContainerWidth, "appearance", "Appearance", 2),
                ],
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.CtaBannerContentKey,
                ComponentSchemaAliases.CtaBannerContent,
                "UMBFY CTA Banner",
                "Conversion CTA with Button Group.",
                "icon-trophy",
                SchemaFolderCatalog.DocConversionKey,
                ComponentSchemaAliases.CtaBannerSettingsKey,
                ComponentSchemaAliases.CtaBannerSettings,
                "UMBFY CTA Banner Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("media", "Media", dts.SingleImage, "content", "Content", 2),
                    Prop("mediaAlt", "Media Alt", dts.TextBox, "content", "Content", 3),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("buttonsJson", "Buttons (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.CtaBannerSettingsKey),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.FaqContentKey,
                ComponentSchemaAliases.FaqContent,
                "UMBFY FAQ Accordion",
                "FAQ accordion section.",
                "icon-help-alt",
                SchemaFolderCatalog.DocInteractiveKey,
                ComponentSchemaAliases.FaqSettingsKey,
                ComponentSchemaAliases.FaqSettings,
                "UMBFY FAQ Settings",
                [
                    Prop("introduction", "Introduction", dts.Description, "content", "Content", 1),
                    Prop("allowMultipleOpen", "Allow Multiple Open", dts.TrueFalse, "content", "Content", 2),
                    Prop("items", "Items", faqItems, "items", "Items", 0),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.FaqSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.TestimonialsContentKey,
                ComponentSchemaAliases.TestimonialsContent,
                "UMBFY Testimonials",
                "Testimonials section.",
                "icon-chat",
                SchemaFolderCatalog.DocSocialProofKey,
                ComponentSchemaAliases.TestimonialsSettingsKey,
                ComponentSchemaAliases.TestimonialsSettings,
                "UMBFY Testimonials Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("items", "Items", testimonialItems, "items", "Items", 0),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.TestimonialsSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.StatisticsContentKey,
                ComponentSchemaAliases.StatisticsContent,
                "UMBFY Statistics",
                "Statistics section.",
                "icon-chart",
                SchemaFolderCatalog.DocSocialProofKey,
                ComponentSchemaAliases.StatisticsSettingsKey,
                ComponentSchemaAliases.StatisticsSettings,
                "UMBFY Statistics Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("items", "Items", statisticItems, "items", "Items", 0),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.StatisticsSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.LogoCloudContentKey,
                ComponentSchemaAliases.LogoCloudContent,
                "UMBFY Logo Cloud",
                "Logo cloud section.",
                "icon-pictures-alt-2",
                SchemaFolderCatalog.DocSocialProofKey,
                ComponentSchemaAliases.LogoCloudSettingsKey,
                ComponentSchemaAliases.LogoCloudSettings,
                "UMBFY Logo Cloud Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("items", "Items", logoItems, "items", "Items", 0),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.LogoCloudSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.PricingContentKey,
                ComponentSchemaAliases.PricingContent,
                "UMBFY Pricing Table",
                "Pricing table section.",
                "icon-bill",
                SchemaFolderCatalog.DocConversionKey,
                ComponentSchemaAliases.PricingSettingsKey,
                ComponentSchemaAliases.PricingSettings,
                "UMBFY Pricing Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("plans", "Plans", pricingPlans, "items", "Items", 0),
                    Prop("monthlyLabel", "Monthly Label", dts.TextBox, "items", "Items", 1),
                    Prop("yearlyLabel", "Yearly Label", dts.TextBox, "items", "Items", 2),
                    Prop("yearlyNote", "Yearly Note", dts.TextBox, "items", "Items", 3),
                    Prop("startOnYearly", "Start on Yearly", dts.TrueFalse, "items", "Items", 4),
                    Prop("plansJson", "Plans (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.PricingSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.ImageGalleryContentKey,
                ComponentSchemaAliases.ImageGalleryContent,
                "UMBFY Image Gallery",
                "Image gallery section.",
                "icon-pictures-alt",
                SchemaFolderCatalog.DocMediaKey,
                ComponentSchemaAliases.ImageGallerySettingsKey,
                ComponentSchemaAliases.ImageGallerySettings,
                "UMBFY Image Gallery Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("enableLightbox", GalleryZoomName, dts.TrueFalse, "content", "Content", 2, GalleryZoomDescription),
                    Prop("items", "Items", galleryItems, "items", "Items", 0),
                    Prop("images", "Images", dts.MultipleImages, "items", "Items", 1),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.ImageGallerySettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        // The feed's buttons, Image Shape and on-by-default switches are added with the design fields (EnsureInstagramFieldsAsync).
        await EnsureSectionPairAsync(
                ComponentSchemaAliases.InstagramFeedContentKey,
                ComponentSchemaAliases.InstagramFeedContent,
                "UMBFY Instagram Feed",
                "Authorized Instagram posts and Reels, or curated public post URLs.",
                "icon-picture",
                SchemaFolderCatalog.DocMediaKey,
                ComponentSchemaAliases.InstagramFeedSettingsKey,
                ComponentSchemaAliases.InstagramFeedSettings,
                "UMBFY Instagram Feed Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("connectionId", "Connection Id", dts.TextBox, "content", "Content", 2,
                        "Website Settings › Instagram connection id. Leave empty to use curated post URLs only."),
                    Prop("instagramUsername", "Instagram Username", dts.TextBox, "content", "Content", 3,
                        "Used for the Follow button (without @)."),
                    Prop("maxPosts", "Number of posts", dts.Integer, "content", "Content", 4, "1 to 24. Empty shows 9."),
                    Prop("showCaptions", "Show captions", dts.TrueFalse, "content", "Content", 5),
                    Prop("showInstagramIcon", "Show Instagram icon", dts.TrueFalse, "content", "Content", 6),
                    Prop("showReels", "Show Reels", dts.TrueFalse, "content", "Content", 7),
                    Prop("showFollowButton", "Show Follow button", dts.TrueFalse, "content", "Content", 8),
                    Prop("manualPostUrls", "Curated post URLs", dts.TextArea, "content", "Content", 9,
                        "One https://www.instagram.com/p/… or /reel/… URL per line. Not an automatic public feed."),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.InstagramFeedSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.IconListContentKey,
                ComponentSchemaAliases.IconListContent,
                "UMBFY Icon List",
                "Icon list section.",
                "icon-checkbox",
                SchemaFolderCatalog.DocFeaturesKey,
                ComponentSchemaAliases.IconListSettingsKey,
                ComponentSchemaAliases.IconListSettings,
                "UMBFY Icon List Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("items", "Items", featureItems, "items", "Items", 0),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.IconListSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.RelatedContentKey,
                ComponentSchemaAliases.RelatedContent,
                "UMBFY Related Content",
                "Bounded related content cards.",
                "icon-link",
                SchemaFolderCatalog.DocCardsKey,
                ComponentSchemaAliases.RelatedContentSettingsKey,
                ComponentSchemaAliases.RelatedContentSettings,
                "UMBFY Related Content Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("maxItems", "Max Items", dts.Integer, "content", "Content", 2),
                    Prop("content", "Content", dts.RelatedContent, "items", "Items", 0),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.RelatedContentSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.VideoEmbedContentKey,
                ComponentSchemaAliases.VideoEmbedContent,
                "UMBFY Video Embed",
                "Allow-listed video embed (no arbitrary iframe HTML).",
                "icon-video",
                SchemaFolderCatalog.DocMediaKey,
                ComponentSchemaAliases.VideoEmbedSettingsKey,
                ComponentSchemaAliases.VideoEmbedSettings,
                "UMBFY Video Embed Settings",
                [
                    Prop("sourceUrl", "Source URL", dts.TextBox, "content", "Content", 1, "YouTube or Vimeo URL only."),
                    Prop("poster", "Poster", dts.SingleImage, "content", "Content", 2),
                    Prop("caption", "Caption", dts.TextBox, "content", "Content", 3),
                    Prop("aspectRatio", "Aspect Ratio", dts.TextBox, "content", "Content", 4),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.VideoEmbedSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.TabsContentKey,
                ComponentSchemaAliases.TabsContent,
                "UMBFY Tabs",
                "Accessible tabs section.",
                "icon-layout-list",
                SchemaFolderCatalog.DocInteractiveKey,
                ComponentSchemaAliases.TabsSettingsKey,
                ComponentSchemaAliases.TabsSettings,
                "UMBFY Tabs Settings",
                [
                    Prop("defaultActiveIndex", "Default Active Index", dts.Integer, "content", "Content", 1),
                    Prop("items", "Items", tabItems, "items", "Items", 0),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.TabsSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.TeamContentKey,
                ComponentSchemaAliases.TeamContent,
                "UMBFY Team",
                "Team / people section.",
                "icon-users",
                SchemaFolderCatalog.DocSocialProofKey,
                ComponentSchemaAliases.TeamSettingsKey,
                ComponentSchemaAliases.TeamSettings,
                "UMBFY Team Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("columns", "Columns", dts.Integer, "content", "Content", 2),
                    Prop("items", "Members", teamMembers, "items", "Items", 0),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.TeamSettingsKey, includeGap: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.ProcessContentKey,
                ComponentSchemaAliases.ProcessContent,
                "UMBFY Process",
                "Numbered process / how-it-works steps.",
                "icon-ordered-list",
                SchemaFolderCatalog.DocFeaturesKey,
                ComponentSchemaAliases.ProcessSettingsKey,
                ComponentSchemaAliases.ProcessSettings,
                "UMBFY Process Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("items", "Steps", stepItems, "items", "Items", 0),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.ProcessSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.CountdownContentKey,
                ComponentSchemaAliases.CountdownContent,
                "UMBFY Countdown",
                "Live countdown to a date and time.",
                "icon-timer",
                SchemaFolderCatalog.DocConversionKey,
                ComponentSchemaAliases.CountdownSettingsKey,
                ComponentSchemaAliases.CountdownSettings,
                "UMBFY Countdown Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("targetDate", "Target date", dts.TextBox, "content", "Content", 2, "Date, time and time zone the timer counts down to. Without one no timer shows."),
                    Prop("expiredMessage", "Expired message", dts.TextBox, "content", "Content", 3),
                    Prop("daysLabel", "Days label", dts.TextBox, "content", "Content", 4),
                    Prop("hoursLabel", "Hours label", dts.TextBox, "content", "Content", 5),
                    Prop("minutesLabel", "Minutes label", dts.TextBox, "content", "Content", 6),
                    Prop("secondsLabel", "Seconds label", dts.TextBox, "content", "Content", 7),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.CountdownSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.ScheduleContentKey,
                ComponentSchemaAliases.ScheduleContent,
                "UMBFY Schedule",
                "Event agenda / schedule.",
                "icon-calendar-alt",
                SchemaFolderCatalog.DocContentTextKey,
                ComponentSchemaAliases.ScheduleSettingsKey,
                ComponentSchemaAliases.ScheduleSettings,
                "UMBFY Schedule Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("items", "Sessions", scheduleSessions, "items", "Items", 0),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.ScheduleSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.CaseStudyContentKey,
                ComponentSchemaAliases.CaseStudyContent,
                "UMBFY Case Studies",
                "Portfolio / case study grid.",
                "icon-picture",
                SchemaFolderCatalog.DocCardsKey,
                ComponentSchemaAliases.CaseStudySettingsKey,
                ComponentSchemaAliases.CaseStudySettings,
                "UMBFY Case Studies Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("columns", "Columns", dts.Integer, "content", "Content", 2),
                    Prop("items", "Projects", caseStudyItems, "items", "Items", 0),
                    Prop("eyebrow", "Eyebrow (legacy)", dts.TextBox, "advanced", "Advanced", 86, isLegacy: true),
                    Prop("itemsJson", "Items (legacy)", dts.TextArea, "advanced", "Advanced", 90, isLegacy: true),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.CaseStudySettingsKey, includeGap: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        // 0.96: the map's settings choices and buttons are added with the design fields (EnsureMapFieldsAsync).
        await EnsureSectionPairAsync(
                ComponentSchemaAliases.MapContentKey,
                ComponentSchemaAliases.MapContent,
                "UMBFY Map & Location",
                "An OpenStreetMap or Google map with address, contact details, opening hours and directions.",
                "icon-map-location",
                SchemaFolderCatalog.DocMediaKey,
                ComponentSchemaAliases.MapSettingsKey,
                ComponentSchemaAliases.MapSettings,
                "UMBFY Map & Location Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("locationName", "Location Name", dts.TextBox, "location", "Location", 0, MapLocationNameHelp),
                    Prop("address", "Address", dts.TextArea, "location", "Location", 1, MapAddressHelp),
                    Prop("coordinates", "Coordinates", dts.TextBox, "location", "Location", 2, MapCoordinatesHelp),
                    Prop("phone", "Phone", dts.TextBox, "location", "Location", 3, "Optional. Shown as a link that calls the number."),
                    Prop("email", "Email", dts.TextBox, "location", "Location", 4, "Optional. Shown as a link that writes an email."),
                    Prop("openingHours", "Opening Hours", dts.TextArea, "location", "Location", 5, MapHoursHelp),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.MapSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        // 0.97: the embed and code choices and buttons are added with the design fields (EnsureEmbedFieldsAsync).
        await EnsureSectionPairAsync(
                ComponentSchemaAliases.EmbedContentKey,
                ComponentSchemaAliases.EmbedContent,
                "UMBFY Safe Embed",
                "A widget, form or page from an approved provider, in a sandboxed frame.",
                "icon-code",
                SchemaFolderCatalog.DocMediaKey,
                ComponentSchemaAliases.EmbedSettingsKey,
                ComponentSchemaAliases.EmbedSettings,
                "UMBFY Safe Embed Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("embed", "Embed Address or Code", dts.TextArea, "content", "Content", 3, EmbedAddressHelp),
                    Prop("frameTitle", "Frame Title", dts.TextBox, "content", "Content", 4, EmbedTitleHelp),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.EmbedSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        // 0.101: the HTML Embed size and loading choices and buttons are added with the design fields (EnsureEmbedFieldsAsync).
        await EnsureSectionPairAsync(
                ComponentSchemaAliases.HtmlEmbedContentKey,
                ComponentSchemaAliases.HtmlEmbedContent,
                "UMBFY HTML Embed",
                "A provider's widget code, scripts included, in an isolated frame.",
                "icon-code",
                SchemaFolderCatalog.DocMediaKey,
                ComponentSchemaAliases.HtmlEmbedSettingsKey,
                ComponentSchemaAliases.HtmlEmbedSettings,
                "UMBFY HTML Embed Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("html", "HTML and Scripts", dts.TextArea, "content", "Content", 3, HtmlEmbedHelp),
                    Prop("frameTitle", "Frame Title", dts.TextBox, "content", "Content", 4, EmbedTitleHelp),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.HtmlEmbedSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        // 0.102: the Site Map depth, descriptions and buttons are added with the design fields (EnsureSiteMapFieldsAsync).
        await EnsureSectionPairAsync(
                ComponentSchemaAliases.SiteMapContentKey,
                ComponentSchemaAliases.SiteMapContent,
                "UMBFY Site Map",
                "The website's pages as a list of links for visitors (an HTML sitemap).",
                "icon-sitemap",
                SchemaFolderCatalog.DocContentTextKey,
                ComponentSchemaAliases.SiteMapSettingsKey,
                ComponentSchemaAliases.SiteMapSettings,
                "UMBFY Site Map Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("startPage", "Start Page", dts.RelatedContent, "content", "Content", 3, SiteMapStartHelp),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.SiteMapSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);

        await EnsureSectionPairAsync(
                ComponentSchemaAliases.CodeContentKey,
                ComponentSchemaAliases.CodeContent,
                "UMBFY Code Block",
                "Code shown as text with a copy button; never run.",
                "icon-brackets",
                SchemaFolderCatalog.DocContentTextKey,
                ComponentSchemaAliases.CodeSettingsKey,
                ComponentSchemaAliases.CodeSettings,
                "UMBFY Code Block Settings",
                [
                    FullWidthProp("description", "Description", dts.Description, "content", "Content", 1),
                    Prop("code", "Code", dts.TextArea, "content", "Content", 3, CodeHelp),
                    Prop("fileName", "File Name", dts.TextBox, "content", "Content", 5, "Optional, e.g. \"Program.cs\". Shown above the code."),
                    Prop("lineNumbers", "Line Numbers", dts.TrueFalse, "content", "Content", 6, "Number every line."),
                ],
                AppearanceProps(dts, ComponentSchemaAliases.CodeSettingsKey, minimal: true),
                dts,
                created,
                skipped,
                cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureSectionPairAsync(
        Guid contentKey,
        string contentAlias,
        string contentName,
        string contentDescription,
        string contentIcon,
        Guid contentFolder,
        Guid settingsKey,
        string settingsAlias,
        string settingsName,
        SchemaPropertyDefinition[] contentProps,
        SchemaPropertyDefinition[] settingsProps,
        StarterKitDataTypeSet dts,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        _ = dts;
        await EnsureElementAsync(
                contentKey,
                contentAlias,
                contentName,
                contentDescription,
                contentIcon,
                contentFolder,
                contentProps,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        await EnsureElementAsync(
                settingsKey,
                settingsAlias,
                settingsName,
                settingsName + " appearance.",
                "icon-settings",
                SchemaFolderCatalog.DocComponentSettingsKey,
                settingsProps,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static SchemaPropertyDefinition[] AppearanceProps(
        StarterKitDataTypeSet dts,
        Guid settingsKey,
        bool includeTypography = false,
        bool includeGap = false,
        bool minimal = false)
    {
        // background / spacing / responsive come from umbfyBlockChrome composition (v13).
        //
        // 0.105: the tab and the order of each field are read from SettingsTabOf and SettingsOrder, the same
        // two maps the upgrade reconciler uses. They were written out by hand here as well, and the two had
        // drifted: a fresh install put Alignment and Gap under Design, while every upgraded site had them
        // under Layout, so the same package showed two different backoffices. Deriving them means a field
        // can only ever be in one place, and the help below is the sentence an editor reads in both.
        List<SchemaPropertyDefinition> props =
        [
            Appearance("variant", dts.Variant(settingsKey)),
            Prop("backgroundToken", "Background Token (legacy)", dts.TextBox, "advanced", "Advanced", 90, isLegacy: true),
        ];

        if (!minimal)
        {
            // Text Colour retired — dark / image backgrounds use umbfy-on-dark auto-contrast.
            props.Add(Appearance("alignment", dts.Layout));
        }

        if (includeTypography)
        {
            props.Add(Appearance("typography", dts.Typography));
        }

        if (includeGap)
        {
            props.Add(Appearance("gap", dts.Spacing));
        }

        return props.ToArray();
    }

    /// <summary>
    /// The settings fields a block declares for itself. Their name and help come from
    /// <see cref="SettingsLabels"/>, which the installer also applies to every component's settings, and their
    /// tab and order from <see cref="SettingsTabOf"/> and <see cref="SettingsOrder"/> — so one field reads the
    /// same on every block, wherever it was declared. 0.105: the declarations said "Variant" and the labels
    /// said "Style", and whichever ran last decided what an editor saw.
    /// </summary>
    internal static readonly string[] AppearanceFields = ["variant", "alignment", "typography", "gap"];

    /// <summary>
    /// One settings field, on the tab and at the position the reconciler would give it. Appearance editors use
    /// label-on-top so the package's own property editors render full width.
    /// </summary>
    private static SchemaPropertyDefinition Appearance(string alias, IDataType dataType)
    {
        (string name, string help) = SettingsLabels[alias];
        string tab = SettingsTabOf[alias];
        return FullWidthProp(alias, name, dataType, tab, SettingsTabs.First(t => t.Alias == tab).Name, SettingsOrder[alias], help);
    }

    private async Task EnsureDemoDocumentTypeAsync(
        Guid key,
        string alias,
        string name,
        string description,
        IDataType blockGrid,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                key,
                alias,
                name,
                description,
                "icon-document",
                SchemaFolderCatalog.DocInternalKey,
                [
                    Prop(ComponentSchemaAliases.DemoBlockGridProperty, "Blocks", blockGrid, "content", "Content", 0),
                ],
                created,
                skipped,
                cancellationToken,
                isElement: false,
                allowedAsRoot: true)
            .ConfigureAwait(false);
    }

    private async Task<IContentType> EnsureElementAsync(
        Guid key,
        string alias,
        string name,
        string description,
        string icon,
        Guid folderKey,
        SchemaPropertyDefinition[] properties,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken,
        bool isElement = true,
        bool allowedAsRoot = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int parentId = await _folders.ResolveContentTypeFolderIdAsync(folderKey, cancellationToken)
            .ConfigureAwait(false);

        IContentType? existing = ResolveExistingContentType(key, alias);
        if (existing is not null)
        {
            return await EnsureExistingElementAsync(
                    existing,
                    key,
                    alias,
                    folderKey,
                    properties,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        var element = new ContentType(_shortStringHelper, parentId)
        {
            Key = key,
            Alias = alias,
            Name = name,
            Description = description,
            Icon = icon,
            IsElement = isElement,
            AllowedAsRoot = allowedAsRoot,
        };

        ApplyProperties(element, properties);

        try
        {
            Attempt<ContentTypeOperationStatus> result =
                await CreateTypeAsync(element).ConfigureAwait(false);
            if (!result.Success)
            {
                IContentType? raced = ResolveExistingContentType(key, alias);
                if (raced is not null)
                {
                    _logger.LogWarning(
                        "Create '{Alias}' returned {Status}; treating as existing (concurrent install).",
                        alias,
                        result.Result);
                    return await EnsureExistingElementAsync(
                            raced,
                            key,
                            alias,
                            folderKey,
                            properties,
                            created,
                            skipped,
                            cancellationToken)
                        .ConfigureAwait(false);
                }

                throw new InvalidOperationException($"Failed to create '{alias}': {result.Result}");
            }

            created.Add(alias);
            return await ReloadCreatedContentTypeAsync(key, alias, cancellationToken).ConfigureAwait(false);
        }
        catch (DuplicateNameException ex)
        {
            IContentType? raced = ResolveExistingContentType(key, alias);
            if (raced is null)
            {
                throw new InvalidOperationException(
                    $"Duplicate name for '{alias}' but content type could not be reloaded.",
                    ex);
            }

            _logger.LogWarning(ex, "DuplicateNameException creating '{Alias}'; upgrading existing type.", alias);
            return await EnsureExistingElementAsync(
                    raced,
                    key,
                    alias,
                    folderKey,
                    properties,
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private IContentType? ResolveExistingContentType(Guid key, string alias)
    {
        IContentType? byKey = _contentTypes.Get(key);
        if (byKey is not null)
        {
            return byKey;
        }

        IContentType? byAlias = _contentTypes.Get(alias);
        if (byAlias is not null)
        {
            return byAlias;
        }

        // U17/U18 GetAll() can lag Get(alias) immediately after provisioning in the same request.
        return _contentTypes.GetAll().FirstOrDefault(t =>
            string.Equals(t.Alias, alias, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<IContentType> EnsureExistingElementAsync(
        IContentType existing,
        Guid expectedKey,
        string alias,
        Guid folderKey,
        SchemaPropertyDefinition[] properties,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        if (existing.Key != expectedKey)
        {
            skipped.Add(alias + ":alias-collision-preserved");
            return existing;
        }

        bool updated = await EnsureMissingPropertiesAsync(existing, properties, cancellationToken)
            .ConfigureAwait(false);
        await TryMoveAsync(existing.Key, folderKey, cancellationToken).ConfigureAwait(false);
        if (updated)
        {
            created.Add(alias + ":properties-upgraded");
        }
        else
        {
            skipped.Add(alias);
        }

        return _contentTypes.Get(expectedKey) ?? existing;
    }

    private async Task<bool> EnsureMissingPropertiesAsync(
        IContentType existing,
        SchemaPropertyDefinition[] properties,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        bool dirty = false;
        foreach (SchemaPropertyDefinition definition in properties)
        {
            if (existing.PropertyTypes.FirstOrDefault(p => string.Equals(p.Alias, definition.Alias, StringComparison.OrdinalIgnoreCase)) is { } present)
            {
                if (definition.ReconcileSortOrder && present.SortOrder != definition.SortOrder)
                {
                    present.SortOrder = definition.SortOrder;
                    dirty = true;
                }

                // 0.105: a legacy field stayed wherever an early schema created it, so upgraded sites met
                // "Heading Level" and "Video URL" on the Content tab beside the fields that replaced them. It is
                // moved to its tab (Advanced) under its "(legacy)" name; the field and its values are kept, and
                // the renderer still falls back to them.
                if (definition.IsLegacy)
                {
                    PropertyGroup? group = existing.PropertyGroups.FirstOrDefault(g =>
                        g.PropertyTypes?.Any(t => string.Equals(t.Alias, present.Alias, StringComparison.OrdinalIgnoreCase)) == true);
                    if (group is null || !string.Equals(group.Alias, definition.GroupAlias, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!existing.PropertyGroups.Any(g => string.Equals(g.Alias, definition.GroupAlias, StringComparison.OrdinalIgnoreCase)))
                        {
                            existing.AddPropertyGroup(definition.GroupAlias, definition.GroupName);
                            EnsureGroupIsTab(existing, definition.GroupAlias);
                        }

                        if (existing.MovePropertyType(present.Alias, definition.GroupAlias))
                        {
                            present.SortOrder = definition.SortOrder;
                            dirty = true;
                        }
                    }

                    if (!string.Equals(present.Name, definition.Name, StringComparison.Ordinal))
                    {
                        present.Name = definition.Name;
                        dirty = true;
                    }

                    continue;
                }

                // Upgrade path: flip label-on-top for visual editors without re-adding the property.
                if (!definition.IsLegacy && definition.LabelOnTop && !present.LabelOnTop)
                {
                    present.LabelOnTop = true;
                    dirty = true;
                }

                // 0.105: an existing property kept whatever help it was created with, so every sentence of help
                // written after a release reached new installs only, and an upgraded site met the same fields with
                // nothing under them. The package owns these element types, so the help it ships is the help they
                // carry. Only added or reworded help is applied: a definition without help leaves the field alone,
                // and a site's own wording on a field the package does not describe is untouched.
                if (!definition.IsLegacy &&
                    definition.Description is { Length: > 0 } help &&
                    !string.Equals(present.Description, help, StringComparison.Ordinal))
                {
                    present.Description = help;
                    dirty = true;
                }

                continue;
            }

            // Legacy (schema v1–v3) fields are only kept where they already exist, never added.
            if (definition.IsLegacy)
            {
                continue;
            }

            var property = new PropertyType(_shortStringHelper, definition.DataType, definition.Alias)
            {
                Name = definition.Name,
                Description = definition.Description,
                Mandatory = definition.Mandatory,
                SortOrder = definition.SortOrder,
                LabelOnTop = definition.LabelOnTop,
            };
            existing.AddPropertyType(property, definition.GroupAlias, definition.GroupName);
            EnsureGroupIsTab(existing, definition.GroupAlias);

            // Adding to an existing group can renumber the new property; keep the order the package asks for.
            if (existing.PropertyTypes.FirstOrDefault(p => string.Equals(p.Alias, definition.Alias, StringComparison.OrdinalIgnoreCase)) is { } added)
            {
                added.SortOrder = definition.SortOrder;
            }

            dirty = true;
        }

        if (!dirty)
        {
            return false;
        }

        Attempt<ContentTypeOperationStatus> update =
            await UpdateTypeAsync(existing).ConfigureAwait(false);
        if (!update.Success)
        {
            _logger.LogWarning(
                "Could not upgrade properties on {Alias}: {Status}",
                existing.Alias,
                update.Result);
            return false;
        }

        return true;
    }

    private async Task TryMoveAsync(Guid contentTypeKey, Guid folderKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            Attempt<IContentType?, ContentTypeStructureOperationStatus> move =
                await _contentTypes.MoveAsync(contentTypeKey, folderKey).ConfigureAwait(false);
            if (!move.Success)
            {
                _logger.LogDebug(
                    "Move of content type {Key} to folder {Folder} returned {Status}",
                    contentTypeKey,
                    folderKey,
                    move.Status);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Non-fatal move failure for content type {Key}", contentTypeKey);
        }
    }

    private void ApplyProperties(IContentType element, SchemaPropertyDefinition[] properties)
    {
        // New installs never get legacy free-text JSON/URL fields; upgraded sites keep theirs (still read by the renderers).
        foreach (SchemaPropertyDefinition definition in properties.Where(p => !p.IsLegacy))
        {
            var property = new PropertyType(_shortStringHelper, definition.DataType, definition.Alias)
            {
                Name = definition.Name,
                Description = definition.Description,
                Mandatory = definition.Mandatory,
                SortOrder = definition.SortOrder,
                LabelOnTop = definition.LabelOnTop,
            };
            element.AddPropertyType(property, definition.GroupAlias, definition.GroupName);
            EnsureGroupIsTab(element, definition.GroupAlias);
        }

        // Tabs appear in the order the definitions list them.
        string[] order = properties.Where(p => !p.IsLegacy).Select(p => p.GroupAlias).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (PropertyGroup group in element.PropertyGroups)
        {
            int index = Array.FindIndex(order, a => string.Equals(a, group.Alias, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                group.SortOrder = index;
            }
        }
    }

    private static void EnsureGroupIsTab(IContentType contentType, string groupAlias)
    {
        PropertyGroup? group = contentType.PropertyGroups.FirstOrDefault(g =>
            string.Equals(g.Alias, groupAlias, StringComparison.OrdinalIgnoreCase));
        if (group is not null)
        {
            group.Type = PropertyGroupType.Tab;
        }
    }

    private static SchemaPropertyDefinition Prop(
        string alias,
        string name,
        IDataType dataType,
        string groupAlias,
        string groupName,
        int sort,
        string? description = null,
        bool isLegacy = false) =>
        new(alias, name, dataType, groupAlias, groupName, sort, description, Mandatory: false, isLegacy);

    /// <summary>Label above the editor so custom PEs (Heading, Background, etc.) use the full panel width.</summary>
    private static SchemaPropertyDefinition FullWidthProp(
        string alias,
        string name,
        IDataType dataType,
        string groupAlias,
        string groupName,
        int sort,
        string? description = null,
        bool isLegacy = false) =>
        Prop(alias, name, dataType, groupAlias, groupName, sort, description, isLegacy) with { LabelOnTop = true };

    private static string Truncate(string? value, int max)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "(none)";
        }

        return value.Length <= max ? value : value[..max];
    }
}
