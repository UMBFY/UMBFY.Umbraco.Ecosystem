using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>
/// Makes changes for one organization wait for each other until the current transaction ends. Writing the
/// organization's own row works the same on SQL Server and SQLite, and cannot deadlock the way two serializable
/// "count, then insert" transactions can.
/// </summary>
internal static class OrganizationLock
{
    public static Task<int> TakeAsync(EcosystemDbContext db, Guid organizationId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "Organizations" SET "Name" = "Name" WHERE "Id" = {organizationId}""",
            cancellationToken);
}
