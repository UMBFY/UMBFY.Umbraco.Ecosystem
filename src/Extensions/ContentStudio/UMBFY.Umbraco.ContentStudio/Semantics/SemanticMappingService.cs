using System.Data.Common;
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

    public Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default) =>
        GetSuggestionsAsync(contentTypeKey, siteRootKey: Guid.Empty, culture: null, includeAlreadyDecided: true, cancellationToken);

    public async Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(
        Guid contentTypeKey,
        Guid siteRootKey,
        string? culture,
        bool includeAlreadyDecided = false,
        CancellationToken cancellationToken = default)
    {
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile type = RequireType(snapshot, contentTypeKey);
        IReadOnlyList<SemanticSuggestionSet> sets = _resolver.SuggestDetailed(type);

        // Always consult stored decisions — including installation-wide (empty site) + invariant culture.
        // Previously skipped when both were empty, which hid approved/None rows from AlreadyDecided.
        HashSet<string> decidedRoles = new(StringComparer.Ordinal);
        IReadOnlyList<SemanticMappingDto> rows = await _store.ListMappingsAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        foreach (string role in SemanticRole.PropertyRoles)
        {
            SemanticPropertyMapping resolved = _resolver.Resolve(
                type, role, siteRootKey, culture, compositionMappings: rows, typeMappings: rows);
            if (resolved.Confidence is SemanticMappingConfidence.Explicit
                or SemanticMappingConfidence.ExplicitNone)
            {
                // Only type-level decisions block suggestions; composition inheritance remains reviewable.
                if (!resolved.CompositionInherited)
                    decidedRoles.Add(role);
            }
        }

        List<SemanticSuggestionView> views = [];
        foreach (SemanticSuggestionSet set in sets)
        {
            if (set.Primary is null || set.Alternatives.Count == 0)
                continue;

            bool decided = decidedRoles.Contains(set.Role);
            if (decided && !includeAlreadyDecided)
                continue;

            SemanticSuggestionCandidate primary = set.Alternatives[0];
            views.Add(new SemanticSuggestionView
            {
                Role = set.Role,
                PropertyAlias = primary.PropertyAlias,
                Reason = primary.Reason,
                Confidence = set.Strength,
                Strength = set.Strength,
                PropertyName = primary.Property.Name,
                PropertyEditorAlias = primary.Property.PropertyEditorAlias,
                EditorKind = primary.Property.Kind,
                GenerationWriteCompatible = primary.GenerationWriteCompatible,
                AlreadyDecided = decided,
                Alternatives = set.Alternatives
                    .Skip(1)
                    .Select(a => new SemanticSuggestionAlternativeView
                    {
                        PropertyAlias = a.PropertyAlias,
                        PropertyName = a.Property.Name,
                        Strength = a.Strength,
                        Reason = a.Reason,
                        PropertyEditorAlias = a.Property.PropertyEditorAlias,
                        EditorKind = a.Property.Kind,
                        GenerationWriteCompatible = a.GenerationWriteCompatible,
                    })
                    .ToArray(),
            });
        }

        return views;
    }

    public Task<SemanticMappingView> CreateAsync(
        SemanticMappingWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default) =>
        UpsertNewAsync(
            request, actorKey, request.ChosenByAi ? SemanticMappingSource.Ai : SemanticMappingSource.Explicit, cancellationToken);

    public Task<SemanticMappingView> PromoteSuggestionAsync(
        SemanticMappingWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default) =>
        UpsertNewAsync(request, actorKey, SemanticMappingSource.PromotedSuggestion, cancellationToken);

    public async Task<SemanticBulkPromoteResult> PromoteSuggestionsBulkAsync(
        SemanticBulkPromoteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Items is null || request.Items.Count == 0)
            throw new SemanticMappingValidationException("At least one suggestion is required for bulk approval.");

        Guid? expectedType = request.ExpectedContentTypeKey;
        if (expectedType is Guid expected && expected != Guid.Empty)
        {
            if (request.Items.Any(i => i.ContentTypeKey != expected))
            {
                throw new SemanticMappingValidationException(
                    "Bulk approval content type does not match the selected document type. Reload suggestions and try again.");
            }
        }
        else if (request.Items.Select(i => i.ContentTypeKey).Distinct().Count() > 1)
        {
            throw new SemanticMappingValidationException(
                "Bulk approval cannot mix document types. Reload suggestions and try again.");
        }

        List<SemanticMappingView> created = [];
        List<SemanticBulkPromoteSkip> skipped = [];
        List<SemanticBulkPromoteFailure> failures = [];

        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);

        foreach (SemanticMappingWriteRequest item in request.Items)
        {
            try
            {
                ContentTypeProfile type = RequireType(snapshot, item.ContentTypeKey);
                SemanticSuggestionSet? set = _resolver.SuggestDetailed(type)
                    .FirstOrDefault(s => string.Equals(s.Role, item.Role, StringComparison.Ordinal));
                if (set is not null
                    && string.Equals(set.Strength, SemanticSuggestionStrength.Ambiguous, StringComparison.OrdinalIgnoreCase))
                {
                    failures.Add(new SemanticBulkPromoteFailure
                    {
                        Role = item.Role ?? string.Empty,
                        Message = "Ambiguous suggestions require an explicit property selection before approval.",
                    });
                    continue;
                }

                SemanticMappingView view = await PromoteSuggestionAsync(item, actorKey, cancellationToken)
                    .ConfigureAwait(false);
                created.Add(view);
            }
            catch (SemanticMappingValidationException ex)
                when (ex.Message.Contains("already exists", StringComparison.OrdinalIgnoreCase)
                      || ex.Message.Contains("existing", StringComparison.OrdinalIgnoreCase)
                      || ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
            {
                // Never overwrite approved / None decisions.
                skipped.Add(new SemanticBulkPromoteSkip
                {
                    Role = item.Role ?? string.Empty,
                    Reason = "An approved mapping or explicit None decision already exists for this role.",
                });
            }
            catch (SemanticMappingValidationException ex)
            {
                failures.Add(new SemanticBulkPromoteFailure
                {
                    Role = item.Role ?? string.Empty,
                    Message = ex.Message,
                });
            }
        }

        return new SemanticBulkPromoteResult
        {
            Created = created,
            Skipped = skipped,
            Failures = failures,
        };
    }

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
        existing.Source = SemanticMappingSource.Explicit;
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

        existing.Source = SemanticMappingSource.Explicit;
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
        DateTime now = DateTime.UtcNow;
        List<SemanticMappingDto> mappings = [];
        List<SemanticGuidanceDto> guidance = [];
        List<SemanticAuditDto> audit = [];

        foreach (SemanticMappingExportRow row in acceptedMappings)
        {
            ContentTypeProfile type = FindType(snapshot, row.ContentTypeKey)
                ?? throw new SemanticMappingValidationException(
                    $"Import was not applied: content type '{row.ContentTypeAlias}' changed during import.");
            (string disposition, Guid? propertyTypeKey, string? propertyAlias, string fingerprint, string status) =
                ValidateAndFingerprint(ToWriteRequest(row, type), type);

            var dto = new SemanticMappingDto
            {
                Id = Guid.NewGuid(),
                SiteRootKey = row.SiteRootKey,
                ScopeKind = NormalizeScopeKind(row.ScopeKind, type),
                ContentTypeKey = type.Key,
                ContentTypeAlias = type.Alias,
                Culture = NPocoSemanticMappingStore.NormalizeCulture(row.Culture),
                Role = row.Role.Trim(),
                Disposition = disposition,
                PropertyTypeKey = propertyTypeKey,
                PropertyAlias = propertyAlias,
                Source = SemanticMappingSource.Imported,
                BindingFingerprint = fingerprint,
                Status = status,
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = actorKey,
                UpdatedUtc = now,
                UpdatedBy = actorKey,
            };
            mappings.Add(dto);
            audit.Add(MappingAudit("import", dto, actorKey, before: null, now));
        }

        foreach (SemanticGuidanceExportRow row in acceptedGuidance)
        {
            ContentTypeProfile type = FindType(snapshot, row.ContentTypeKey)
                ?? throw new SemanticMappingValidationException(
                    $"Import was not applied: content type '{row.ContentTypeAlias}' changed during import.");
            var dto = new SemanticGuidanceDto
            {
                Id = Guid.NewGuid(),
                SiteRootKey = row.SiteRootKey,
                ScopeKind = NormalizeScopeKind(row.ScopeKind, type),
                ContentTypeKey = type.Key,
                ContentTypeAlias = type.Alias,
                Culture = NPocoSemanticMappingStore.NormalizeCulture(row.Culture),
                Role = row.Role?.Trim() ?? string.Empty,
                GuidanceText = row.GuidanceText.Trim(),
                MaxLength = row.MaxLength,
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = actorKey,
                UpdatedUtc = now,
                UpdatedBy = actorKey,
            };
            guidance.Add(dto);
            audit.Add(GuidanceAudit("import-guidance", dto, actorKey, now));
        }

        try
        {
            await _store.ApplyImportAsync(mappings, guidance, audit, cancellationToken).ConfigureAwait(false);
        }
        catch (DbException)
        {
            throw new SemanticMappingConcurrencyException(
                "Import was not applied because mappings changed while it ran. No rows were written; preview and apply again.");
        }

        return new SemanticImportApplyResult
        {
            CreatedMappings = mappings.Count,
            CreatedGuidance = guidance.Count,
            Issues = issues,
        };
    }

    public async Task<Guid?> GetMappingSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
        (await _store.GetMappingAsync(id, cancellationToken).ConfigureAwait(false))?.SiteRootKey;

    public async Task<Guid?> GetGuidanceSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default) =>
        (await _store.GetGuidanceAsync(id, cancellationToken).ConfigureAwait(false))?.SiteRootKey;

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
        IReadOnlyList<SemanticMappingDto> existingMappings = await _store
            .ListMappingsAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<SemanticGuidanceDto> existingGuidance = await _store
            .ListGuidanceAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        HashSet<string> mappingKeys = existingMappings
            .Select(m => ScopeKey(m.SiteRootKey, m.ScopeKind, m.ContentTypeKey, m.Culture, m.Role))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string> guidanceKeys = existingGuidance
            .Select(g => ScopeKey(g.SiteRootKey, g.ScopeKind, g.ContentTypeKey, g.Culture, g.Role))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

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
                ValidateAndFingerprint(ToWriteRequest(row, type), type);
            }
            catch (SemanticMappingValidationException ex)
            {
                issues.Add($"{row.ContentTypeAlias}/{row.Role}: {ex.Message}");
                continue;
            }

            string key = ScopeKey(row.SiteRootKey, NormalizeScopeKind(row.ScopeKind, type), type.Key, row.Culture, row.Role);
            if (!mappingKeys.Add(key))
            {
                issues.Add($"{row.ContentTypeAlias}/{row.Role}: a mapping already exists for this scope.");
                continue;
            }

            acceptedMappings.Add(row with { ContentTypeKey = type.Key, ContentTypeAlias = type.Alias });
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

            string key = ScopeKey(row.SiteRootKey, NormalizeScopeKind(row.ScopeKind, type), type.Key, row.Culture, row.Role);
            if (!guidanceKeys.Add(key))
            {
                issues.Add($"Guidance for '{row.ContentTypeAlias}/{row.Role}' already exists for this scope.");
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

    private Task AuditAsync(
        string action,
        SemanticMappingDto dto,
        Guid actorKey,
        string? before,
        CancellationToken cancellationToken) =>
        _store.AppendAuditAsync(MappingAudit(action, dto, actorKey, before, DateTime.UtcNow), cancellationToken);

    private Task AuditGuidanceAsync(
        string action,
        SemanticGuidanceDto dto,
        Guid actorKey,
        CancellationToken cancellationToken) =>
        _store.AppendAuditAsync(GuidanceAudit(action, dto, actorKey, DateTime.UtcNow), cancellationToken);

    private static SemanticAuditDto MappingAudit(
        string action,
        SemanticMappingDto dto,
        Guid actorKey,
        string? before,
        DateTime utc) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = utc,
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
        };

    private static SemanticAuditDto GuidanceAudit(string action, SemanticGuidanceDto dto, Guid actorKey, DateTime utc) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = utc,
            ActorKey = actorKey,
            Action = action,
            EntityKind = "guidance",
            EntityId = dto.Id,
            SiteRootKey = dto.SiteRootKey,
            ContentTypeAlias = dto.ContentTypeAlias,
            Role = dto.Role,
            Detail = $"len={dto.GuidanceText.Length}/rev{dto.Revision}",
        };

    private static SemanticMappingWriteRequest ToWriteRequest(SemanticMappingExportRow row, ContentTypeProfile type) =>
        new()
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

    private static string ScopeKey(Guid siteRootKey, string scopeKind, Guid contentTypeKey, string? culture, string? role) =>
        string.Join(
            '|',
            siteRootKey.ToString("N"),
            scopeKind,
            contentTypeKey.ToString("N"),
            NPocoSemanticMappingStore.NormalizeCulture(culture),
            role?.Trim() ?? string.Empty);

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
            IsInherited = mapping.CompositionInherited,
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
