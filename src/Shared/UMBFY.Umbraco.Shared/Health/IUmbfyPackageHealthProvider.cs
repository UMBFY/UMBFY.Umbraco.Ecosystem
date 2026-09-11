namespace UMBFY.Umbraco.Shared.Health;

/// <summary>Optional package health contribution for the Hub ecosystem health surface.</summary>
public interface IUmbfyPackageHealthProvider
{
    string PackageId { get; }

    bool HasHealth { get; }

    Task<UmbfyPackageHealthReport> GetHealthAsync(CancellationToken cancellationToken = default);
}
