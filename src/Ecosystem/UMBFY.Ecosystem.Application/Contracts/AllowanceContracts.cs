namespace UMBFY.Ecosystem.Application.Contracts;

/// <summary>What a website's plan allows for one package.</summary>
public sealed class PackageAllowancesDto
{
    public required string PackageId { get; init; }

    /// <summary>False when the website has no usable licence for the package, so nothing is allowed.</summary>
    public bool Licensed { get; init; }

    public string? PlanName { get; init; }

    /// <summary>The limited allowances. A key that is not here is not limited on this plan.</summary>
    public IReadOnlyList<AllowanceDto> Allowances { get; init; } = [];
}

public sealed class AllowanceDto
{
    public required string Key { get; init; }

    public int Limit { get; init; }

    public int Used { get; init; }

    public int Remaining { get; init; }
}

/// <summary>The package's own ids for pieces of work, one per unit.</summary>
public sealed class AllowanceReferencesRequest
{
    public IReadOnlyList<string>? References { get; init; }
}

public sealed class AllowanceReservationDto
{
    public bool Allowed { get; init; }

    /// <summary>ok, not-licensed or limit-reached.</summary>
    public required string Reason { get; init; }

    public string? PlanName { get; init; }

    /// <summary>Null when the plan does not limit this.</summary>
    public int? Limit { get; init; }

    public int Used { get; init; }

    public int? Remaining { get; init; }
}

public static class AllowanceReasons
{
    public const string Ok = "ok";
    public const string NotLicensed = "not-licensed";
    public const string LimitReached = "limit-reached";
}

/// <summary>The totals a plan gives. Replaces what the plan had; an empty list removes every limit.</summary>
public sealed class UpdateAdminPlanAllowancesRequest
{
    public IReadOnlyList<AdminPlanAllowanceDto>? Allowances { get; init; }
}

public sealed class AdminPlanAllowanceDto
{
    public required string Key { get; init; }

    public int Limit { get; init; }
}

/// <summary>Websites that report a package, by what they are licensed on.</summary>
public sealed class AdminPackageSitesDto
{
    public required string PackageId { get; init; }

    public int Sites { get; init; }

    public int Paid { get; init; }

    public int Free { get; init; }

    /// <summary>Linked to an account but without a usable licence for the package.</summary>
    public int Unlicensed { get; init; }

    /// <summary>Installed, but nobody has linked the website to an account yet.</summary>
    public int NotLinked { get; init; }
}

/// <summary>A website on a free plan that has used most of an allowance: the likeliest to buy.</summary>
public sealed class AdminAllowanceLeadDto
{
    public Guid InstallationId { get; init; }

    public Guid OrganizationId { get; init; }

    public required string OrganizationName { get; init; }

    public string? Site { get; init; }

    public required string PackageId { get; init; }

    public required string AllowanceKey { get; init; }

    public int Used { get; init; }

    public int Limit { get; init; }
}

public sealed class AdminConnectedUsageDto
{
    public int Days { get; init; }

    public IReadOnlyList<AdminPackageSitesDto> Packages { get; init; } = [];

    public IReadOnlyList<AdminAllowanceLeadDto> NearLimit { get; init; } = [];
}
