namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>What a package feed says has been published.</summary>
public interface IPackageFeed
{
    /// <summary>
    /// Published packages under the configured id prefix. An empty list means the feed answered and
    /// had nothing; a failure throws, so "nothing published" is never confused with "could not ask".
    /// </summary>
    Task<IReadOnlyList<PublishedPackage>> ListPublishedAsync(CancellationToken cancellationToken = default);
}

/// <param name="PackageId">The NuGet id, which is what an installation reports about itself.</param>
/// <param name="LatestVersion">Latest version the feed knows, prerelease included when configured.</param>
/// <param name="Title">The nuspec title, if the package gives one.</param>
/// <param name="Description">The nuspec description, used as a starting point for a product.</param>
/// <param name="ProjectUrl">Where the package points for documentation, if anywhere.</param>
public readonly record struct PublishedPackage(
    string PackageId,
    string? LatestVersion,
    string? Title,
    string? Description,
    string? ProjectUrl);
