namespace UMBFY.Ecosystem.Application.Contracts;

/// <summary>Admin › Usage: what the websites that share anonymous usage statistics run.</summary>
public sealed class AdminUsageSummaryDto
{
    /// <summary>Reporting window in days (sites seen in that window count as active).</summary>
    public int Days { get; init; }

    public int ActiveSites { get; init; }

    /// <summary>Sites that ever reported (any time).</summary>
    public int AllTimeSites { get; init; }

    public IReadOnlyList<AdminUsagePackageDto> Packages { get; init; } = [];

    public IReadOnlyList<AdminUsageCountDto> UmbracoMajors { get; init; } = [];

    public IReadOnlyList<AdminUsageCountDto> Environments { get; init; } = [];
}

public sealed class AdminUsagePackageDto
{
    public required string PackageId { get; init; }

    public int Sites { get; init; }

    public IReadOnlyList<AdminUsageCountDto> Versions { get; init; } = [];
}

public sealed class AdminUsageCountDto
{
    public required string Name { get; init; }

    public int Count { get; init; }
}
