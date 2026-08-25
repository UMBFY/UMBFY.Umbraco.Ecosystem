using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface ICollaborationResourceResolver
{
    bool TryResolve(string key, out CollaborationResource resource);
}
