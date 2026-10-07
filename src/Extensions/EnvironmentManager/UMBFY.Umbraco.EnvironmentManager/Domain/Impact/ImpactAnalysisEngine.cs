using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>
/// Pure impact/risk engine over ENV-03 comparison + ENV-05 dependency analysis.
/// Does not query Umbraco, HTTP, or persistence.
/// </summary>
public sealed class ImpactAnalysisEngine
{
    private readonly IReadOnlyList<IImpactRule> _rules;
    private readonly ImpactRiskPolicy _policy;

    public ImpactAnalysisEngine(IEnumerable<IImpactRule>? rules = null)
        : this(rules, ImpactRiskPolicy.Default)
    {
    }

    public ImpactAnalysisEngine(IEnumerable<IImpactRule>? rules, ImpactRiskPolicy policy)
    {
        IImpactRule[] resolved = (rules ?? Array.Empty<IImpactRule>()).ToArray();
        _rules = resolved.Length > 0 ? resolved : CreateDefaultRules();
        _policy = policy ?? ImpactRiskPolicy.Default;
    }

    public static IReadOnlyList<IImpactRule> CreateDefaultRules() =>
    [
        new ChangeNatureRiskRule(),
        new DestructiveFieldRiskRule(),
        new BlastRadiusRiskRule(),
        new MissingRequiredDependencyRiskRule(),
        new DependencyResolutionRiskRule(),
        new DriftContextRiskRule(),
    ];

    public ImpactAnalysis Analyze(
        EnvironmentComparison comparison,
        DependencyAnalysis dependencyAnalysis,
        Guid? analysisId = null,
        DateTimeOffset? createdUtc = null,
        bool targetHasActiveDrift = false)
    {
        Ensure.NotNull(comparison, nameof(comparison));
        Ensure.NotNull(dependencyAnalysis, nameof(dependencyAnalysis));

        var context = new ImpactAnalysisContext(comparison, dependencyAnalysis, _policy, targetHasActiveDrift);
        var findings = new List<ImpactFinding>();
        bool truncated = dependencyAnalysis.Truncated;
        string? truncationDetail = dependencyAnalysis.TruncationDetail;

        foreach (EnvironmentDifference difference in comparison.Differences
            .Where(d => d.State != DifferenceState.Unchanged)
            .OrderBy(d => d.StableKey, StringComparer.Ordinal)
            .ThenBy(d => (int)d.State))
        {
            findings.Add(BuildFinding(difference, context));
        }

        ImpactSummary summary = BuildSummary(findings, context);
        string fingerprint = ImpactFingerprint.Compute(
            ImpactAnalysisSchemaVersion.CurrentLabel,
            _policy.PolicyVersion,
            comparison.ComparisonFingerprint,
            dependencyAnalysis.GraphFingerprint,
            findings);

        return new ImpactAnalysis(
            analysisId ?? Guid.NewGuid(),
            comparison.Id,
            comparison.SourceSnapshotId,
            comparison.TargetSnapshotId,
            createdUtc ?? DateTimeOffset.UtcNow,
            ImpactAnalysisSchemaVersion.CurrentLabel,
            _policy.PolicyVersion,
            comparison.ComparisonFingerprint,
            dependencyAnalysis.GraphFingerprint,
            fingerprint,
            findings,
            summary,
            truncated,
            truncationDetail,
            targetHasActiveDrift);
    }

    private ImpactFinding BuildFinding(EnvironmentDifference difference, ImpactAnalysisContext context)
    {
        var factors = new List<RiskFactor>();
        foreach (IImpactRule rule in _rules.OrderBy(r => r.Code, StringComparer.Ordinal))
        {
            factors.AddRange(rule.Evaluate(difference, context));
        }

        // Deduplicate by code + evidence
        factors = factors
            .GroupBy(f => $"{f.Code}|{f.Evidence ?? string.Empty}|{f.Message}", StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(f => f.Code, StringComparer.Ordinal)
            .ThenBy(f => f.Message, StringComparer.Ordinal)
            .ThenBy(f => f.Evidence, StringComparer.Ordinal)
            .Take(context.Policy.MaxRiskFactors)
            .ToList();

        int score = Math.Clamp(factors.Sum(f => f.Contribution), 0, context.Policy.MaxScore);
        ImpactRiskLevel level = context.Policy.LevelForScore(score);
        bool blocking = factors.Any(f => f.BlocksAutomaticPlanning);
        ImpactDisposition disposition = blocking ? ImpactDisposition.Blocking : ImpactDisposition.Advisory;

        IReadOnlyList<DestructiveChange> destructive = difference.State == DifferenceState.Removed
            ?
            [
                new DestructiveChange("ItemRemoved", "Item is being removed from the intended target state.", difference.StableKey),
            ]
            : ChangeNatureClassifier.DetectDestructiveFieldChanges(difference);

        ChangeNature nature = ChangeNatureClassifier.Classify(difference, destructive);

        string rootKey = difference.Target?.StableKey
            ?? difference.Source?.StableKey
            ?? difference.StableKey;
        DependencyTraversal.TraversalResult dependents = context.GetDependents(rootKey);
        IReadOnlyList<string> direct = dependents.Direct
            .OrderBy(s => s, StringComparer.Ordinal)
            .Take(context.Policy.MaxDependentsReturned)
            .ToArray();
        IReadOnlyList<string> transitive = dependents.Transitive
            .OrderBy(s => s, StringComparer.Ordinal)
            .Take(context.Policy.MaxDependentsReturned)
            .ToArray();

        IReadOnlyList<MissingDependency> missing = context.GetMissingFor(difference.StableKey);
        string[] missingKeys = missing
            .Where(m => !context.ProjectedChangeSet.SuppliesDependency(m.MissingStableKey, m.MissingLogicalIdentity, null))
            .Select(m => m.MissingStableKey)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
        string[] satisfiedMissing = missing
            .Where(m => context.ProjectedChangeSet.SuppliesDependency(m.MissingStableKey, m.MissingLogicalIdentity, null))
            .Select(m => m.MissingStableKey)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

        string[] broken = difference.State == DifferenceState.Removed
            ? direct.ToArray()
            : Array.Empty<string>();

        var reasons = factors.Select(f => f.Message).Distinct(StringComparer.Ordinal).ToArray();
        var evidence = factors
            .Select(f => f.Evidence)
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Cast<string>()
            .Concat(destructive.Select(d => d.EvidencePath).Where(e => !string.IsNullOrWhiteSpace(e)).Cast<string>())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

        if (satisfiedMissing.Length > 0)
        {
            evidence = evidence.Concat(satisfiedMissing.Select(s => "changeSet:" + s)).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToArray();
        }

        string displayName = difference.Source?.DisplayName
            ?? difference.Target?.DisplayName
            ?? difference.StableKey;

        // Deterministic finding id from comparison + stable key (not random)
        Guid findingId = CreateDeterministicId(context.Comparison.Id, difference.StableKey, difference.State);

        return new ImpactFinding(
            findingId,
            difference.StableKey,
            difference.Kind,
            difference.State,
            displayName,
            nature,
            level,
            score,
            disposition,
            blocking,
            direct,
            transitive,
            missingKeys,
            broken,
            destructive,
            factors,
            reasons,
            evidence,
            truncated: dependents.Truncated);
    }

    private static ImpactSummary BuildSummary(IReadOnlyList<ImpactFinding> findings, ImpactAnalysisContext context)
    {
        int info = findings.Count(f => f.RiskLevel == ImpactRiskLevel.Info);
        int low = findings.Count(f => f.RiskLevel == ImpactRiskLevel.Low);
        int medium = findings.Count(f => f.RiskLevel == ImpactRiskLevel.Medium);
        int high = findings.Count(f => f.RiskLevel == ImpactRiskLevel.High);
        int critical = findings.Count(f => f.RiskLevel == ImpactRiskLevel.Critical);
        int blocking = findings.Count(f => f.BlocksAutomaticPlanning);
        int advisory = findings.Count - blocking;
        int destructive = findings.Count(f => f.ChangeNature == ChangeNature.Destructive || f.DestructiveChanges.Count > 0);
        int missing = findings.Sum(f => f.MissingDependencies.Count);
        int affected = findings.SelectMany(f => f.TransitiveDependents).Distinct(StringComparer.Ordinal).Count();
        int conflicts = findings.Count(f => f.ChangeNature == ChangeNature.Conflict);
        int unknown = findings.Count(f => f.ChangeNature == ChangeNature.Unknown);

        ImpactRiskLevel overall = findings.Count == 0
            ? ImpactRiskLevel.Info
            : findings.Max(f => f.RiskLevel);

        PlanningReadiness readiness;
        if (blocking > 0)
        {
            readiness = PlanningReadiness.Blocked;
        }
        else if (findings.Any(f => f.RiskLevel is ImpactRiskLevel.High or ImpactRiskLevel.Critical))
        {
            readiness = PlanningReadiness.ReadyWithWarnings;
        }
        else
        {
            readiness = PlanningReadiness.Ready;
        }

        return new ImpactSummary(
            findings.Count,
            info,
            low,
            medium,
            high,
            critical,
            blocking,
            advisory,
            destructive,
            missing,
            affected,
            conflicts,
            unknown,
            overall,
            readiness,
            findings.GroupBy(f => f.Kind.ToString()).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal),
            findings.GroupBy(f => f.DifferenceState.ToString()).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal),
            findings.GroupBy(f => f.ChangeNature.ToString()).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal));
    }

    private static Guid CreateDeterministicId(Guid comparisonId, string stableKey, DifferenceState state)
    {
        string material = $"{comparisonId:D}|{stableKey}|{(int)state}|impact-finding-v1";
        byte[] hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(material));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        return new Guid(guidBytes);
    }
}
