using Umbraco.Cms.Core;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

internal static class MediaOrderScopeExtensions
{
    /// <summary>
    /// Scope for writes to the package tables. Takes Umbraco's media-tree write lock first, the same lock media saves
    /// take, so the transaction starts as a writer. Without it, a read-then-write transaction on SQLite can wait forever
    /// to upgrade while a concurrent media save holds the database (seen with parallel folder-import uploads). Nested
    /// inside a media save (notification handlers) the lock is already held and this is free.
    /// </summary>
    public static IScope CreateWriteScope(this IScopeProvider scopeProvider)
    {
        IScope scope = scopeProvider.CreateScope();
        scope.WriteLock(Constants.Locks.MediaTree);
        return scope;
    }
}
