using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPackageReleaseCatalog
{
    Task<IReadOnlyList<PackageReleaseDto>> ListPublishedAsync(
        string packageId,
        ReleaseChannel? channel = null,
        CancellationToken cancellationToken = default);

    Task<PackageReleaseDto?> GetAsync(
        string packageId,
        string version,
        CancellationToken cancellationToken = default);

    Task<PackageReleaseDto?> GetLatestStableAsync(
        string packageId,
        CancellationToken cancellationToken = default);

    Task<PackageReleaseDto?> GetLatestPreviewAsync(
        string packageId,
        CancellationToken cancellationToken = default);

    Task<PackageReleaseDto?> GetLatestCompatibleAsync(
        string packageId,
        string? umbracoVersion,
        string? hubVersion,
        ReleaseChannel channel = ReleaseChannel.Stable,
        CancellationToken cancellationToken = default);
}

public interface IPackageUpdateEvaluator
{
    PackageUpdateEvaluationDto Evaluate(
        string packageId,
        string? packageName,
        string? installedVersion,
        string? umbracoVersion,
        string? hubVersion,
        IReadOnlyList<PackageReleaseDto> publishedReleases,
        ReleaseChannel preferredChannel = ReleaseChannel.Stable);

    Task<InstallationUpdatesDto> EvaluateInstallationAsync(
        Guid installationId,
        ReleaseChannel preferredChannel = ReleaseChannel.Stable,
        CancellationToken cancellationToken = default);
}

public interface IPackageReleasePublisher
{
    Task<PackageReleaseDto> UpsertDraftOrPublishAsync(
        PublishPackageReleaseRequest request,
        CancellationToken cancellationToken = default);

    Task<PackageReleaseDto> PublishAsync(
        Guid releaseId,
        CancellationToken cancellationToken = default);

    Task<PackageReleaseDto> DeprecateAsync(
        Guid releaseId,
        CancellationToken cancellationToken = default);

    Task<PackageReleaseDto> WithdrawAsync(
        Guid releaseId,
        CancellationToken cancellationToken = default);

    Task SetSupportStatusAsync(
        Guid releaseId,
        PackageSupportStatus supportStatus,
        CancellationToken cancellationToken = default);
}
