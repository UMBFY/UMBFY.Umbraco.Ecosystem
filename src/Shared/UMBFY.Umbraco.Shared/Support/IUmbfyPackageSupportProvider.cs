namespace UMBFY.Umbraco.Shared.Support;

/// <summary>Optional package support contribution. External/cloud submission is not implemented yet.</summary>
public interface IUmbfyPackageSupportProvider
{
    string PackageId { get; }

    bool HasSupport { get; }

    Task<UmbfyPackageSupportInfo> GetSupportAsync(CancellationToken cancellationToken = default);
}
