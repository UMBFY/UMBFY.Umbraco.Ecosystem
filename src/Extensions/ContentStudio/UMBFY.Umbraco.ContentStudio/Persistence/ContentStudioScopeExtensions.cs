using NPoco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

internal static class ContentStudioScopeExtensions
{
    /// <summary>A write that matches no row: it makes the transaction the writer and changes nothing.</summary>
    private const string BecomeWriter = $"DELETE FROM {Constants.DatabaseSchema.Tables.Lock} WHERE id IS NULL";

    /// <summary>
    /// Scope for writes to the package tables. SQLite cannot turn a transaction that has read into a writer once another
    /// one has changed something, and waits in vain until it times out, so there the transaction starts as the writer.
    /// Do not use Umbraco's own lock for that: it changes a row, so each empty poll of the job worker would do to Umbraco
    /// what this prevents here, and a new site hangs while it installs. On SQL Server the conditional updates are enough.
    /// </summary>
    public static IScope CreateWriteScope(this IScopeProvider scopeProvider)
    {
        IScope scope = scopeProvider.CreateScope();
        try
        {
            if (scope.SqlContext.DatabaseType == DatabaseType.SQLite)
                scope.Database.Execute(BecomeWriter);

            return scope;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }
}
