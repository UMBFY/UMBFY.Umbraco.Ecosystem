namespace UMBFY.Umbraco.ContentGuard.Dependencies.Model;

public sealed record ContentDependency(
    DependencySource Source,
    DependencyTarget Target,
    DependencyType Type,
    DependencyPath Path,
    string ScannerAlias);
