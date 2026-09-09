namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Ensures Content Guard dependency-index tables exist before the index is queried.
/// Package migrations can lag or fail to run on some install paths; this is the runtime safety net.
/// </summary>
public interface IContentGuardIndexSchemaInitializer
{
    Task EnsureAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// No-op initializer for unit tests and in-memory stores.
/// </summary>
public sealed class NoOpContentGuardIndexSchemaInitializer : IContentGuardIndexSchemaInitializer
{
    public static NoOpContentGuardIndexSchemaInitializer Instance { get; } = new();

    public Task EnsureAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
