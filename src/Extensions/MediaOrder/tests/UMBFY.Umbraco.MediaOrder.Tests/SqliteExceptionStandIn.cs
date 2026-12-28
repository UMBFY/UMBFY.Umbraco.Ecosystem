namespace Microsoft.Data.Sqlite;

/// <summary>
/// Stands in for the SQLite provider's exception, which Media Order recognises by name (the package references no
/// database provider). Only the members the package reads are here.
/// </summary>
public sealed class SqliteException(int code) : Exception("sqlite")
{
    public int SqliteErrorCode { get; } = code;
}
