using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Semantics;

namespace UMBFY.Umbraco.ContentStudio.Generation;

public interface IGenerationPlanBuilder
{
    Task<GenerationPlan> BuildAsync(
        GenerationContentSnapshot content,
        Guid siteRootKey,
        string? culture,
        IReadOnlyList<string> requestedRoles,
        string? schemaFingerprint,
        int mappingRevision,
        CancellationToken cancellationToken = default);
}

public sealed class GenerationPlanBuilder : IGenerationPlanBuilder
{
    private readonly ISchemaDiscoveryService _schema;
    private readonly ISemanticMappingService _mappings;

    public GenerationPlanBuilder(ISchemaDiscoveryService schema, ISemanticMappingService mappings)
    {
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
    }

    public async Task<GenerationPlan> BuildAsync(
        GenerationContentSnapshot content,
        Guid siteRootKey,
        string? culture,
        IReadOnlyList<string> requestedRoles,
        string? schemaFingerprint,
        int mappingRevision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(requestedRoles);

        SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        // Always stamp live schema/mapping fences onto the plan. Callers may pass expected
        // fingerprint/revision for comparison at submit/execute — never overwrite live reality.
        string liveSchemaFingerprint = snapshot.Fingerprint?.Trim() ?? string.Empty;
        ContentTypeProfile? type = snapshot.DocumentTypes
            .Concat(snapshot.ElementTypes)
            .FirstOrDefault(t => t.Key == content.ContentTypeKey)
            ?? snapshot.DocumentTypes.FirstOrDefault(t =>
                string.Equals(t.Alias, content.ContentTypeAlias, StringComparison.OrdinalIgnoreCase));

        var items = new List<GenerationPlanItem>();
        var unsupported = new List<GenerationUnsupportedTarget>();

        if (type is null)
        {
            foreach (string role in requestedRoles)
            {
                unsupported.Add(new GenerationUnsupportedTarget
                {
                    Role = role,
                    Reason = "Content type was not found in the schema snapshot.",
                });
            }

            return EmptyPlan(content, liveSchemaFingerprint, mappingRevision: 0, culture, unsupported);
        }

        SemanticEffectiveMappingsResponse effective = await _mappings
            .GetEffectiveAsync(type.Key, siteRootKey, culture, cancellationToken)
            .ConfigureAwait(false);
        // Effective set fingerprint (not Max(revision)) so independent lower-revision edits drift the fence.
        int liveMappingRevision = EffectiveMappingFingerprint.ComputeRevision(
            type.Key,
            siteRootKey,
            culture,
            effective.Mappings);
        // Preserve unused parameters for API compatibility (expected fences validated by callers).
        _ = schemaFingerprint;
        _ = mappingRevision;

        IReadOnlyList<string> roles = requestedRoles.Count > 0
            ? requestedRoles
            : GenerationSupportedRoles.TextRoles;

        foreach (string role in roles.Distinct(StringComparer.Ordinal))
        {
            if (!GenerationSupportedRoles.IsSupported(role))
            {
                unsupported.Add(new GenerationUnsupportedTarget
                {
                    Role = role,
                    Reason = "Role is not a supported M3.4 text/SEO generation target.",
                });
                continue;
            }

            SemanticMappingView? mapping = effective.Mappings
                .FirstOrDefault(m => string.Equals(m.Role, role, StringComparison.Ordinal));

            if (mapping is null || !mapping.IsWriteEligible)
            {
                unsupported.Add(new GenerationUnsupportedTarget
                {
                    Role = role,
                    PropertyAlias = mapping?.PropertyAlias,
                    Reason = mapping is null
                        ? "No explicit Valid mapping for this role."
                        : $"Mapping is not write-eligible (status={mapping.Status}, confidence={mapping.Confidence}).",
                });
                continue;
            }

            PropertyCapability? property = type.Properties
                .FirstOrDefault(p => string.Equals(p.Alias, mapping.PropertyAlias, StringComparison.OrdinalIgnoreCase)
                    || (mapping.PropertyTypeKey is Guid key && key != Guid.Empty && p.Key == key));

            if (property is null || !property.Supported || !GenerationSupportedEditorKinds.IsTextPrimitive(property.Kind))
            {
                unsupported.Add(new GenerationUnsupportedTarget
                {
                    Role = role,
                    PropertyAlias = mapping.PropertyAlias,
                    Reason = property is null
                        ? "Mapped property was not found on the content type."
                        : $"Editor kind '{property.Kind}' is not a supported text primitive in this release.",
                });
                continue;
            }

            if (!SemanticRoleCompatibility.IsKindPlausible(role, property.Kind)
                && property.Kind is not (PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.RichText))
            {
                unsupported.Add(new GenerationUnsupportedTarget
                {
                    Role = role,
                    PropertyAlias = property.Alias,
                    Reason = $"Editor kind '{property.Kind}' is not plausible for role '{role}'.",
                });
                continue;
            }

            content.PropertyValues.TryGetValue(property.Alias, out string? current);
            items.Add(new GenerationPlanItem
            {
                Role = role,
                PropertyTypeKey = property.Key != Guid.Empty ? property.Key : (mapping.PropertyTypeKey ?? Guid.Empty),
                PropertyAlias = property.Alias,
                EditorKind = property.Kind,
                PropertyEditorAlias = property.PropertyEditorAlias,
                BindingFingerprint = string.IsNullOrWhiteSpace(mapping.BindingFingerprint)
                    ? BindingFingerprint.ForProperty(type, property, role)
                    : mapping.BindingFingerprint,
                Mandatory = property.Mandatory,
                MaxChars = ResolveMaxChars(role, property),
                ValidationRegExp = property.ValidationRegExp,
                CurrentValue = current,
                Name = property.Name,
            });
        }

        return new GenerationPlan
        {
            ContentKey = content.ContentKey,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = culture?.Trim() ?? string.Empty,
            ContentVersionId = content.ContentVersionId,
            ContentUpdateUtc = content.UpdateUtc,
            SchemaFingerprint = liveSchemaFingerprint,
            MappingRevision = liveMappingRevision,
            Items = items,
            Unsupported = unsupported,
        };
    }

    private static int? ResolveMaxChars(string role, PropertyCapability property)
    {
        if (property.Constraints?.MaxChars is int configured && configured > 0)
            return configured;

        return role switch
        {
            SemanticRole.SeoTitle or SemanticRole.SocialTitle => 70,
            SemanticRole.SeoDescription or SemanticRole.SocialDescription => 320,
            SemanticRole.PageHeading or SemanticRole.SupportingHeading => 200,
            SemanticRole.MainContent => 50_000,
            _ => property.Kind switch
            {
                PropertyEditorKind.ShortText => 500,
                PropertyEditorKind.LongText => 10_000,
                PropertyEditorKind.RichText => 50_000,
                _ => 2000,
            },
        };
    }

    private static GenerationPlan EmptyPlan(
        GenerationContentSnapshot content,
        string? schemaFingerprint,
        int mappingRevision,
        string? culture,
        IReadOnlyList<GenerationUnsupportedTarget> unsupported) =>
        new()
        {
            ContentKey = content.ContentKey,
            ContentTypeKey = content.ContentTypeKey,
            ContentTypeAlias = content.ContentTypeAlias,
            Culture = culture?.Trim() ?? string.Empty,
            ContentVersionId = content.ContentVersionId,
            ContentUpdateUtc = content.UpdateUtc,
            SchemaFingerprint = schemaFingerprint?.Trim() ?? string.Empty,
            MappingRevision = mappingRevision,
            Items = [],
            Unsupported = unsupported,
        };
}
