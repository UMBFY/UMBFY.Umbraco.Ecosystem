using System.Reflection;
using Umbraco.Cms.Core.DistributedLocking.Exceptions;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

/// <summary>
/// Recognises a failure that means "another writer has the database right now" rather than "this item is broken".
/// Background work that meets one must stop and try again later instead of moving on to its next write.
/// </summary>
/// <remarks>
/// A busy database is not a broken item: retrying the next item straight away only adds more commits while another
/// writer is trying to finish. See <see cref="Services.MediaOrderForegroundActivity"/> for why extra commits matter on
/// SQLite.
/// </remarks>
internal static class MediaOrderDatabaseContention
{
    // SQLITE_BUSY and SQLITE_LOCKED.
    private static readonly int[] SqliteBusyCodes = [5, 6];

    // SQL Server: lock request timeout, deadlock victim.
    private static readonly int[] SqlServerBusyNumbers = [1222, 1205];

    public static bool IsContention(Exception? exception)
    {
        for (int depth = 0; exception is not null && depth < 16; depth++)
        {
            if (exception is DistributedLockingTimeoutException)
                return true;

            if (exception is AggregateException aggregate)
                return aggregate.InnerExceptions.Any(IsContention);

            // By name: the package does not reference either database provider.
            switch (exception.GetType().FullName)
            {
                case "Microsoft.Data.Sqlite.SqliteException"
                    when ReadInt(exception, "SqliteErrorCode") is { } code && SqliteBusyCodes.Contains(code):
                case "Microsoft.Data.SqlClient.SqlException" or "System.Data.SqlClient.SqlException"
                    when ReadInt(exception, "Number") is { } number && SqlServerBusyNumbers.Contains(number):
                    return true;
            }

            exception = exception.InnerException;
        }

        return false;
    }

    private static int? ReadInt(Exception exception, string property) =>
        exception.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance)?.GetValue(exception) as int?;
}
