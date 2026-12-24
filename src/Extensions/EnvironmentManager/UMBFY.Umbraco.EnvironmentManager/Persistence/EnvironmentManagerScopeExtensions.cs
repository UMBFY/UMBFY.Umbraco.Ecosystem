using NPoco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

internal static class EnvironmentManagerScopeExtensions
{
    /// <summary>A write that matches no row: it makes the transaction the writer and changes nothing.</summary>
    private const string BecomeWriter = $"DELETE FROM {Constants.DatabaseSchema.Tables.Lock} WHERE id IS NULL";

    /// <summary>
    /// Scope for writes. SQLite cannot turn a transaction that has read into a writer once another one has changed
    /// something, and waits in vain until it times out. Umbraco's own scheduled jobs write every few seconds, so there
    /// the transaction starts as the writer. SQL Server does not have this problem and takes no extra lock.
    /// </summary>
    public static IScope CreateWriteScope(this IScopeProvider scopeProvider)
    {
        IScope scope = scopeProvider.CreateScope();
        try
        {
            if (scope.SqlContext.DatabaseType == DatabaseType.SQLite)
            {
                scope.Database.Execute(BecomeWriter);
            }

            return scope;
        }
        catch
        {
            scope.Dispose();
            throw;
        }
    }

    /// <summary>Runs a save of an Umbraco service, which reads before it writes, inside <see cref="CreateWriteScope"/>.</summary>
    public static async Task<T> WriteAsync<T>(this IScopeProvider scopeProvider, Func<Task<T>> save)
    {
        using IScope scope = scopeProvider.CreateWriteScope();
        T result = await save().ConfigureAwait(false);
        scope.Complete();
        return result;
    }
}
