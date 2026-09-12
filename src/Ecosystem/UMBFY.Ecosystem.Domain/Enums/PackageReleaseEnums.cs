namespace UMBFY.Ecosystem.Domain.Enums;

public enum ReleaseChannel
{
    Stable = 0,
    Preview = 1,
}

public enum ReleasePublicationStatus
{
    Draft = 0,
    Published = 1,
    Deprecated = 2,
    Withdrawn = 3,
}

public enum PackageSupportStatus
{
    Supported = 0,
    Maintenance = 1,
    EndOfSupport = 2,
    Blocked = 3,
}

public enum PackageUpdateStatus
{
    Current = 0,
    UpdateAvailable = 1,
    PreviewAvailable = 2,
    Unsupported = 3,
    Incompatible = 4,
    UnknownVersion = 5,
    PackageNotRegistered = 6,
    Unavailable = 7,
}

public enum InstallationPackageReportingStatus
{
    Reported = 0,
    NotCurrentlyReported = 1,
}
