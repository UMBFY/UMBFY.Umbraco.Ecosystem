using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>
/// One unit of a plan's allowance (for example one created page) on one website. Holds no content: only which
/// website, which allowance, and the package's own reference for the work.
/// </summary>
public sealed class AllowanceUse
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid InstallationId { get; set; }

    /// <summary>
    /// The website's domain when the unit was taken. Lets a site that is installed again on the same domain keep its
    /// count, because a new installation gets a new id.
    /// </summary>
    public string? Domain { get; set; }

    public required string PackageId { get; set; }

    public required string AllowanceKey { get; set; }

    /// <summary>The package's id for the work. Asking twice for the same reference counts once.</summary>
    public required string Reference { get; set; }

    public AllowanceUseStatus Status { get; set; }

    public DateTimeOffset? ExpiresUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public bool Counts(DateTimeOffset now) => Status switch
    {
        AllowanceUseStatus.Used => true,
        AllowanceUseStatus.Reserved => ExpiresUtc is null || ExpiresUtc > now,
        _ => false,
    };
}
