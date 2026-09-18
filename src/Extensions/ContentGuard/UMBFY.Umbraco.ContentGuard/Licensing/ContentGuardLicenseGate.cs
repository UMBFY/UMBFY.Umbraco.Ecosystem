using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Licensing;

/// <summary>
/// Content Guard premium license gate. Never throws; Ecosystem unavailability
/// surfaces as a non-usable <see cref="UmbfyLicenseState.Unavailable"/> result.
/// Must not be invoked on the critical Umbraco boot path.
/// </summary>
public interface IContentGuardLicenseGate
{
    Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default);
}

public sealed class ContentGuardLicenseGate : IContentGuardLicenseGate
{
    private readonly IUmbfyLicenseContext _licenses;

    public ContentGuardLicenseGate(IUmbfyLicenseContext licenses)
    {
        _licenses = licenses ?? throw new ArgumentNullException(nameof(licenses));
    }

    public Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default) =>
        _licenses.GetAsync(ContentGuardConstants.PackageId, cancellationToken);
}
