using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Generation;

public sealed class GenerationWorkspaceService : IGenerationWorkspaceService
{
    private readonly IContentStudioAccessService _access;
    private readonly IGenerationContentReader _contentReader;
    private readonly IGenerationPlanBuilder _planBuilder;
    private readonly ISchemaDiscoveryService _schema;
    private readonly ISemanticMappingService _mappings;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IAiConnectionService _connections;
    private readonly IAiTransmissionConsentService _consent;
    private readonly IAiKeyRingHealthService _keyRing;
    private readonly IContextIntelligenceAssembler _contextIntelligence;
    private readonly IOptionsMonitor<ContentStudioAiJobsOptions> _jobOptions;
    private readonly IBusinessCultureCatalog? _cultures;

    public GenerationWorkspaceService(
        IContentStudioAccessService access,
        IGenerationContentReader contentReader,
        IGenerationPlanBuilder planBuilder,
        ISchemaDiscoveryService schema,
        ISemanticMappingService mappings,
        IContentStudioAiProviderRegistry providers,
        IAiConnectionService connections,
        IAiTransmissionConsentService consent,
        IAiKeyRingHealthService keyRing,
        IContextIntelligenceAssembler contextIntelligence,
        IOptionsMonitor<ContentStudioAiJobsOptions> jobOptions,
        IBusinessCultureCatalog? cultures = null)
    {
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
        _planBuilder = planBuilder ?? throw new ArgumentNullException(nameof(planBuilder));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _keyRing = keyRing ?? throw new ArgumentNullException(nameof(keyRing));
        _contextIntelligence = contextIntelligence ?? throw new ArgumentNullException(nameof(contextIntelligence));
        _jobOptions = jobOptions ?? throw new ArgumentNullException(nameof(jobOptions));
        _cultures = cultures;
    }

    public async Task<GenerationReadinessView> GetReadinessAsync(
        Guid contentKey,
        Guid siteRootKey,
        string? culture,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var issues = new List<GenerationReadinessIssue>();
        bool canBrowse = contentKey != Guid.Empty
            && await _access.CanBrowseAsync(user, contentKey, cancellationToken).ConfigureAwait(false);
        bool canUpdate = contentKey != Guid.Empty
            && await _access.CanUpdateAsync(user, contentKey, cancellationToken).ConfigureAwait(false);
        bool siteBrowse = siteRootKey != Guid.Empty
            && await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false);
        bool cultureAllowed = await UserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);

        if (!canBrowse)
            issues.Add(Issue("permission-browse", "Browse permission is required on this document.", null));
        if (!canUpdate)
            issues.Add(Issue("permission-update", "Update permission is required to generate proposals.", null));
        if (!siteBrowse)
            issues.Add(Issue("permission-site", "Browse permission is required on the site root.", null));
        if (!cultureAllowed)
            issues.Add(Issue("permission-language", "Language permission is required for the selected culture.", null));

        bool jobsEnabled = _jobOptions.CurrentValue.Enabled;
        if (!jobsEnabled)
            issues.Add(Issue("jobs-disabled", "Generation jobs are disabled for this deployment.", null));

        bool providerInstalled = _providers.GetAvailableProviders().Count > 0;
        if (!providerInstalled)
            issues.Add(Issue("provider-missing", "No AI provider package is installed.", "settings-ai"));

        AiKeyRingHealth keyRing = await _keyRing.CheckAsync(cancellationToken).ConfigureAwait(false);
        bool keyRingHealthy = keyRing.CredentialOperationsAllowed;
        if (!keyRingHealthy)
            issues.Add(Issue("key-ring", keyRing.Message, "settings-ai"));

        IReadOnlyList<AiConnectionView> connections = canBrowse || siteBrowse
            ? await _connections.ListAuthorizedAsync(user, cancellationToken).ConfigureAwait(false)
            : [];
        AiConnectionView? usable = connections.FirstOrDefault(c =>
            c.Status == AiConnectionStatus.Available
            && c.Enabled
            && (c.SiteScopeKey == Guid.Empty || c.SiteScopeKey == siteRootKey));

        bool connectionAvailable = usable is not null;
        bool credentialConfigured = usable is not null
            && usable.CredentialState is AiCredentialState.Configured or AiCredentialState.NotRequired;
        if (!connectionAvailable)
            issues.Add(Issue("connection-missing", "No available AI connection for this site.", "settings-ai"));
        else if (!credentialConfigured)
            issues.Add(Issue("credential-missing", "The selected connection needs a credential.", "settings-ai"));

        bool consentRecorded = false;
        if (usable is not null && siteRootKey != Guid.Empty)
        {
            consentRecorded = await _consent
                .HasValidConsentAsync(usable.Id, siteRootKey, cancellationToken)
                .ConfigureAwait(false);
            if (!consentRecorded)
                issues.Add(Issue("consent-missing", "Transmission consent is required for this connection and site.", "settings-ai"));
        }

        // Never load culture-specific content without current language authorization.
        GenerationContentSnapshot? content = null;
        if (contentKey != Guid.Empty && cultureAllowed)
        {
            content = await _contentReader.GetAsync(contentKey, NullIfEmpty(culture), cancellationToken)
                .ConfigureAwait(false);
        }

        bool documentSaved = content is not null;
        if (contentKey != Guid.Empty && cultureAllowed && !documentSaved)
            issues.Add(Issue("document-unsaved", "Save the document before generating. Content Studio never auto-saves.", "content-save"));

        string schemaFingerprint = string.Empty;
        int mappingRevision = 0;
        bool hasMappings = false;
        if (content is not null)
        {
            Discovery.Models.SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
            schemaFingerprint = snapshot.Fingerprint;
            SemanticEffectiveMappingsResponse effective = await _mappings
                .GetEffectiveAsync(content.ContentTypeKey, siteRootKey, NullIfEmpty(culture), cancellationToken)
                .ConfigureAwait(false);
            hasMappings = effective.Mappings.Any(m => m.IsWriteEligible);
            mappingRevision = EffectiveMappingFingerprint.ComputeRevision(
                content.ContentTypeKey,
                siteRootKey,
                NullIfEmpty(culture),
                effective.Mappings);
            if (!hasMappings)
                issues.Add(Issue("mappings-missing", "No write-eligible semantic mappings for this document type.", "settings-mappings"));
        }

        bool ready = issues.Count == 0;
        return new GenerationReadinessView
        {
            ContentKey = contentKey,
            SiteRootKey = siteRootKey,
            Culture = culture?.Trim() ?? string.Empty,
            Ready = ready,
            DocumentSaved = documentSaved,
            CanBrowse = canBrowse,
            CanUpdate = canUpdate,
            JobsEnabled = jobsEnabled,
            ProviderInstalled = providerInstalled,
            ConnectionAvailable = connectionAvailable,
            CredentialConfigured = credentialConfigured,
            ConsentRecorded = consentRecorded,
            KeyRingHealthy = keyRingHealthy,
            HasWriteEligibleMappings = hasMappings,
            ContentVersionId = content?.ContentVersionId ?? string.Empty,
            SchemaFingerprint = schemaFingerprint,
            MappingRevision = mappingRevision,
            Issues = issues,
            SupportedOperations = GenerationWorkspaceOperations.All,
        };
    }

    public async Task<GenerationPlanPreviewView> PreviewPlanAsync(
        GenerationPlanPreviewRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        if (request.ContentKey == Guid.Empty)
            throw new GenerationJobValidationException("contentKey is required.");
        if (request.SiteRootKey == Guid.Empty)
            throw new GenerationJobValidationException("siteRootKey is required.");
        if (!GenerationWorkspaceOperations.IsSupported(request.Operation))
            throw new GenerationJobValidationException("Unsupported generation operation.");

        if (!await _access.CanBrowseAsync(user, request.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new GenerationJobValidationException("Browse permission is required on the target document.");
        if (!await _access.CanUpdateAsync(user, request.ContentKey, cancellationToken).ConfigureAwait(false))
            throw new GenerationJobValidationException("Update permission is required on the target document.");
        await EnsureCultureAccessOrThrowAsync(user, request.Culture, cancellationToken).ConfigureAwait(false);

        GenerationContentSnapshot? content = await _contentReader
            .GetAsync(request.ContentKey, NullIfEmpty(request.Culture), cancellationToken)
            .ConfigureAwait(false);
        if (content is null)
            throw new GenerationJobValidationException("Save the document before previewing a generation plan.");

        Discovery.Models.SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        SemanticEffectiveMappingsResponse effective = await _mappings
            .GetEffectiveAsync(content.ContentTypeKey, request.SiteRootKey, NullIfEmpty(request.Culture), cancellationToken)
            .ConfigureAwait(false);
        int mappingRevision = EffectiveMappingFingerprint.ComputeRevision(
            content.ContentTypeKey,
            request.SiteRootKey,
            NullIfEmpty(request.Culture),
            effective.Mappings);

        IReadOnlyList<string> roles = request.RequestedRoles is { Count: > 0 }
            ? request.RequestedRoles
            : GenerationWorkspaceOperations.RolesFor(request.Operation);

        GenerationPlan plan = await _planBuilder
            .BuildAsync(
                content,
                request.SiteRootKey,
                NullIfEmpty(request.Culture),
                roles,
                snapshot.Fingerprint,
                mappingRevision,
                cancellationToken)
            .ConfigureAwait(false);

        return new GenerationPlanPreviewView
        {
            Operation = request.Operation.Trim().ToLowerInvariant(),
            ScopeKind = GenerationWorkspaceOperations.ToScopeKind(request.Operation),
            ContentKey = plan.ContentKey,
            ContentTypeAlias = plan.ContentTypeAlias,
            Culture = plan.Culture,
            ContentVersionId = plan.ContentVersionId,
            ContentUpdateUtc = plan.ContentUpdateUtc,
            SchemaFingerprint = plan.SchemaFingerprint,
            MappingRevision = plan.MappingRevision,
            Items = plan.Items.Select(i => new GenerationPlanPreviewItem
            {
                Role = i.Role,
                PropertyTypeKey = i.PropertyTypeKey,
                PropertyAlias = i.PropertyAlias,
                Label = string.IsNullOrWhiteSpace(i.Name) ? i.PropertyAlias : i.Name,
                EditorKind = i.EditorKind,
                BindingFingerprint = i.BindingFingerprint,
                Mandatory = i.Mandatory,
                MaxChars = i.MaxChars,
                CurrentValuePreview = TruncatePreview(i.CurrentValue),
                Supported = true,
            }).ToArray(),
            Unsupported = plan.Unsupported,
        };
    }

    public async Task<ContextIntelligencePreflightView> ContextPreflightAsync(
        ContextIntelligencePreflightRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        if (request.ContentKey == Guid.Empty)
            throw new GenerationJobValidationException("contentKey is required.");
        if (request.SiteRootKey == Guid.Empty)
            throw new GenerationJobValidationException("siteRootKey is required.");

        await EnsureCultureAccessOrThrowAsync(user, request.Culture, cancellationToken).ConfigureAwait(false);

        GenerationPlan? plan = null;
        if (await _access.CanBrowseAsync(user, request.ContentKey, cancellationToken).ConfigureAwait(false))
        {
            GenerationContentSnapshot? content = await _contentReader
                .GetAsync(request.ContentKey, NullIfEmpty(request.Culture), cancellationToken)
                .ConfigureAwait(false);
            if (content is not null)
            {
                Discovery.Models.SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
                SemanticEffectiveMappingsResponse effective = await _mappings
                    .GetEffectiveAsync(content.ContentTypeKey, request.SiteRootKey, NullIfEmpty(request.Culture), cancellationToken)
                    .ConfigureAwait(false);
                int mappingRevision = EffectiveMappingFingerprint.ComputeRevision(
                    content.ContentTypeKey,
                    request.SiteRootKey,
                    NullIfEmpty(request.Culture),
                    effective.Mappings);
                IReadOnlyList<string> roles = request.RequestedRoles is { Count: > 0 }
                    ? request.RequestedRoles
                    : GenerationSupportedRoles.TextRoles;
                plan = await _planBuilder
                    .BuildAsync(
                        content,
                        request.SiteRootKey,
                        NullIfEmpty(request.Culture),
                        roles,
                        snapshot.Fingerprint,
                        mappingRevision,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return await _contextIntelligence.PreflightAsync(request, plan, user, cancellationToken).ConfigureAwait(false);
    }

    private static GenerationReadinessIssue Issue(string code, string message, string? remedy) =>
        new() { Code = code, Message = message, Remedy = remedy };

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? TruncatePreview(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        const int max = 160;
        return value.Length <= max ? value : value[..max] + "…";
    }

    /// <summary>
    /// Empty/omitted culture is treated as the all-cultures sentinel so invariant operations
    /// cannot bypass language authorization by omitting the culture value.
    /// </summary>
    private async Task EnsureCultureAccessOrThrowAsync(IUser user, string? culture, CancellationToken cancellationToken)
    {
        if (_cultures is null)
            return;

        string cultureKey = string.IsNullOrWhiteSpace(culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : culture.Trim();
        try
        {
            await _cultures.EnsureUserMayAccessCultureAsync(user, cultureKey, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileForbiddenException ex)
        {
            throw new GenerationJobValidationException(ex.Message);
        }
        catch (BusinessProfileValidationException ex)
        {
            throw new GenerationJobValidationException(ex.Message);
        }
    }

    private async Task<bool> UserMayAccessCultureAsync(IUser user, string? culture, CancellationToken cancellationToken)
    {
        if (_cultures is null)
            return true;

        string cultureKey = string.IsNullOrWhiteSpace(culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : culture.Trim();
        try
        {
            await _cultures.EnsureUserMayAccessCultureAsync(user, cultureKey, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (BusinessProfileForbiddenException)
        {
            return false;
        }
        catch (BusinessProfileValidationException)
        {
            return false;
        }
    }
}
