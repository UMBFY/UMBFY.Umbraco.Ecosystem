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
    AssignmentChanged = 2,
    FollowUpChanged = 3,
    NoteAdded = 4,
    NoteRemoved = 5,
    WorkflowCreated = 6,
}

// Persisted erasure event contains no erased record identifier.
internal enum LeadErasureKind { Lead = 0, Contact = 1, Note = 2 }

internal enum LeadWorkFilter { All, Mine, Unassigned, Upcoming, Overdue }
