namespace UMBFY.Umbraco.Shared.Licensing;

/// <summary>
/// Optional companion to <see cref="IUmbfyLicenseContext"/> for contexts that cache: reads the installation's licences
/// from the UMBFY portal now instead of waiting for the cache to expire (an administrator's "check now"). Packages
/// test for it with <c>context is IUmbfyLicenseRefresher</c>; it is separate so existing contexts keep working.
/// </summary>
public interface IUmbfyLicenseRefresher
{
    /// <summary>Re-reads the licences. Never throws for portal unavailability; the last licences stay in use.</summary>
    Task RefreshAsync(CancellationToken cancellationToken = default);
}
