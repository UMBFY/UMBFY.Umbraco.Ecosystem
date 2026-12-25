using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Rules;
using UMBFY.Umbraco.ContentStudio.Health.Scoring;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;

namespace UMBFY.Umbraco.ContentStudio.Health;

public sealed class ContentHealthAssessmentService : IContentHealthAssessmentService
{
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;
    private readonly IContentStudioAccessService _access;
    private readonly ISchemaDiscoveryService _schema;
    private readonly IContentInventoryService _inventory;
    private readonly ContentPublicationState _publication;
    private readonly ContentHealthRuleCatalog _rules;
    private readonly SemanticPropertyResolver _semantics;
    private readonly ILogger<ContentHealthAssessmentService> _logger;

    public ContentHealthAssessmentService(
        IContentService content,
        IIdKeyMap idKeys,
        IContentStudioAccessService access,
        ISchemaDiscoveryService schema,
        IContentInventoryService inventory,
        ContentPublicationState publication,
        ContentHealthRuleCatalog rules,
        SemanticPropertyResolver semantics,
        ILogger<ContentHealthAssessmentService> logger)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _schema = schema ?? throw new ArgumentNullException(nameof(schema));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _publication = publication ?? throw new ArgumentNullException(nameof(publication));
        _rules = rules ?? throw new ArgumentNullException(nameof(rules));
        _semantics = semantics ?? throw new ArgumentNullException(nameof(semantics));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ContentHealthAssessment?> AssessAsync(
        IUser user,
        Guid contentKey,
        string assessmentScope,
        string? culture,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();

        if (contentKey == Guid.Empty
            || !await _access.CanBrowseAsync(user, contentKey, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        IContent? content = ByKey(contentKey);
        if (content is null || content.Trashed)
        {
            return null;
        }

        ContentAccessScope scope = _access.GetScope(user);
        if (!scope.Contains(content.Path))
        {
            return null;
        }

        if (string.Equals(assessmentScope, ContentAssessmentScope.Published, StringComparison.OrdinalIgnoreCase)
            && !_publication.IsPublished(content))
        {
            // Published assessment of unpublished content → empty findings with insufficient evidence.
            SchemaSnapshot snapshot = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
            return EmptyPublishedAssessment(content, culture, snapshot.Fingerprint);
        }

        SchemaSnapshot schema = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        ContentTypeProfile? type = schema.DocumentTypes.FirstOrDefault(t =>
            string.Equals(t.Alias, content.ContentType.Alias, StringComparison.OrdinalIgnoreCase));
        if (type is null)
        {
            return null;
        }

        var titleCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var descriptionCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return AssessContent(content, type, schema.Fingerprint, assessmentScope, culture, titleCounts, descriptionCounts);
    }

    public async Task<ContentHealthAssessmentPage> AssessPageAsync(
        IUser user,
        ContentHealthQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        (List<ContentHealthAssessment> assessments, bool truncated, int scanned) =
            await AssessAuthorizedBatchAsync(user, query, cancellationToken).ConfigureAwait(false);

        IEnumerable<ContentHealthAssessment> filtered = assessments;
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            filtered = filtered.Where(a => a.Findings.Any(f =>
                f.Status == ContentHealthEvaluationStatus.Fail
                && string.Equals(f.Category, query.Category, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(query.Severity))
        {
            filtered = filtered.Where(a => a.Findings.Any(f =>
                f.Status == ContentHealthEvaluationStatus.Fail
                && string.Equals(f.Severity, query.Severity, StringComparison.OrdinalIgnoreCase)));
        }

        List<ContentHealthAssessment> list = filtered
            .OrderByDescending(a => a.CriticalFindingCount)
            .ThenByDescending(a => a.WarningFindingCount)
            .ThenBy(a => a.OverallScore ?? -1)
            .ThenBy(a => a.ContentName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int skip = query.NormalizedSkip;
        int take = query.NormalizedTake;
        return new ContentHealthAssessmentPage
        {
            Items = list.Skip(skip).Take(take).ToArray(),
            Total = list.Count,
            Skip = skip,
            Take = take,
            Truncated = truncated,
            Scanned = scanned,
            ScoringPolicyVersion = ScoringPolicy.Version,
            AssessmentScope = NormalizeScope(query.AssessmentScope),
        };
    }

    public async Task<ContentHealthSummary> SummarizeAsync(
        IUser user,
        ContentHealthQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(query);
        var sw = Stopwatch.StartNew();

        (List<ContentHealthAssessment> assessments, bool truncated, int scanned) =
            await AssessAuthorizedBatchAsync(user, query, cancellationToken).ConfigureAwait(false);

        SchemaSnapshot schema = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        sw.Stop();

        if (assessments.Count == 0)
        {
            return new ContentHealthSummary
            {
                ScoringPolicyVersion = ScoringPolicy.Version,
                AssessmentScope = NormalizeScope(query.AssessmentScope),
                Culture = query.Culture,
                SchemaFingerprint = schema.Fingerprint,
                AssessedCount = 0,
                ScannedCount = scanned,
                Truncated = truncated,
                PagesNeedingImprovement = 0,
                HighPriorityFindingCount = 0,
                AverageOverallScore = null,
                AverageContentQualityScore = null,
                AverageSeoReadinessScore = null,
                AverageAccessibilityMediaScore = null,
                AverageStructureTrustScore = null,
                AverageCoverageRatio = 0,
                InsufficientEvidence = true,
                TopFindings = [],
                RecommendedActions = ["No assessable pages in the current authorization scope."],
                ElapsedMilliseconds = sw.ElapsedMilliseconds,
            };
        }

        double avgCoverage = assessments.Average(a => a.CoverageRatio);
        bool insufficient = truncated || assessments.Count(a => !a.InsufficientEvidence) == 0
                            || avgCoverage < ScoringPolicy.MinimumCoverageRatio;

        static double? Avg(IEnumerable<double?> values)
        {
            double[] present = values.Where(v => v.HasValue).Select(v => v!.Value).ToArray();
            return present.Length == 0 ? null : Math.Round(present.Average(), 1);
        }

        List<ContentHealthFinding> topFindings = assessments
            .SelectMany(a => a.Findings.Where(f => f.Status == ContentHealthEvaluationStatus.Fail)
                .Select(f => f))
            .OrderByDescending(SeverityRank)
            .ThenBy(f => f.RuleId, StringComparer.Ordinal)
            .Take(10)
            .ToList();

        List<string> actions = topFindings
            .Select(f => f.Remediation)
            .Distinct(StringComparer.Ordinal)
            .Take(5)
            .ToList();

        if (truncated)
        {
            actions.Insert(0, "Assessment scan was truncated — site-wide averages cover only the scanned subset.");
        }

        return new ContentHealthSummary
        {
            ScoringPolicyVersion = ScoringPolicy.Version,
            AssessmentScope = NormalizeScope(query.AssessmentScope),
            Culture = query.Culture,
            SchemaFingerprint = schema.Fingerprint,
            AssessedCount = assessments.Count,
            ScannedCount = scanned,
            Truncated = truncated,
            PagesNeedingImprovement = assessments.Count(a =>
                a.CriticalFindingCount > 0
                || a.WarningFindingCount > 0
                || (a.OverallScore is double s && s < ScoringPolicy.ImprovementThreshold)),
            HighPriorityFindingCount = assessments.Sum(a => a.CriticalFindingCount),
            AverageOverallScore = insufficient ? null : Avg(assessments.Select(a => a.OverallScore)),
            AverageContentQualityScore = Avg(assessments.Select(a => a.ContentQualityScore)),
            AverageSeoReadinessScore = Avg(assessments.Select(a => a.SeoReadinessScore)),
            AverageAccessibilityMediaScore = Avg(assessments.Select(a => a.AccessibilityMediaScore)),
            AverageStructureTrustScore = Avg(assessments.Select(a => a.StructureTrustScore)),
            AverageCoverageRatio = Math.Round(avgCoverage, 3),
            InsufficientEvidence = insufficient,
            TopFindings = topFindings,
            RecommendedActions = actions,
            ElapsedMilliseconds = sw.ElapsedMilliseconds,
        };
    }

    private async Task<(List<ContentHealthAssessment> Assessments, bool Truncated, int Scanned)> AssessAuthorizedBatchAsync(
        IUser user,
        ContentHealthQuery query,
        CancellationToken cancellationToken)
    {
        ContentInventoryPage inventory = await _inventory.GetPageAsync(
            user,
            new ContentInventoryQuery
            {
                Skip = 0,
                Take = ContentHealthQuery.MaxScan,
                SiteRootKey = query.SiteRootKey,
                Culture = query.Culture,
                DocumentTypeAlias = query.DocumentTypeAlias,
                Search = query.Search,
                PublicationStatus = string.Equals(
                    query.AssessmentScope,
                    ContentAssessmentScope.Published,
                    StringComparison.OrdinalIgnoreCase)
                    ? PublicationStatuses.Published
                    : null,
            },
            cancellationToken).ConfigureAwait(false);

        SchemaSnapshot schema = await _schema.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
        string scope = NormalizeScope(query.AssessmentScope);

        var titleCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var descriptionCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        List<(IContent Content, ContentTypeProfile Type)> loaded = [];

        foreach (ContentInventoryItem item in inventory.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await _access.CanBrowseAsync(user, item.Key, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            IContent? content = ByKey(item.Key);
            if (content is null || content.Trashed)
            {
                continue;
            }

            if (string.Equals(scope, ContentAssessmentScope.Published, StringComparison.OrdinalIgnoreCase)
                && !_publication.IsPublished(content))
            {
                continue;
            }

            ContentTypeProfile? type = schema.DocumentTypes.FirstOrDefault(t =>
                string.Equals(t.Alias, content.ContentType.Alias, StringComparison.OrdinalIgnoreCase));
            if (type is null)
            {
                continue;
            }

            IndexSemanticText(content, type, query.Culture, SemanticRole.SeoTitle, titleCounts);
            IndexSemanticText(content, type, query.Culture, SemanticRole.SeoDescription, descriptionCounts);
            loaded.Add((content, type));
        }

        List<ContentHealthAssessment> assessments = [];
        foreach ((IContent content, ContentTypeProfile type) in loaded)
        {
            cancellationToken.ThrowIfCancellationRequested();
            assessments.Add(AssessContent(
                content,
                type,
                schema.Fingerprint,
                scope,
                query.Culture,
                titleCounts,
                descriptionCounts));
        }

        return (assessments, inventory.Truncated, inventory.Scanned);
    }

    private ContentHealthAssessment AssessContent(
        IContent content,
        ContentTypeProfile type,
        string fingerprint,
        string assessmentScope,
        string? culture,
        IReadOnlyDictionary<string, int> titleCounts,
        IReadOnlyDictionary<string, int> descriptionCounts)
    {
        var context = new ContentAssessmentContext
        {
            ContentKey = content.Key,
            ContentName = content.Name ?? content.Key.ToString("D"),
            DocumentTypeAlias = type.Alias,
            AssessmentScope = assessmentScope,
            Culture = culture,
            SchemaFingerprint = fingerprint,
            DocumentType = type,
            Semantics = _semantics,
            GetPropertyValue = alias => ReadProperty(content, alias, culture),
            IsPropertyReadable = _ => true, // content already browse-authorized; property-level ACLs not exposed here
            SiblingSeoTitleCounts = titleCounts,
            SiblingSeoDescriptionCounts = descriptionCounts,
        };

        List<ContentHealthFinding> findings = [];
        foreach (IContentHealthRule rule in _rules.All)
        {
            try
            {
                findings.Add(rule.Evaluate(context));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Content Studio health rule {RuleId} failed for {ContentKey}", rule.RuleId, content.Key);
                findings.Add(new ContentHealthFinding
                {
                    RuleId = rule.RuleId,
                    RuleVersion = rule.RuleVersion,
                    Category = rule.Category,
                    Severity = rule.Severity,
                    Status = ContentHealthEvaluationStatus.EvaluationError,
                    Title = "Rule evaluation error",
                    Explanation = "The rule threw while evaluating this page.",
                    Remediation = "Retry later; if it persists, report the rule id to the site administrator.",
                    ScoreWeight = 1,
                });
            }
        }

        foreach (ContentHealthFinding finding in findings)
            finding.FieldNames = FieldNames(finding, context.DocumentType);

        ContentHealthScoreResult scored = ScoringCalculator.Calculate(findings);
        double? Cat(string category) =>
            scored.CategoryScores.FirstOrDefault(c => c.Category == category)?.Score;

        return new ContentHealthAssessment
        {
            ContentKey = content.Key,
            ContentName = content.Name ?? content.Key.ToString("D"),
            DocumentTypeAlias = type.Alias,
            AssessmentScope = assessmentScope,
            Culture = culture,
            ScoringPolicyVersion = ScoringPolicy.Version,
            SchemaFingerprint = fingerprint,
            AssessedUtc = DateTimeOffset.UtcNow,
            OverallScore = scored.OverallScore,
            ContentQualityScore = Cat(ContentHealthCategory.ContentQuality),
            SeoReadinessScore = Cat(ContentHealthCategory.SeoReadiness),
            AccessibilityMediaScore = Cat(ContentHealthCategory.AccessibilityMedia),
            StructureTrustScore = Cat(ContentHealthCategory.StructureTrust),
            CoverageRatio = scored.CoverageRatio,
            InsufficientEvidence = scored.InsufficientEvidence,
            FindingCount = scored.FindingCount,
            CriticalFindingCount = scored.CriticalFindingCount,
            WarningFindingCount = scored.WarningFindingCount,
            Priority = scored.Priority,
            CategoryScores = scored.CategoryScores,
            Findings = findings,
        };
    }

    private void IndexSemanticText(
        IContent content,
        ContentTypeProfile type,
        string? culture,
        string role,
        IDictionary<string, int> counts)
    {
        SemanticPropertyMapping mapping = _semantics.Resolve(type, role);
        if (mapping.PropertyAlias is null)
        {
            return;
        }

        string? text = RuleHelpers.AsText(ReadProperty(content, mapping.PropertyAlias, culture));
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        string key = text.ToLowerInvariant();
        counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
    }

    private object? ReadProperty(IContent content, string alias, string? culture)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(culture))
            {
                return content.GetValue(alias, culture);
            }

            return content.GetValue(alias);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not read property {Alias} on {ContentKey}", alias, content.Key);
            return null;
        }
    }

    private IContent? ByKey(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }

    private static string NormalizeScope(string? scope) =>
        string.Equals(scope, ContentAssessmentScope.Published, StringComparison.OrdinalIgnoreCase)
            ? ContentAssessmentScope.Published
            : ContentAssessmentScope.Draft;

    private static int SeverityRank(ContentHealthFinding finding) => finding.Severity switch
    {
        ContentHealthSeverity.Critical => 3,
        ContentHealthSeverity.Warning => 2,
        ContentHealthSeverity.Advisory => 1,
        _ => 0,
    };

    /// <summary>Rules name fields by alias, one or several, sometimes with what is wrong behind it.</summary>
    internal static IReadOnlyList<string> FieldNames(ContentHealthFinding finding, ContentTypeProfile type)
    {
        string text = $"{finding.PropertyAlias},{finding.EvidenceSummary}";
        HashSet<string> aliases = new(text.Split([',', ';', '/', ':', ' '], StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        return [.. type.Properties.Where(p => aliases.Contains(p.Alias)).Select(p => p.Name).Distinct(StringComparer.Ordinal)];
    }

    private static ContentHealthAssessment EmptyPublishedAssessment(IContent content, string? culture, string fingerprint) =>
        new()
        {
            ContentKey = content.Key,
            ContentName = content.Name ?? content.Key.ToString("D"),
            DocumentTypeAlias = content.ContentType.Alias,
            AssessmentScope = ContentAssessmentScope.Published,
            Culture = culture,
            ScoringPolicyVersion = ScoringPolicy.Version,
            SchemaFingerprint = fingerprint,
            AssessedUtc = DateTimeOffset.UtcNow,
            OverallScore = null,
            CoverageRatio = 0,
            InsufficientEvidence = true,
            FindingCount = 0,
            CriticalFindingCount = 0,
            WarningFindingCount = 0,
            Priority = "low",
            CategoryScores = [],
            Findings =
            [
                new ContentHealthFinding
                {
                    RuleId = "scope.published-unavailable",
                    RuleVersion = "1",
                    Category = ContentHealthCategory.StructureTrust,
                    Severity = ContentHealthSeverity.Info,
                    Status = ContentHealthEvaluationStatus.NotApplicable,
                    Title = "No published version",
                    Explanation = "Published assessment was requested but this content is not published.",
                    Remediation = "Publish the content or switch to draft assessment scope.",
                },
            ],
        };
}
