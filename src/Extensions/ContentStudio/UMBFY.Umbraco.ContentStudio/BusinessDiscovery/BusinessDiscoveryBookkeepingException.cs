namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

/// <summary>
/// Profile documents were updated but proposal bookkeeping failed. Profile mutation is authoritative; proposal rows
/// may need manual reconciliation — do not report the proposal as fully applied.
/// </summary>
public sealed class BusinessDiscoveryBookkeepingException : BusinessDiscoveryException
{
    public BusinessDiscoveryBookkeepingException(string message) : base(message)
    {
    }
}