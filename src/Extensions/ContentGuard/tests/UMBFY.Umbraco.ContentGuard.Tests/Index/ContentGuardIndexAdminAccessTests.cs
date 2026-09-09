using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.Membership.Permissions;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

public sealed class ContentGuardIndexAdminAccessTests
{
    private readonly ContentGuardIndexAdminAccess _sut = new();

    [Fact]
    public void SuperUser_CanRebuild_EvenWithoutAdminGroup()
    {
#pragma warning disable CS0618 // SuperUserId still required on the package's min Umbraco compile target
        var user = new FakeUser
        {
            Id = Constants.Security.SuperUserId,
            Key = Constants.Security.SuperUserKey,
        };
#pragma warning restore CS0618
        Assert.True(_sut.CanRebuildIndex(user));
    }

    [Fact]
    public void AdministratorsGroup_CanRebuild()
    {
        var user = new FakeUser();
        user.AddGroup(new FakeGroup(Constants.Security.AdminGroupAlias));
        Assert.True(_sut.CanRebuildIndex(user));
    }

    [Fact]
    public void SettingsSection_CanRebuild_WithoutAdminGroup()
    {
        var user = new FakeUser { AllowedSections = ["settings"] };
        Assert.True(_sut.CanRebuildIndex(user));
    }

    [Fact]
    public void UnauthorizedEditor_CannotRebuild()
    {
        var user = new FakeUser();
        user.AddGroup(new FakeGroup("editor"));
        Assert.False(_sut.CanRebuildIndex(user));
    }

    [Fact]
    public void NullUser_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => _sut.CanRebuildIndex(null!));
    }

    private sealed class FakeGroup(string alias) : IReadOnlyUserGroup
    {
        public int Id => 1;
        public Guid Key => Guid.NewGuid();
        public string? Name => alias;
        public string Alias => alias;
        public string? Description => null;
        public string? Icon => null;
        public int? StartContentId => null;
        public int? StartMediaId => null;
        public int? StartElementId => null;
        public IEnumerable<string> AllowedSections => [];
        public ISet<string> Permissions { get; } = new HashSet<string>();
        public ISet<IGranularPermission> GranularPermissions { get; } = new HashSet<IGranularPermission>();
        public bool HasAccessToAllLanguages => true;
        public IEnumerable<int> AllowedLanguages => [];
    }
}
