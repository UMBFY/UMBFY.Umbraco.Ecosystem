namespace UMBFY.Umbraco.Shared.Licensing;

/// <summary>
/// Marks a package's stand-in <see cref="IUmbfyLicenseContext"/> (used in tests or when the UMBFY Hub is not running).
/// The Hub's licence context replaces a registration that implements this, whichever composer runs first, so a
/// package fallback can never hide the installation's portal licences.
/// </summary>
public interface IUmbfyFallbackLicenseContext : IUmbfyLicenseContext
{
}
