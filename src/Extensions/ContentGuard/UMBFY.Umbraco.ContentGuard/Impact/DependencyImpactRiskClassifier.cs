using UMBFY.Umbraco.ContentGuard.Findings;

namespace UMBFY.Umbraco.ContentGuard.Impact;

public interface IDependencyImpactRiskClassifier
{
    DependencyImpactRiskClassification Classify(DependencyImpactRiskContext context);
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

public sealed class DependencyImpactRiskClassification
{
    public required ImpactRiskLevel Level { get; init; }
    public required ImpactRiskReason Reason { get; init; }
}

/// <summary>Deterministic risk reason codes for editor-facing explanations.</summary>
public enum ImpactRiskReason
{
    LowNoSignificantInbound = 0,
    MediumReferencedByContent = 1,
    MediumRestrictedImpact = 2,
    MediumMultipleCultures = 3,
    HighReferencedByPublishedContent = 4,
    HighUnhealthyRelationships = 5,
    HighRestrictedPublishedInbound = 6,
    IndeterminateIndex = 7,
    IndeterminateTruncated = 8,
}

/// <summary>
/// Deterministic, non-AI risk rules for Dependency Intelligence.
/// </summary>
public sealed class DependencyImpactRiskClassifier : IDependencyImpactRiskClassifier
{
    public DependencyImpactRiskClassification Classify(DependencyImpactRiskContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.IndexStatus != ImpactIndexStatus.Healthy)
        {
            return new DependencyImpactRiskClassification
            {
                Level = ImpactRiskLevel.Indeterminate,
                Reason = ImpactRiskReason.IndeterminateIndex,
            };
        }

        if (context.IsTruncated)
        {
            return new DependencyImpactRiskClassification
            {
                Level = ImpactRiskLevel.Indeterminate,
                Reason = ImpactRiskReason.IndeterminateTruncated,
            };
        }

        if (context.UnhealthyVisibleCount > 0)
        {
            return new DependencyImpactRiskClassification
            {
                Level = ImpactRiskLevel.High,
                Reason = ImpactRiskReason.HighUnhealthyRelationships,
            };
        }

        if (context.HasRestrictedPublishedInbound)
        {
            return new DependencyImpactRiskClassification
            {
                Level = ImpactRiskLevel.High,
                Reason = ImpactRiskReason.HighRestrictedPublishedInbound,
            };
        }

        if (context.PublishedDirectInboundVisibleCount > 0)
        {
            return new DependencyImpactRiskClassification
            {
                Level = ImpactRiskLevel.High,
                Reason = ImpactRiskReason.HighReferencedByPublishedContent,
            };
        }

        if (context.DirectInboundVisibleCount > 0)
        {
            return new DependencyImpactRiskClassification
            {
                Level = ImpactRiskLevel.Medium,
                Reason = ImpactRiskReason.MediumReferencedByContent,
            };
        }

        if (context.HasRestrictedImpact)
        {
            return new DependencyImpactRiskClassification
            {
                Level = ImpactRiskLevel.Medium,
                Reason = ImpactRiskReason.MediumRestrictedImpact,
            };
        }

        if (context.CulturesAffectedCount > 1)
        {
            return new DependencyImpactRiskClassification
            {
                Level = ImpactRiskLevel.Medium,
                Reason = ImpactRiskReason.MediumMultipleCultures,
            };
        }

        return new DependencyImpactRiskClassification
        {
            Level = ImpactRiskLevel.Low,
            Reason = ImpactRiskReason.LowNoSignificantInbound,
        };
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
