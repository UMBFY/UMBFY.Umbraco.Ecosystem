namespace UMBFY.Umbraco.ContentGuard.Dependencies.Model;

public sealed record ScannerDiagnostic(
    string ScannerAlias,
    string PropertyAlias,
    string Message,
    DiagnosticSeverity Severity);

public enum DiagnosticSeverity
{
    Warning,
    Error,
}
