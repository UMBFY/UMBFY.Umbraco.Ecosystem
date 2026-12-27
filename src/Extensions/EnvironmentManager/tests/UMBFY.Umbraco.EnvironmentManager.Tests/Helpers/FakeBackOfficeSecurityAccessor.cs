using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Helpers;

internal sealed class FakeBackOfficeSecurityAccessor(IUser? user) : IBackOfficeSecurityAccessor
{
    public IBackOfficeSecurity? BackOfficeSecurity { get; } = new FakeBackOfficeSecurity(user);

    private sealed class FakeBackOfficeSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;
        public bool IsAuthenticated() => user is not null;
        public bool UserHasSectionAccess(string section, IUser userObject) => true;
    }
}
