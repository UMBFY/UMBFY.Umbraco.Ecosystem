namespace UMBFY.Umbraco.Shared.Configuration;

/// <summary>
/// Package-owned Hub configuration contribution. The Hub renders and orchestrates; packages own validation and persistence.
/// </summary>
public interface IUmbfyPackageConfigurationProvider
{
    string PackageId { get; }

    bool HasConfiguration { get; }

    Task<UmbfyPackageConfigurationDefinition> GetDefinitionAsync(CancellationToken cancellationToken = default);

    Task<UmbfyPackageConfigurationValue> GetAsync(CancellationToken cancellationToken = default);

    Task<UmbfyConfigurationValidationResult> ValidateAsync(
        UmbfyPackageConfigurationValue configuration,
        CancellationToken cancellationToken = default);

    Task SaveAsync(
        UmbfyPackageConfigurationValue configuration,
        CancellationToken cancellationToken = default);
}
