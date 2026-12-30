namespace UMBFY.Umbraco.Inqivo.Domain.Leads;

// Persisted numeric values must not be reordered or reused.
internal enum LeadStatus
{
    New = 0,
    Contacted = 1,
    Qualified = 2,
    Won = 3,
    Lost = 4,
}

internal enum LeadActivityKind
{
    Created = 0,
    StatusChanged = 1,
}
