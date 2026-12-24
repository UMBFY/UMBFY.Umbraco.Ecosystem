using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Semantics;

/// <summary>Finds the roles that nobody decided. A decision, a clear match and "not used" are never offered to AI.</summary>
public sealed class AiMappingGaps
{
    private readonly ISchemaDiscoveryService _schema;
    private readonly ISemanticMappingStore _store;
    private readonly SemanticPropertyResolver _resolver;

    public AiMappingGaps(ISchemaDiscoveryService schema, ISemanticMappingStore store, SemanticPropertyResolver resolver)
    {
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    }

    internal async Task<IReadOnlyList<AiMappingType>> FindAsync(Guid? contentTypeKey, CancellationToken cancellationToken)
    {
        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SemanticMappingDto> rows = await _store.ListMappingsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return
        [
            .. snapshot.DocumentTypes
                .Where(t => !t.IsElement && (contentTypeKey is null || t.Key == contentTypeKey))
                .Select(t => Read(t, rows))
                .Where(t => t.Gaps.Count > 0)
                .OrderBy(t => t.Type.Alias, StringComparer.Ordinal),
        ];
    }

    private AiMappingType Read(ContentTypeProfile type, IReadOnlyList<SemanticMappingDto> rows)
    {
        SemanticPropertyMapping[] roles =
        [
            .. SemanticRole.PropertyRoles.Select(role => _resolver.Resolve(
                type, role, Guid.Empty, culture: null, compositionMappings: rows, typeMappings: rows)),
        ];
        bool Open(SemanticPropertyMapping m) => m.Confidence is SemanticMappingConfidence.Suggested or SemanticMappingConfidence.Unmapped;
        Dictionary<string, string> inUse = roles
            .Where(m => !Open(m) && m.PropertyAlias is not null)
            .ToDictionary(m => m.Role, m => m.PropertyAlias!, StringComparer.Ordinal);
        PropertyCapability[] free =
            [.. type.Properties.Where(p => p.Supported && !inUse.Values.Contains(p.Alias, StringComparer.OrdinalIgnoreCase))];
        return new AiMappingType(
            type,
            [
                .. roles.Where(Open)
                    .Select(m => new AiMappingGap(m.Role, [.. free.Where(p => SemanticPropertyResolver.IsGenerationWriteCompatible(m.Role, p))]))
                    .Where(g => g.Candidates.Count > 0),
            ],
            inUse);
    }
}
