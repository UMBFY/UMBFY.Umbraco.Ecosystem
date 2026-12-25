using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Scoring;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ScoringCalculatorTests
{
    private static ContentHealthFinding Finding(string category, string status, string severity = ContentHealthSeverity.Warning) =>
        HealthTestData.Finding(category, status, severity);

    private static ContentHealthCategoryScore Category(ContentHealthScoreResult result, string category) =>
        Assert.Single(result.CategoryScores, c => c.Category == category);

    [Fact]
    public void PolicyVersion_IsProvisional()
    {
        Assert.Equal("content-health-v1-provisional", ScoringPolicy.Version);
    }

    [Fact]
    public void CategoryWeights_SumToOne()
    {
        Assert.Equal(1.0, ScoringPolicy.CategoryWeights.Values.Sum(), precision: 6);
    }

    [Fact]
    public void Calculate_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ScoringCalculator.Calculate(null!));
    }

    [Fact]
    public void EmptyFindings_AreInsufficientEvidence_NotAHundred()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate([]);

        Assert.True(result.InsufficientEvidence);
        Assert.Null(result.OverallScore);
        Assert.Equal(0d, result.CoverageRatio);
        Assert.Equal(0, result.FindingCount);
        Assert.Equal(ScoringPolicy.CategoryWeights.Count, result.CategoryScores.Count);
        Assert.All(result.CategoryScores, c => Assert.Null(c.Score));
    }

    [Fact]
    public void OnlyNotApplicableFindings_AreInsufficientEvidence()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.NotApplicable),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.NotApplicable),
        ]);

        Assert.True(result.InsufficientEvidence);
        Assert.Null(result.OverallScore);
        Assert.All(result.CategoryScores, c => Assert.Equal(0, c.ApplicableRules));
        Assert.Equal(1, Category(result, ContentHealthCategory.ContentQuality).NotApplicableRules);
    }

    [Fact]
    public void AllPass_ScoresOneHundred_WithLowPriority()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.AccessibilityMedia, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.StructureTrust, ContentHealthEvaluationStatus.Pass),
        ]);

        Assert.False(result.InsufficientEvidence);
        Assert.Equal(100d, result.OverallScore);
        Assert.Equal(1d, result.CoverageRatio);
        Assert.Equal(0, result.FindingCount);
        Assert.Equal("low", result.Priority);
    }

    [Fact]
    public void AllFail_ScoresZero_WithHighPriorityWhenCritical()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Fail, ContentHealthSeverity.Critical),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Fail),
        ]);

        Assert.False(result.InsufficientEvidence);
        Assert.Equal(0d, result.OverallScore);
        Assert.Equal(2, result.FindingCount);
        Assert.Equal(1, result.CriticalFindingCount);
        Assert.Equal(1, result.WarningFindingCount);
        Assert.Equal("high", result.Priority);
    }

    [Fact]
    public void OverallScore_IsWeightedAverageOverScoredCategoriesOnly()
    {
        // Content quality (0.30) passes, accessibility (0.20) fails; SEO/structure have no evidence.
        // (100 * 0.30 + 0 * 0.20) / 0.50 = 60
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.AccessibilityMedia, ContentHealthEvaluationStatus.Fail),
        ]);

        Assert.Equal(60d, result.OverallScore);
        Assert.Null(Category(result, ContentHealthCategory.SeoReadiness).Score);
        Assert.Null(Category(result, ContentHealthCategory.StructureTrust).Score);
    }

    [Fact]
    public void CategoryScore_IsPassedOverDecided()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Fail),
        ]);

        ContentHealthCategoryScore seo = Category(result, ContentHealthCategory.SeoReadiness);
        Assert.Equal(66.7, seo.Score);
        Assert.Equal(3, seo.ApplicableRules);
        Assert.Equal(2, seo.PassedRules);
        Assert.Equal(1, seo.FailedRules);
    }

    [Theory]
    [InlineData(ContentHealthEvaluationStatus.Unknown)]
    [InlineData(ContentHealthEvaluationStatus.PermissionRestricted)]
    [InlineData(ContentHealthEvaluationStatus.EvaluationError)]
    public void UnassessedRules_AreNotCountedAsFailures(string status)
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.ContentQuality, status),
        ]);

        ContentHealthCategoryScore quality = Category(result, ContentHealthCategory.ContentQuality);
        Assert.Equal(100d, quality.Score);
        Assert.Equal(1, quality.UnknownRules);
        Assert.Equal(0, quality.FailedRules);
        Assert.Equal(0.5, quality.CoverageRatio);
        Assert.Equal(0, result.FindingCount);
    }

    [Fact]
    public void CoverageBelowMinimum_WithholdsOverallScore()
    {
        // 1 decided out of 4 scored rules = 0.25 < 0.35.
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Unknown),
            Finding(ContentHealthCategory.AccessibilityMedia, ContentHealthEvaluationStatus.PermissionRestricted),
            Finding(ContentHealthCategory.StructureTrust, ContentHealthEvaluationStatus.EvaluationError),
        ]);

        Assert.True(result.InsufficientEvidence);
        Assert.Null(result.OverallScore);
        Assert.Equal(0.25, result.CoverageRatio);
        Assert.True(result.CoverageRatio < ScoringPolicy.MinimumCoverageRatio);
    }

    [Fact]
    public void CoverageAtMinimum_IsSufficient()
    {
        // 4 decided out of 10 scored rules = 0.4 >= 0.35.
        List<ContentHealthFinding> findings =
        [
            .. Enumerable.Repeat(Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass), 4),
            .. Enumerable.Repeat(Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Unknown), 6),
        ];

        ContentHealthScoreResult result = ScoringCalculator.Calculate(findings);

        Assert.False(result.InsufficientEvidence);
        Assert.Equal(100d, result.OverallScore);
        Assert.Equal(0.4, result.CoverageRatio);
    }

    [Fact]
    public void NotApplicableRules_DoNotAffectCoverageOrScore()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.NotApplicable),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.NotApplicable),
        ]);

        Assert.Equal(1d, result.CoverageRatio);
        Assert.Equal(100d, result.OverallScore);
        Assert.Equal(1, Category(result, ContentHealthCategory.ContentQuality).NotApplicableRules);
        Assert.Equal(0, Category(result, ContentHealthCategory.SeoReadiness).ApplicableRules);
    }

    [Fact]
    public void WarningFailure_GivesMediumPriority()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Fail, ContentHealthSeverity.Warning),
        ]);

        Assert.Equal("medium", result.Priority);
        Assert.Equal(1, result.WarningFindingCount);
        Assert.Equal(0, result.CriticalFindingCount);
    }

    [Fact]
    public void AdvisoryFailure_BelowImprovementThreshold_GivesMediumPriority()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Fail, ContentHealthSeverity.Advisory),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Pass),
        ]);

        Assert.Equal(50d, result.OverallScore);
        Assert.True(result.OverallScore < ScoringPolicy.ImprovementThreshold);
        Assert.Equal("medium", result.Priority);
    }

    [Fact]
    public void AdvisoryFailure_AboveImprovementThreshold_StaysLowPriority()
    {
        List<ContentHealthFinding> findings =
        [
            .. Enumerable.Repeat(Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Pass), 9),
            Finding(ContentHealthCategory.SeoReadiness, ContentHealthEvaluationStatus.Fail, ContentHealthSeverity.Advisory),
        ];

        ContentHealthScoreResult result = ScoringCalculator.Calculate(findings);

        Assert.Equal(90d, result.OverallScore);
        Assert.Equal("low", result.Priority);
    }

    [Fact]
    public void CriticalSeverityOnPassingRule_DoesNotRaisePriority()
    {
        ContentHealthScoreResult result = ScoringCalculator.Calculate(
        [
            Finding(ContentHealthCategory.ContentQuality, ContentHealthEvaluationStatus.Pass, ContentHealthSeverity.Critical),
        ]);

        Assert.Equal(0, result.CriticalFindingCount);
        Assert.Equal("low", result.Priority);
    }
}
