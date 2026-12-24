using NPoco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

internal static class ContentStudioScopeExtensions
{
    private static readonly TimeSpan WaitForOtherWriters = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Scope for writes to the package tables. SQLite cannot turn a transaction that has read into a writer once another
    /// one has written, and waits in vain until it times out, so there the transaction starts as the writer. SQLite has
    /// one writer for the whole database, so any of Umbraco's locks does that. On SQL Server the conditional updates are
    /// enough, and a lock would only make the package and the content tree wait for each other.
    /// </summary>
    public static IScope CreateWriteScope(this IScopeProvider scopeProvider)
    {
        IScope scope = scopeProvider.CreateScope();
        try
        {
            if (scope.SqlContext.DatabaseType == DatabaseType.SQLite)
                scope.EagerWriteLock(WaitForOtherWriters, Constants.Locks.ContentTree);

            return scope;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }
}
