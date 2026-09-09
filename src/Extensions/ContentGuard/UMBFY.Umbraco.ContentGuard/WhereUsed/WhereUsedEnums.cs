namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public enum WhereUsedSourceKind
{
    Content,
    Media,
}

public enum WhereUsedSourceState
{
    Published,
    Draft,
    Trashed,
    Missing,
}

public enum WhereUsedStatus
{
    Success,
    TargetNotFound,
    TargetForbidden,
    InvalidRequest,
}
