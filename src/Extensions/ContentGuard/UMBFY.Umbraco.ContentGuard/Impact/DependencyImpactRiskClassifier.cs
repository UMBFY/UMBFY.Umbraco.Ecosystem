using UMBFY.Umbraco.ContentGuard.Findings;

namespace UMBFY.Umbraco.ContentGuard.Impact;

public interface IDependencyImpactRiskClassifier
{
    ImpactRiskLevel Classify(DependencyImpactRiskContext context);
}

public sealed class DependencyImpactRiskContext
{
    public required ImpactIndexStatus IndexStatus { get; init; }
    public required bool IsTruncated { get; init; }
    public required int DirectInboundVisibleCount { get; init; }
    public required int PublishedDirectInboundVisibleCount { get; init; }
    public required int UnhealthyVisibleCount { get; init; }
    public required int CulturesAffectedCount { get; init; }
    public required bool HasRestrictedImpact { get; init; }
    public required bool HasRestrictedPublishedInbound { get; init; }
}

/// <summary>
/// Deterministic, non-AI risk rules for Dependency Intelligence.
/// </summary>
public sealed class DependencyImpactRiskClassifier : IDependencyImpactRiskClassifier
{
    public ImpactRiskLevel Classify(DependencyImpactRiskContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.IndexStatus != ImpactIndexStatus.Healthy || context.IsTruncated)
            return ImpactRiskLevel.Indeterminate;

        if (context.UnhealthyVisibleCount > 0
            || context.HasRestrictedPublishedInbound
            || context.PublishedDirectInboundVisibleCount > 0)
        {
            return ImpactRiskLevel.High;
        }

        if (context.DirectInboundVisibleCount > 0
            || context.CulturesAffectedCount > 1
            || context.HasRestrictedImpact)
        {
            return ImpactRiskLevel.Medium;
        }

        return ImpactRiskLevel.Low;
    }
}

internal static class ImpactRelationshipHealthMapper
{
    public static ImpactRelationshipHealth FromFindings(IReadOnlyList<ContentGuardFinding> findings)
    {
        if (findings.Count == 0)
            return ImpactRelationshipHealth.Healthy;

        var worst = ImpactRelationshipHealth.Healthy;
        foreach (var finding in findings)
        {
            var mapped = MapCode(finding.Code);
            if ((int)mapped > (int)worst)
                worst = mapped;
        }

        return worst;
    }

    private static ImpactRelationshipHealth MapCode(ContentGuardFindingCode code) =>
        code switch
        {
            ContentGuardFindingCode.MissingTarget => ImpactRelationshipHealth.Missing,
            ContentGuardFindingCode.TrashedTarget => ImpactRelationshipHealth.Trashed,
            ContentGuardFindingCode.UnpublishedTarget => ImpactRelationshipHealth.Unpublished,
            ContentGuardFindingCode.UnavailableMedia => ImpactRelationshipHealth.Missing,
            ContentGuardFindingCode.UnresolvableDependency => ImpactRelationshipHealth.Unresolvable,
            ContentGuardFindingCode.TargetCultureMissing
                or ContentGuardFindingCode.TargetCultureUnpublished
                or ContentGuardFindingCode.CultureFallbackUnavailable
                or ContentGuardFindingCode.CultureStateUnresolvable => ImpactRelationshipHealth.CultureInvalid,
            ContentGuardFindingCode.IndexUnavailable
                or ContentGuardFindingCode.IndexUnhealthy => ImpactRelationshipHealth.Indeterminate,
            _ => ImpactRelationshipHealth.Indeterminate,
        };
}
