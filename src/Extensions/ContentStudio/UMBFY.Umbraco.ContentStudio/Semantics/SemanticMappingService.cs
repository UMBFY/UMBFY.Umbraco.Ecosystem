using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Semantics;

public sealed class SemanticMappingService : ISemanticMappingService
{
    public const string ExportSchemaVersion = "content-studio-semantic-mapping-v1";

    private readonly ISemanticMappingStore _store;
    private readonly ISchemaDiscoveryService _schema;
    private readonly SemanticPropertyResolver _resolver;

    public SemanticMappingService(
        ISemanticMappingStore store,
        ISchemaDiscoveryService schema,
        SemanticPropertyResolver resolver)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    }

    public async Task<SemanticEffectiveMappingsResponse> GetEffectiveAsync(
        Guid contentTypeKey,
        Guid siteRootKey,
        string? culture,
        CancellationToken cancellationToken = default)
    {
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile type = RequireType(snapshot, contentTypeKey);
        IReadOnlyList<SemanticMappingDto> rows = await _store.ListMappingsAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        List<SemanticMappingView> mappings = [];
        int drift = 0;
        foreach (string role in SemanticRole.PropertyRoles)
        {
            SemanticPropertyMapping resolved = _resolver.Resolve(
                type, role, siteRootKey, culture, compositionMappings: rows, typeMappings: rows);
            mappings.Add(ToView(resolved, type, siteRootKey, culture));
            if (resolved.Status is SemanticMappingStatus.NeedsReview or SemanticMappingStatus.Broken
                or SemanticMappingStatus.Ambiguous)
            {
                drift++;
            }
        }

        return new SemanticEffectiveMappingsResponse
        {
            SiteRootKey = siteRootKey,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = culture,
            Mappings = mappings,
            DriftCount = drift,
        };
    }

    public async Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile type = RequireType(snapshot, contentTypeKey);
        return _resolver.Suggest(type)
            .Select(s => new SemanticSuggestionView
            {
                Role = s.Role,
                PropertyAlias = s.PropertyAlias!,
                Reason = s.Reason,
                Confidence = s.Confidence,
            })
            .ToArray();
    }

    public Task<SemanticMappingView> CreateAsync(
        SemanticMappingWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default) =>
        UpsertNewAsync(request, actorKey, SemanticMappingSource.Explicit, cancellationToken);

    public Task<SemanticMappingView> PromoteSuggestionAsync(
        SemanticMappingWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default) =>
        UpsertNewAsync(request, actorKey, SemanticMappingSource.PromotedSuggestion, cancellationToken);

    public async Task<SemanticMappingView> UpdateAsync(
        Guid id,
        SemanticMappingWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ExpectedRevision is null)
            throw new SemanticMappingValidationException("ExpectedRevision is required for updates.");

        SemanticMappingDto existing = await RequireMappingAsync(id, cancellationToken).ConfigureAwait(false);
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile type = RequireType(snapshot, request.ContentTypeKey == Guid.Empty
            ? existing.ContentTypeKey
            : request.ContentTypeKey);

        (string disposition, Guid? propertyTypeKey, string? propertyAlias, string fingerprint, string status) =
            ValidateAndFingerprint(request, type);

        int expected = request.ExpectedRevision.Value;
        existing.SiteRootKey = request.SiteRootKey;
        existing.ScopeKind = NormalizeScopeKind(request.ScopeKind, type);
        existing.ContentTypeKey = type.Key;
        existing.ContentTypeAlias = type.Alias;
        existing.Culture = NPocoSemanticMappingStore.NormalizeCulture(request.Culture);
        existing.Role = request.Role.Trim();
        existing.Disposition = disposition;
        existing.PropertyTypeKey = propertyTypeKey;
        existing.PropertyAlias = propertyAlias;
        existing.BindingFingerprint = fingerprint;
        existing.Status = status;
        existing.Revision = expected + 1;
        existing.UpdatedUtc = DateTime.UtcNow;
        existing.UpdatedBy = actorKey;

        if (!await _store.UpdateMappingAsync(existing, expected, cancellationToken).ConfigureAwait(false))
            throw new SemanticMappingConcurrencyException("The mapping was changed by another user.");

        await AuditAsync("update", existing, actorKey, before: null, cancellationToken).ConfigureAwait(false);
        return ToViewFromDto(existing, type);
    }

    public async Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default)
    {
        SemanticMappingDto existing = await RequireMappingAsync(id, cancellationToken).ConfigureAwait(false);
        if (!await _store.DeleteMappingAsync(id, expectedRevision, cancellationToken).ConfigureAwait(false))
            throw new SemanticMappingConcurrencyException("The mapping was changed by another user.");

        await AuditAsync("delete", existing, actorKey, before: existing.PropertyAlias, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<SemanticMappingView> ReconfirmAsync(
        Guid id,
        int expectedRevision,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        SemanticMappingDto existing = await RequireMappingAsync(id, cancellationToken).ConfigureAwait(false);
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile type = RequireType(snapshot, existing.ContentTypeKey);

        if (string.Equals(existing.Disposition, SemanticMappingDisposition.None, StringComparison.OrdinalIgnoreCase))
        {
            existing.BindingFingerprint = BindingFingerprint.ForNone(type, existing.Role);
            existing.Status = SemanticMappingStatus.Valid;
        }
        else
        {
            PropertyCapability property = type.Properties.FirstOrDefault(p =>
                string.Equals(p.Alias, existing.PropertyAlias, StringComparison.OrdinalIgnoreCase))
                ?? throw new SemanticMappingValidationException(
                    $"Cannot reconfirm: property '{existing.PropertyAlias}' no longer exists on '{type.Alias}'.");
            if (!SemanticRoleCompatibility.IsKindPlausible(existing.Role, property.Kind))
                throw new SemanticMappingValidationException(
                    $"Cannot reconfirm: editor kind '{property.Kind}' is not plausible for role '{existing.Role}'.");

            existing.PropertyTypeKey = property.Key == Guid.Empty ? existing.PropertyTypeKey : property.Key;
            existing.BindingFingerprint = BindingFingerprint.ForProperty(type, property, existing.Role);
            existing.Status = SemanticMappingStatus.Valid;
        }

        existing.Revision = expectedRevision + 1;
        existing.UpdatedUtc = DateTime.UtcNow;
        existing.UpdatedBy = actorKey;

        if (!await _store.UpdateMappingAsync(existing, expectedRevision, cancellationToken).ConfigureAwait(false))
            throw new SemanticMappingConcurrencyException("The mapping was changed by another user.");

        await AuditAsync("reconfirm", existing, actorKey, before: null, cancellationToken).ConfigureAwait(false);
        return ToViewFromDto(existing, type);
    }

    public async Task<IReadOnlyList<SemanticGuidanceView>> ListGuidanceAsync(
        Guid? siteRootKey,
        Guid? contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SemanticGuidanceDto> rows = await _store
            .ListGuidanceAsync(siteRootKey, contentTypeKey, cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(ToGuidanceView).ToArray();
    }

    public async Task<SemanticGuidanceView> CreateGuidanceAsync(
        SemanticGuidanceWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile type = RequireType(snapshot, request.ContentTypeKey);
        ValidateGuidance(request);

        var dto = new SemanticGuidanceDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = request.SiteRootKey,
            ScopeKind = NormalizeScopeKind(request.ScopeKind, type),
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = NPocoSemanticMappingStore.NormalizeCulture(request.Culture),
            Role = request.Role?.Trim() ?? string.Empty,
            GuidanceText = request.GuidanceText.Trim(),
            MaxLength = request.MaxLength,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = actorKey,
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = actorKey,
        };

        await _store.InsertGuidanceAsync(dto, cancellationToken).ConfigureAwait(false);
        await AuditGuidanceAsync("create-guidance", dto, actorKey, cancellationToken).ConfigureAwait(false);
        return ToGuidanceView(dto);
    }

    public async Task<SemanticGuidanceView> UpdateGuidanceAsync(
        Guid id,
        SemanticGuidanceWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ExpectedRevision is null)
            throw new SemanticMappingValidationException("ExpectedRevision is required for updates.");

        ValidateGuidance(request);
        SemanticGuidanceDto? existing = await _store.GetGuidanceAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new SemanticMappingValidationException("Guidance not found.");

        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile type = RequireType(snapshot, request.ContentTypeKey == Guid.Empty
            ? existing.ContentTypeKey
            : request.ContentTypeKey);

        int expected = request.ExpectedRevision.Value;
        existing.SiteRootKey = request.SiteRootKey;
        existing.ScopeKind = NormalizeScopeKind(request.ScopeKind, type);
        existing.ContentTypeKey = type.Key;
        existing.ContentTypeAlias = type.Alias;
        existing.Culture = NPocoSemanticMappingStore.NormalizeCulture(request.Culture);
        existing.Role = request.Role?.Trim() ?? string.Empty;
        existing.GuidanceText = request.GuidanceText.Trim();
        existing.MaxLength = request.MaxLength;
        existing.Revision = expected + 1;
        existing.UpdatedUtc = DateTime.UtcNow;
        existing.UpdatedBy = actorKey;

        if (!await _store.UpdateGuidanceAsync(existing, expected, cancellationToken).ConfigureAwait(false))
            throw new SemanticMappingConcurrencyException("The guidance was changed by another user.");

        await AuditGuidanceAsync("update-guidance", existing, actorKey, cancellationToken).ConfigureAwait(false);
        return ToGuidanceView(existing);
    }

    public async Task DeleteGuidanceAsync(
        Guid id,
        int expectedRevision,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        SemanticGuidanceDto? existing = await _store.GetGuidanceAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new SemanticMappingValidationException("Guidance not found.");

        if (!await _store.DeleteGuidanceAsync(id, expectedRevision, cancellationToken).ConfigureAwait(false))
            throw new SemanticMappingConcurrencyException("The guidance was changed by another user.");

        await AuditGuidanceAsync("delete-guidance", existing, actorKey, cancellationToken).ConfigureAwait(false);
    }

    public async Task<SemanticMappingExportDocument> ExportAsync(
        Guid? siteRootKey,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<SemanticMappingDto> mappings = await _store
            .ListMappingsAsync(siteRootKey, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<SemanticGuidanceDto> guidance = await _store
            .ListGuidanceAsync(siteRootKey, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return new SemanticMappingExportDocument
        {
            SchemaVersion = ExportSchemaVersion,
            ExportedUtc = DateTimeOffset.UtcNow,
            Mappings = mappings.Select(m => new SemanticMappingExportRow
            {
                SiteRootKey = m.SiteRootKey,
                ScopeKind = m.ScopeKind,
                ContentTypeKey = m.ContentTypeKey,
                ContentTypeAlias = m.ContentTypeAlias,
                Culture = m.Culture,
                Role = m.Role,
                Disposition = m.Disposition,
                PropertyTypeKey = m.PropertyTypeKey,
                PropertyAlias = m.PropertyAlias,
                Source = m.Source,
            }).ToArray(),
            Guidance = guidance.Select(g => new SemanticGuidanceExportRow
            {
                SiteRootKey = g.SiteRootKey,
                ScopeKind = g.ScopeKind,
                ContentTypeKey = g.ContentTypeKey,
                ContentTypeAlias = g.ContentTypeAlias,
                Culture = g.Culture,
                Role = g.Role,
                GuidanceText = g.GuidanceText,
                MaxLength = g.MaxLength,
            }).ToArray(),
        };
    }

    public async Task<SemanticImportPreviewResult> PreviewImportAsync(
        SemanticMappingExportDocument document,
        CancellationToken cancellationToken = default)
    {
        (List<SemanticMappingExportRow> acceptedMappings, List<SemanticGuidanceExportRow> acceptedGuidance, List<string> issues) =
            await ValidateImportAsync(document, cancellationToken).ConfigureAwait(false);

        return new SemanticImportPreviewResult
        {
            AcceptedCount = acceptedMappings.Count + acceptedGuidance.Count,
            RejectedCount = issues.Count,
            Issues = issues,
            AcceptedMappings = acceptedMappings,
            AcceptedGuidance = acceptedGuidance,
        };
    }

    public async Task<SemanticImportApplyResult> ApplyImportAsync(
        SemanticMappingExportDocument document,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        (List<SemanticMappingExportRow> acceptedMappings, List<SemanticGuidanceExportRow> acceptedGuidance, List<string> issues) =
            await ValidateImportAsync(document, cancellationToken).ConfigureAwait(false);

        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        int createdMappings = 0;
        int createdGuidance = 0;

        foreach (SemanticMappingExportRow row in acceptedMappings)
        {
            ContentTypeProfile? type = FindType(snapshot, row.ContentTypeKey)
                ?? FindTypeByAlias(snapshot, row.ContentTypeAlias);
            if (type is null)
                continue;

            var request = new SemanticMappingWriteRequest
            {
                SiteRootKey = row.SiteRootKey,
                ScopeKind = row.ScopeKind,
                ContentTypeKey = type.Key,
                ContentTypeAlias = type.Alias,
                Culture = row.Culture,
                Role = row.Role,
                Disposition = row.Disposition,
                PropertyTypeKey = row.PropertyTypeKey,
                PropertyAlias = row.PropertyAlias,
            };

            try
            {
                await UpsertNewAsync(request, actorKey, SemanticMappingSource.Imported, cancellationToken)
                    .ConfigureAwait(false);
                createdMappings++;
            }
            catch (SemanticMappingValidationException ex)
            {
                issues.Add(ex.Message);
            }
        }

        foreach (SemanticGuidanceExportRow row in acceptedGuidance)
        {
            ContentTypeProfile? type = FindType(snapshot, row.ContentTypeKey)
                ?? FindTypeByAlias(snapshot, row.ContentTypeAlias);
            if (type is null)
                continue;

            try
            {
                await CreateGuidanceAsync(new SemanticGuidanceWriteRequest
                {
                    SiteRootKey = row.SiteRootKey,
                    ScopeKind = row.ScopeKind,
                    ContentTypeKey = type.Key,
                    ContentTypeAlias = type.Alias,
                    Culture = row.Culture,
                    Role = row.Role,
                    GuidanceText = row.GuidanceText,
                    MaxLength = row.MaxLength,
                }, actorKey, cancellationToken).ConfigureAwait(false);
                createdGuidance++;
            }
            catch (SemanticMappingValidationException ex)
            {
                issues.Add(ex.Message);
            }
        }

        return new SemanticImportApplyResult
        {
            CreatedMappings = createdMappings,
            CreatedGuidance = createdGuidance,
            Issues = issues,
        };
    }

    public ContentTypeProfile? FindType(SchemaSnapshot schema, Guid contentTypeKey) =>
        schema.DocumentTypes.Concat(schema.ElementTypes).FirstOrDefault(t => t.Key == contentTypeKey);

    private async Task<SemanticMappingView> UpsertNewAsync(
        SemanticMappingWriteRequest request,
        Guid actorKey,
        string source,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile type = RequireType(snapshot, request.ContentTypeKey);
        (string disposition, Guid? propertyTypeKey, string? propertyAlias, string fingerprint, string status) =
            ValidateAndFingerprint(request, type);

        // Never auto-confirm NeedsReview on create/import — status is computed from live schema.
        var dto = new SemanticMappingDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = request.SiteRootKey,
            ScopeKind = NormalizeScopeKind(request.ScopeKind, type),
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = NPocoSemanticMappingStore.NormalizeCulture(request.Culture),
            Role = request.Role.Trim(),
            Disposition = disposition,
            PropertyTypeKey = propertyTypeKey,
            PropertyAlias = propertyAlias,
            Source = source,
            BindingFingerprint = fingerprint,
            Status = status,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = actorKey,
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = actorKey,
        };

        SemanticMappingDto? conflict = await _store.FindMappingAsync(
            dto.SiteRootKey, dto.ScopeKind, dto.ContentTypeKey, dto.Culture, dto.Role, cancellationToken)
            .ConfigureAwait(false);
        if (conflict is not null)
            throw new SemanticMappingValidationException(
                $"A mapping already exists for {dto.ContentTypeAlias}/{dto.Role} (id={conflict.Id}).");

        await _store.InsertMappingAsync(dto, cancellationToken).ConfigureAwait(false);
        await AuditAsync("create", dto, actorKey, before: null, cancellationToken).ConfigureAwait(false);
        return ToViewFromDto(dto, type);
    }

    private async Task<(List<SemanticMappingExportRow> Mappings, List<SemanticGuidanceExportRow> Guidance, List<string> Issues)>
        ValidateImportAsync(SemanticMappingExportDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        List<string> issues = [];
        List<SemanticMappingExportRow> acceptedMappings = [];
        List<SemanticGuidanceExportRow> acceptedGuidance = [];

        if (!string.Equals(document.SchemaVersion, ExportSchemaVersion, StringComparison.Ordinal))
        {
            issues.Add($"Unsupported export schemaVersion '{document.SchemaVersion}'.");
            return (acceptedMappings, acceptedGuidance, issues);
        }

        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);

        foreach (SemanticMappingExportRow row in document.Mappings ?? [])
        {
            ContentTypeProfile? type = FindType(snapshot, row.ContentTypeKey)
                ?? FindTypeByAlias(snapshot, row.ContentTypeAlias);
            if (type is null)
            {
                issues.Add($"Unresolved content type alias '{row.ContentTypeAlias}'.");
                continue;
            }

            try
            {
                ValidateAndFingerprint(new SemanticMappingWriteRequest
                {
                    SiteRootKey = row.SiteRootKey,
                    ScopeKind = row.ScopeKind,
                    ContentTypeKey = type.Key,
                    Role = row.Role,
                    Disposition = row.Disposition,
                    PropertyTypeKey = row.PropertyTypeKey,
                    PropertyAlias = row.PropertyAlias,
                    Culture = row.Culture,
                }, type);
                acceptedMappings.Add(row with { ContentTypeKey = type.Key, ContentTypeAlias = type.Alias });
            }
            catch (SemanticMappingValidationException ex)
            {
                issues.Add($"{row.ContentTypeAlias}/{row.Role}: {ex.Message}");
            }
        }

        foreach (SemanticGuidanceExportRow row in document.Guidance ?? [])
        {
            ContentTypeProfile? type = FindType(snapshot, row.ContentTypeKey)
                ?? FindTypeByAlias(snapshot, row.ContentTypeAlias);
            if (type is null)
            {
                issues.Add($"Unresolved guidance content type alias '{row.ContentTypeAlias}'.");
                continue;
            }

            if (string.IsNullOrWhiteSpace(row.GuidanceText)
                || row.GuidanceText.Length > ContentStudioPersistenceConstants.MaxGuidanceLength)
            {
                issues.Add($"Guidance for '{row.ContentTypeAlias}' has invalid text length.");
                continue;
            }

            acceptedGuidance.Add(row with { ContentTypeKey = type.Key, ContentTypeAlias = type.Alias });
        }

        return (acceptedMappings, acceptedGuidance, issues);
    }

    private static (string Disposition, Guid? PropertyTypeKey, string? PropertyAlias, string Fingerprint, string Status)
        ValidateAndFingerprint(SemanticMappingWriteRequest request, ContentTypeProfile type)
    {
        if (string.Equals(request.Role, SemanticRole.ComponentPurpose, StringComparison.Ordinal))
            throw new SemanticMappingValidationException(
                "componentPurpose is guidance-only; use the guidance API.");

        if (!SemanticRoleCompatibility.IsPropertyRole(request.Role))
            throw new SemanticMappingValidationException($"Unknown role '{request.Role}'.");

        string disposition = request.Disposition?.Trim() ?? string.Empty;
        if (string.Equals(disposition, SemanticMappingDisposition.None, StringComparison.OrdinalIgnoreCase))
        {
            string fingerprint = BindingFingerprint.ForNone(type, request.Role.Trim());
            return (SemanticMappingDisposition.None, null, null, fingerprint, SemanticMappingStatus.Valid);
        }

        if (!string.Equals(disposition, SemanticMappingDisposition.Property, StringComparison.OrdinalIgnoreCase))
            throw new SemanticMappingValidationException("Disposition must be Property or None.");

        if (string.IsNullOrWhiteSpace(request.PropertyAlias))
            throw new SemanticMappingValidationException("PropertyAlias is required when Disposition is Property.");

        PropertyCapability? property = type.Properties.FirstOrDefault(p =>
            string.Equals(p.Alias, request.PropertyAlias, StringComparison.OrdinalIgnoreCase));
        if (property is null)
            throw new SemanticMappingValidationException(
                $"Property '{request.PropertyAlias}' does not exist on type '{type.Alias}'.");

        if (!SemanticRoleCompatibility.IsKindPlausible(request.Role, property.Kind))
            throw new SemanticMappingValidationException(
                $"Editor kind '{property.Kind}' is not plausible for role '{request.Role}'.");

        string live = BindingFingerprint.ForProperty(type, property, request.Role.Trim());
        return (
            SemanticMappingDisposition.Property,
            property.Key == Guid.Empty ? request.PropertyTypeKey : property.Key,
            property.Alias,
            live,
            SemanticMappingStatus.Valid);
    }

    private static void ValidateGuidance(SemanticGuidanceWriteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.GuidanceText))
            throw new SemanticMappingValidationException("GuidanceText is required.");
        if (request.GuidanceText.Length > ContentStudioPersistenceConstants.MaxGuidanceLength)
            throw new SemanticMappingValidationException(
                $"GuidanceText exceeds {ContentStudioPersistenceConstants.MaxGuidanceLength} characters.");
        if (!string.IsNullOrWhiteSpace(request.Role)
            && !string.Equals(request.Role, SemanticRole.ComponentPurpose, StringComparison.Ordinal)
            && !SemanticRoleCompatibility.IsPropertyRole(request.Role))
        {
            throw new SemanticMappingValidationException($"Unknown guidance role '{request.Role}'.");
        }

        if (request.MaxLength is < 1)
            throw new SemanticMappingValidationException("MaxLength must be positive when set.");
    }

    private static string NormalizeScopeKind(string? scopeKind, ContentTypeProfile type)
    {
        if (!string.IsNullOrWhiteSpace(scopeKind)
            && (scopeKind is SemanticScopeKind.DocumentType or SemanticScopeKind.ElementType
                or SemanticScopeKind.Composition))
        {
            return scopeKind;
        }

        return type.IsElement ? SemanticScopeKind.ElementType : SemanticScopeKind.DocumentType;
    }

    private ContentTypeProfile RequireType(SchemaSnapshot snapshot, Guid contentTypeKey) =>
        FindType(snapshot, contentTypeKey)
        ?? throw new SemanticMappingValidationException($"Content type '{contentTypeKey}' was not found.");

    private static ContentTypeProfile? FindTypeByAlias(SchemaSnapshot snapshot, string alias) =>
        snapshot.DocumentTypes.Concat(snapshot.ElementTypes)
            .FirstOrDefault(t => string.Equals(t.Alias, alias, StringComparison.OrdinalIgnoreCase));

    private async Task<SemanticMappingDto> RequireMappingAsync(Guid id, CancellationToken cancellationToken) =>
        await _store.GetMappingAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new SemanticMappingValidationException("Mapping not found.");

    private async Task AuditAsync(
        string action,
        SemanticMappingDto dto,
        Guid actorKey,
        string? before,
        CancellationToken cancellationToken)
    {
        await _store.AppendAuditAsync(new SemanticAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = actorKey,
            Action = action,
            EntityKind = "mapping",
            EntityId = dto.Id,
            SiteRootKey = dto.SiteRootKey,
            ContentTypeAlias = dto.ContentTypeAlias,
            Role = dto.Role,
            BeforePropertyAlias = before,
            AfterPropertyAlias = dto.PropertyAlias,
            Detail = $"{dto.Disposition}/{dto.Status}/rev{dto.Revision}",
        }, cancellationToken).ConfigureAwait(false);
    }

    private async Task AuditGuidanceAsync(
        string action,
        SemanticGuidanceDto dto,
        Guid actorKey,
        CancellationToken cancellationToken)
    {
        await _store.AppendAuditAsync(new SemanticAuditDto
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = actorKey,
            Action = action,
            EntityKind = "guidance",
            EntityId = dto.Id,
            SiteRootKey = dto.SiteRootKey,
            ContentTypeAlias = dto.ContentTypeAlias,
            Role = dto.Role,
            Detail = $"len={dto.GuidanceText.Length}/rev{dto.Revision}",
        }, cancellationToken).ConfigureAwait(false);
    }

    private static SemanticMappingView ToViewFromDto(SemanticMappingDto dto, ContentTypeProfile type)
    {
        // Re-evaluate status lazily from the live schema (authority is fingerprint compare, not notifications).
        SemanticPropertyMapping resolved = new SemanticPropertyResolver()
            .Resolve(type, dto.Role, dto.SiteRootKey, dto.Culture, typeMappings: [dto]);
        return ToView(resolved, type, dto.SiteRootKey, dto.Culture);
    }

    private static SemanticMappingView ToView(
        SemanticPropertyMapping mapping,
        ContentTypeProfile type,
        Guid siteRootKey,
        string? culture) =>
        new()
        {
            Id = mapping.MappingId ?? Guid.Empty,
            SiteRootKey = siteRootKey,
            ScopeKind = type.IsElement ? SemanticScopeKind.ElementType : SemanticScopeKind.DocumentType,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = NPocoSemanticMappingStore.NormalizeCulture(culture),
            Role = mapping.Role,
            Disposition = mapping.Confidence == SemanticMappingConfidence.ExplicitNone
                ? SemanticMappingDisposition.None
                : SemanticMappingDisposition.Property,
            PropertyTypeKey = mapping.Property?.Key,
            PropertyAlias = mapping.PropertyAlias,
            Source = mapping.Source ?? string.Empty,
            BindingFingerprint = mapping.BindingFingerprint ?? string.Empty,
            Status = mapping.Status ?? string.Empty,
            Revision = mapping.Revision ?? 0,
            Confidence = mapping.Confidence,
            Reason = mapping.Reason,
            IsWriteEligible = mapping.IsWriteEligible,
        };

    private static SemanticGuidanceView ToGuidanceView(SemanticGuidanceDto dto) =>
        new()
        {
            Id = dto.Id,
            SiteRootKey = dto.SiteRootKey,
            ScopeKind = dto.ScopeKind,
            ContentTypeKey = dto.ContentTypeKey,
            ContentTypeAlias = dto.ContentTypeAlias,
            Culture = dto.Culture,
            Role = dto.Role,
            GuidanceText = dto.GuidanceText,
            MaxLength = dto.MaxLength,
            Revision = dto.Revision,
        };
}
