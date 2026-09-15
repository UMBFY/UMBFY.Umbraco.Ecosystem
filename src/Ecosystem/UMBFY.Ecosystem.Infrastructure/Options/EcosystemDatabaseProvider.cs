namespace UMBFY.Ecosystem.Infrastructure.Options;

/// <summary>
/// Explicit Ecosystem persistence provider. Prefer this over connection-string sniffing.
/// </summary>
public enum EcosystemDatabaseProvider
{
    Sqlite = 0,
    SqlServer = 1,
}
