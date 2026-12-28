using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

/// <summary>
/// Resolves the current requesting user for background knowledge extraction authorization.
/// Fail closed when the principal cannot be loaded or is inactive.
/// </summary>
public interface IKnowledgeExtractionUserResolver
{
    Task<IUser?> ResolveAsync(Guid userKey, CancellationToken cancellationToken = default);
}
