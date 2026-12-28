using Umbraco.Cms.Core.Models.Membership;
using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Health;

public interface IContentHealthAssessmentService
{
    Task<ContentHealthAssessment?> AssessAsync(
        IUser user,
        Guid contentKey,
        string assessmentScope,
        string? culture,
        CancellationToken cancellationToken = default);

    Task<ContentHealthAssessmentPage> AssessPageAsync(
        IUser user,
        ContentHealthQuery query,
        CancellationToken cancellationToken = default);

    Task<ContentHealthSummary> SummarizeAsync(
        IUser user,
        ContentHealthQuery query,
        CancellationToken cancellationToken = default);
}

public sealed class ContentHealthQuery
{
    public const int DefaultTake = 25;
    public const int MaxTake = 100;
    public const int MaxScan = 500;

    public int Skip { get; init; }

    public int Take { get; init; } = DefaultTake;

    public Guid? SiteRootKey { get; init; }

    public string? Culture { get; init; }

    public string AssessmentScope { get; init; } = ContentAssessmentScope.Draft;

    public string? Category { get; init; }

    public string? Severity { get; init; }

    public string? DocumentTypeAlias { get; init; }

    public string? Search { get; init; }

    public int NormalizedSkip => Skip < 0 ? 0 : Skip;

    public int NormalizedTake => Take is < 1 or > MaxTake ? DefaultTake : Take;
}
