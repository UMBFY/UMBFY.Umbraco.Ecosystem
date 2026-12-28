using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>Stores what people change about a block. Made once per block type, it counts wherever the block is used.</summary>
public interface IBlockSettingsService
{
    /// <summary>Replaces the settings of a block and returns the block as it now works. Null when there is no such block type.</summary>
    Task<ComponentIntelligenceEntry?> SaveAsync(
        Guid contentTypeKey, BlockSettingsWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default);

    /// <summary>Stores a purpose that AI chose. False when somebody has decided in the meantime.</summary>
    Task<bool> SaveAiPurposeAsync(Guid contentTypeKey, string purposeId, Guid actorKey, CancellationToken cancellationToken = default);
}

public sealed class BlockSettingsService : IBlockSettingsService
{
    private readonly IBlockSettingsStore _store;
    private readonly IComponentIntelligenceService _components;

    public BlockSettingsService(IBlockSettingsStore store, IComponentIntelligenceService components)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _components = components ?? throw new ArgumentNullException(nameof(components));
    }

    public async Task<ComponentIntelligenceEntry?> SaveAsync(
        Guid contentTypeKey, BlockSettingsWriteRequest request, Guid actorKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await FindAsync(contentTypeKey, cancellationToken).ConfigureAwait(false) is not { } block)
            return null;
        string purpose = request.PurposeId?.Trim() ?? string.Empty;
        if (purpose.Length > 0 && !ComponentPurposeIds.All.Contains(purpose, StringComparer.Ordinal))
            throw new ComponentIntelligenceValidationException("Choose one of the listed purposes.");

        // Saving another change does not turn a choice made by AI into one made by a person.
        bool keepsAiPurpose = block.PurposeSetBy == BlockSettingSources.Ai && block.Purpose.PurposeId == purpose;
        BlockFieldSetting[] fields = Clean(block, request.Fields ?? []);
        BlockSettingsDto? row = purpose.Length == 0 && request.AiMayUse && fields.Length == 0
            ? null
            : new BlockSettingsDto
            {
                ContentTypeKey = block.Key,
                ContentTypeAlias = block.Alias,
                Purpose = purpose,
                PurposeSetBy = purpose.Length == 0 ? string.Empty : keepsAiPurpose ? BlockSettingSources.Ai : BlockSettingSources.You,
                AiMayUse = request.AiMayUse,
                FieldsJson = JsonSerializer.Serialize(fields),
                Revision = request.ExpectedRevision + 1,
                UpdatedUtc = DateTime.UtcNow,
                UpdatedBy = actorKey,
            };
        if (!await _store.SaveAsync(block.Key, row, request.ExpectedRevision, Audit(block, row, fields, actorKey), cancellationToken).ConfigureAwait(false))
            throw new ComponentIntelligenceConcurrencyException("Somebody else changed this block in the meantime. Reload and try again.");
        return await FindAsync(contentTypeKey, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> SaveAiPurposeAsync(Guid contentTypeKey, string purposeId, Guid actorKey, CancellationToken cancellationToken = default)
    {
        if (!ComponentPurposeIds.All.Contains(purposeId, StringComparer.Ordinal)
            || await FindAsync(contentTypeKey, cancellationToken).ConfigureAwait(false) is not { PurposeSetBy: BlockSettingSources.Automatic } block)
        {
            return false;
        }

        BlockSettingsDto? row = (await _store.ListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(r => r.ContentTypeKey == contentTypeKey);
        int revision = row?.Revision ?? 0;
        if (revision != block.SettingsRevision)
            return false;
        row ??= new BlockSettingsDto { ContentTypeKey = block.Key };
        row.ContentTypeAlias = block.Alias;
        row.Purpose = purposeId;
        row.PurposeSetBy = BlockSettingSources.Ai;
        row.Revision = revision + 1;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = actorKey;
        return await _store
            .SaveAsync(block.Key, row, revision, Audit(block, row, BlockSettings.ReadFields(row.FieldsJson), actorKey), cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<ComponentIntelligenceEntry?> FindAsync(Guid contentTypeKey, CancellationToken cancellationToken) =>
        (await _components.GetCatalogueAsync(cancellationToken).ConfigureAwait(false)).ElementTypes.FirstOrDefault(e => e.Key == contentTypeKey);

    /// <summary>Only what differs from the automatic behaviour is stored, so later improvements reach every other field.</summary>
    private static BlockFieldSetting[] Clean(ComponentIntelligenceEntry block, IReadOnlyList<BlockFieldSetting> fields)
    {
        Dictionary<Guid, ComponentPropertyIntelligence> known = block.Properties.ToDictionary(p => p.Key);
        List<BlockFieldSetting> kept = [];
        foreach (BlockFieldSetting field in fields.DistinctBy(f => f.PropertyKey))
        {
            // A field that was removed in the meantime needs no setting.
            if (!known.TryGetValue(field.PropertyKey, out ComponentPropertyIntelligence? property))
                continue;
            if (field.Use is not null && !property.Uses.Contains(field.Use, StringComparer.Ordinal))
                throw new ComponentIntelligenceValidationException($"'{property.Name}' cannot be set to '{field.Use}'.");
            string? note = string.IsNullOrWhiteSpace(field.Note) || field.Note.Trim() == property.HelpText?.Trim() ? null : field.Note.Trim();
            if (note?.Length > BlockSettings.MaxNoteLength)
                throw new ComponentIntelligenceValidationException($"Use at most {BlockSettings.MaxNoteLength} characters for the note of '{property.Name}'.");
            string? use = field.Use == property.Uses.FirstOrDefault() ? null : field.Use;
            if (use is not null || note is not null)
                kept.Add(new BlockFieldSetting(property.Key, use, note));
        }

        return [.. kept];
    }

    private static SemanticAuditDto Audit(
        ComponentIntelligenceEntry block, BlockSettingsDto? row, IReadOnlyList<BlockFieldSetting> fields, Guid actorKey) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = actorKey,
            Action = row is null ? "reset" : "update",
            EntityKind = "block-settings",
            EntityId = block.Key,
            ContentTypeAlias = block.Alias,
            Detail = row is null
                ? "automatic"
                : $"purpose={row.Purpose}/{row.PurposeSetBy};aiMayUse={row.AiMayUse};fields={fields.Count(f => f.Use is not null)};notes={fields.Count(f => f.Note is not null)}/rev{row.Revision}",
        };
}
