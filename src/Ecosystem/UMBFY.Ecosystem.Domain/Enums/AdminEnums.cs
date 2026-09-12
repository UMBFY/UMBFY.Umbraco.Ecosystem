using System;

namespace UMBFY.Ecosystem.Domain.Enums;

public enum OperatorRole
{
    ReadOnly = 0,
    Support = 1,
    Finance = 2,
    ReleaseManager = 3,
    Operations = 4,
    SuperAdmin = 5,
}

public enum OperatorStatus
{
    Active = 0,
    Disabled = 1,
    Locked = 2,
}

public enum OperationalSeverity
{
    Info = 0,
    Warning = 1,
    High = 2,
    Critical = 3,
}

public enum InstallationHealthState
{
    Healthy = 0,
    Stale = 1,
    Offline = 2,
    Unknown = 3,
}

public enum AdminAuditOutcome
{
    Succeeded = 0,
    Failed = 1,
    Denied = 2,
}
