namespace UMBFY.Umbraco.Shared.Diagnostics;

/// <summary>Optional package diagnostics contribution discovered by Hub via DI.</summary>
public interface IUmbfyPackageDiagnosticsProvider
{
    string PackageId { get; }

    bool HasDiagnostics { get; }

    Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}
