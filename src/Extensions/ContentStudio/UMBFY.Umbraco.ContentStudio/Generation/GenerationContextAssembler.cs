using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Semantics;

namespace UMBFY.Umbraco.ContentStudio.Generation;

public interface IGenerationContextAssembler
{
    Task<GenerationContextBundle> AssembleAsync(
        GenerationPlan plan,
        GenerationContentSnapshot content,
        string? brief,
        Guid siteRootKey,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Builds the minimum permitted context: only plan items' current values plus brief and optional brand-voice guidance.
/// Unmapped, excluded and out-of-plan properties are never included.
/// </summary>
public sealed class GenerationContextAssembler : IGenerationContextAssembler
{
    private readonly ISemanticMappingService _mappings;

    public GenerationContextAssembler(ISemanticMappingService mappings)
    {
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
    }

    public async Task<GenerationContextBundle> AssembleAsync(
        GenerationPlan plan,
        GenerationContentSnapshot content,
        string? brief,
        Guid siteRootKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(content);

        if (content.IsExcluded)
        {
            return new GenerationContextBundle
            {
                Brief = Truncate(brief),
                Fields = [],
            };
        }

        var fields = new List<GenerationContextField>(plan.Items.Count);
        foreach (GenerationPlanItem item in plan.Items)
        {
            content.PropertyValues.TryGetValue(item.PropertyAlias, out string? value);
            fields.Add(new GenerationContextField
            {
                Role = item.Role,
                PropertyAlias = item.PropertyAlias,
                EditorKind = item.EditorKind,
                Value = Truncate(value, item.MaxChars ?? 4000),
            });
        }

        string brandVoice = string.Empty;
        IReadOnlyList<SemanticGuidanceView> guidance = await _mappings
            .ListGuidanceAsync(siteRootKey, plan.ContentTypeKey, cancellationToken)
            .ConfigureAwait(false);
        SemanticGuidanceView? voice = guidance.FirstOrDefault(g =>
            string.IsNullOrWhiteSpace(g.Role)
            || string.Equals(g.Role, "brandVoice", StringComparison.OrdinalIgnoreCase));
        if (voice is not null)
            brandVoice = Truncate(voice.GuidanceText, 2000);

        return new GenerationContextBundle
        {
            Brief = Truncate(brief),
            BrandVoice = brandVoice,
            Fields = fields,
        };
    }

    private static string Truncate(string? value, int max = ContentStudioPersistenceConstants.MaxBriefLength)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return value.Length <= max ? value : value[..max];
    }
}
