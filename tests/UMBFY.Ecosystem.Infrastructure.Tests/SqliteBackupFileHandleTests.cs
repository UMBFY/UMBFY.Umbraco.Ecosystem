using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

/// <summary>
/// The backup service must let go of the files it opens.
/// </summary>
/// <remarks>
/// <para>
/// Microsoft.Data.Sqlite pools connections, so disposing a <c>SqliteConnection</c> returns its handle
/// to the pool rather than releasing it to the operating system. Linux allows a held file to be
/// deleted or overwritten and Windows does not, so two leaks ran in production while every Linux run
/// stayed green: pruning could fail to remove old backups, and each verification left a full copy of
/// the database in the temp directory, silently, because the delete sat inside an empty catch.
/// </para>
/// <para>
/// This is asserted against the source rather than the behaviour on purpose. On Linux the delete
/// succeeds whether or not pooling is disabled, so a behavioural test would pass here and go on
/// failing on the Windows host. <c>ProductionOpsTests</c> covers the behaviour where it can be seen.
/// </para>
/// </remarks>
public sealed class SqliteBackupFileHandleTests
{
    [Fact]
    public void BackupService_DisablesPoolingOnEveryConnectionItOpens()
    {
        string source = File.ReadAllText(ServicePath());

        // Each "Data Source=" the service builds must carry Pooling=False, or the handle outlives the
        // connection and the file stays locked on Windows.
        string[] connectionStrings = source
            .Split('\n')
            .Where(line => line.Contains("Data Source={", StringComparison.Ordinal))
            .Select(line => line.Trim())
            .ToArray();

        Assert.NotEmpty(connectionStrings);
        Assert.All(
            connectionStrings,
            line => Assert.Contains("Pooling=False", line, StringComparison.Ordinal));
    }

    private static string ServicePath()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Ecosystem",
                "UMBFY.Ecosystem.Infrastructure",
                "Operations",
                "SqliteDatabaseBackupService.cs");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException(
            "Could not locate SqliteDatabaseBackupService.cs from " + AppContext.BaseDirectory);
    }
}
