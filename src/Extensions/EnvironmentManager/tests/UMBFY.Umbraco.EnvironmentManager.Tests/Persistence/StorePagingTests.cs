using Xunit;
using IOFile = System.IO.File;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Persistence;

/// <summary>
/// Every list these stores expose feeds a backoffice list that grows for the life of
/// the site (deployments, approvals, plans, drift checks, recovery runs, credential
/// audits). They must page in SQL: fetching the whole table and paging it with LINQ
/// reads every row on every request, and it silently caps what the UI can reach.
/// </summary>
public sealed class StorePagingTests
{
    private static readonly string[] PagedStores =
    [
        "NPocoApprovalRequestStore.cs",
        "NPocoCredentialAuditStore.cs",
        "NPocoDeploymentStore.cs",
        "NPocoDriftStore.cs",
        "NPocoPromotionPlanStore.cs",
        "NPocoRecoveryApprovalStore.cs",
        "NPocoRecoveryAssessmentStore.cs",
        "NPocoRecoveryExecutionStore.cs",
        "NPocoRecoveryPlanStore.cs",
        "NPocoVerificationStore.cs",
    ];

    [Fact]
    public void PagedStores_PageInSqlRatherThanInMemory()
    {
        var offenders = new List<string>();
        foreach (var store in PagedStores)
        {
            var source = ReadStore(store);
            if (!source.Contains("SkipTake", StringComparison.Ordinal))
            {
                offenders.Add($"{store}: no SkipTake — paging is not done in SQL.");
            }

            // The pattern this replaced: Fetch the lot, then page the result.
            if (source.Contains("rows.Skip(skip)", StringComparison.Ordinal))
            {
                offenders.Add($"{store}: pages in memory with rows.Skip(skip).Take(take).");
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void DeploymentStore_CountsWithTheSameFiltersAsTheList()
    {
        var source = ReadStore("NPocoDeploymentStore.cs");

        Assert.Contains("public Task<int> CountAsync(", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*)", source, StringComparison.Ordinal);

        // List and Count must share one filter builder, or a filtered page can report
        // a total that does not match the rows it returned.
        Assert.Contains("AppendListFilters", source, StringComparison.Ordinal);
        Assert.Equal(3, CountOccurrences(source, "AppendListFilters"));
    }

    [Fact]
    public void DeploymentStore_CountDoesNotPageOrOrder()
    {
        var source = ReadStore("NPocoDeploymentStore.cs");
        var count = source[source.IndexOf("public Task<int> CountAsync(", StringComparison.Ordinal)..];
        count = count[..count.IndexOf("private static Sql AppendListFilters", StringComparison.Ordinal)];

        Assert.DoesNotContain("SkipTake", count, StringComparison.Ordinal);
        Assert.DoesNotContain("ORDER BY", count, StringComparison.Ordinal);
    }

    private static string ReadStore(string fileName) =>
        IOFile.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Persistence",
            fileName));

    private static int CountOccurrences(string haystack, string needle)
    {
        var total = 0;
        var index = haystack.IndexOf(needle, StringComparison.Ordinal);
        while (index >= 0)
        {
            total++;
            index = haystack.IndexOf(needle, index + needle.Length, StringComparison.Ordinal);
        }

        return total;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (IOFile.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }
}
