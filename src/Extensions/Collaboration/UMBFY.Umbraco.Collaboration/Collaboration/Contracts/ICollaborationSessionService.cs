using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Sessions;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface ICollaborationSessionService
{
    CollaborationSession CreateSession(CollaborationUser user);
}
