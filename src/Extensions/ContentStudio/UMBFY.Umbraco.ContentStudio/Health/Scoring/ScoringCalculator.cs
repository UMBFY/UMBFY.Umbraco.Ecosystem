using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Health.Scoring;

public static class ScoringCalculator
{
    public static ContentHealthScoreResult Calculate(IReadOnlyList<ContentHealthFinding> findings)
    {
        ArgumentNullException.ThrowIfNull(findings);

        List<ContentHealthCategoryScore> categories = [];
        foreach ((string category, double weight) in ScoringPolicy.CategoryWeights)
        {
            categories.Add(ScoreCategory(category, findings.Where(f => f.Category == category).ToList()));
        }

        int scoredApplicable = findings.Count(IsScoredStatus);
        int passedOrFailed = findings.Count(f =>
            f.Status is ContentHealthEvaluationStatus.Pass or ContentHealthEvaluationStatus.Fail);
        double coverage = scoredApplicable == 0 ? 0d : (double)passedOrFailed / scoredApplicable;

        bool insufficient = scoredApplicable == 0 || coverage < ScoringPolicy.MinimumCoverageRatio;
        double? overall = null;
        if (!insufficient)
        {
            double weighted = 0;
            double usedWeight = 0;
            foreach (ContentHealthCategoryScore cat in categories)
            {
                if (cat.Score is not double score)
                {
                    continue;
                }

                double weight = ScoringPolicy.CategoryWeights[cat.Category];
                weighted += score * weight;
                usedWeight += weight;
            }

            overall = usedWeight <= 0 ? null : Math.Round(weighted / usedWeight, 1);
            if (overall is null)
            {
                insufficient = true;
            }
        }

        int critical = findings.Count(f =>
            f.Status == ContentHealthEvaluationStatus.Fail && f.Severity == ContentHealthSeverity.Critical);
        int warning = findings.Count(f =>
            f.Status == ContentHealthEvaluationStatus.Fail && f.Severity == ContentHealthSeverity.Warning);
        string priority = ResolvePriority(critical, warning, overall);

        return new ContentHealthScoreResult(
            OverallScore: insufficient ? null : overall,
            CategoryScores: categories,
            CoverageRatio: Math.Round(coverage, 3),
            InsufficientEvidence: insufficient,
            FindingCount: findings.Count(f => f.Status == ContentHealthEvaluationStatus.Fail),
            CriticalFindingCount: critical,
            WarningFindingCount: warning,
            Priority: priority);
    }

    private static ContentHealthCategoryScore ScoreCategory(string category, IReadOnlyList<ContentHealthFinding> findings)
    {
        int applicable = findings.Count(IsScoredStatus);
        int passed = findings.Count(f => f.Status == ContentHealthEvaluationStatus.Pass);
        int failed = findings.Count(f => f.Status == ContentHealthEvaluationStatus.Fail);
        int unknown = findings.Count(f =>
            f.Status is ContentHealthEvaluationStatus.Unknown
                or ContentHealthEvaluationStatus.PermissionRestricted
                or ContentHealthEvaluationStatus.EvaluationError);
        int na = findings.Count(f => f.Status == ContentHealthEvaluationStatus.NotApplicable);
        int decided = passed + failed;
        double coverage = applicable == 0 ? 0d : (double)decided / applicable;
        double? score = null;
        if (decided > 0)
        {
            score = Math.Round(100d * passed / decided, 1);
        }

        return new ContentHealthCategoryScore
        {
            Category = category,
            Score = score,
            ApplicableRules = applicable,
            PassedRules = passed,
            FailedRules = failed,
            UnknownRules = unknown,
            NotApplicableRules = na,
            CoverageRatio = Math.Round(coverage, 3),
        };
    }

    private static bool IsScoredStatus(ContentHealthFinding finding) =>
        finding.Status is ContentHealthEvaluationStatus.Pass
            or ContentHealthEvaluationStatus.Fail
            or ContentHealthEvaluationStatus.Unknown
            or ContentHealthEvaluationStatus.PermissionRestricted
            or ContentHealthEvaluationStatus.EvaluationError;

    private static string ResolvePriority(int critical, int warning, double? overall)
    {
        if (critical > 0)
        {
            return "high";
        }

        if (warning > 0 || (overall is double score && score < ScoringPolicy.ImprovementThreshold))
        {
            return "medium";
        }

        return "low";
    }
}

public readonly record struct ContentHealthScoreResult(
    double? OverallScore,
    IReadOnlyList<ContentHealthCategoryScore> CategoryScores,
    double CoverageRatio,
    bool InsufficientEvidence,
    int FindingCount,
    int CriticalFindingCount,
    int WarningFindingCount,
    string Priority);
