using System.ComponentModel;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.Membership.Permissions;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Helpers;

internal sealed class FakeUser : IUser
{
    /// <summary>An administrator.</summary>
    public static readonly FakeUser Instance = InGroup("admin");

    /// <summary>An ordinary backoffice user whose only group carries <paramref name="verbs"/>.</summary>
    public static FakeUser With(params string[] verbs) => InGroup("editor", verbs);

    private static FakeUser InGroup(string alias, params string[] verbs)
    {
        var user = new FakeUser();
        user.AddGroup(new FakeGroup(alias, verbs));
        return user;
    }

    public event PropertyChangedEventHandler? PropertyChanged
    {
        add { }
        remove { }
    }

    public int Id { get; set; } = 1;
    public Guid Key { get; set; } = Guid.Parse("99999999-9999-9999-9999-999999999999");
    public DateTime CreateDate { get; set; } = DateTime.UtcNow;
    public DateTime UpdateDate { get; set; } = DateTime.UtcNow;
    public DateTime? DeleteDate { get; set; }
    public bool HasIdentity => true;
    public void ResetIdentity() { }

    public string Username { get; set; } = "tester";
    public string Email { get; set; } = "tester@example.com";
    public DateTime? EmailConfirmedDate { get; set; }
    public string? RawPasswordValue { get; set; }
    public string? PasswordConfiguration { get; set; }
    public string? Comments { get; set; }
    public bool IsApproved { get; set; } = true;
    public bool IsLockedOut { get; set; }
    public DateTime? LastLoginDate { get; set; }
    public DateTime? LastPasswordChangeDate { get; set; }
    public DateTime? LastLockoutDate { get; set; }
    public int FailedPasswordAttempts { get; set; }
    public string? SecurityStamp { get; set; }

    public UserState UserState => UserState.Active;
    public string? Name { get; set; } = "Tester";
    public int SessionTimeout { get; set; } = 20;
    public int[]? StartContentIds { get; set; } = [];
    public int[]? StartMediaIds { get; set; } = [];
    public int[]? StartElementIds { get; set; } = [];
    public string? Language { get; set; } = "en-US";
    public DateTime? InvitedDate { get; set; }
    public IEnumerable<IReadOnlyUserGroup> Groups { get; private set; } = [];
    public IEnumerable<string> AllowedSections { get; set; } = [];
    public IProfile ProfileData => new ProfileStub(Id, Name);
    public string? Avatar { get; set; }
    public UserKind Kind { get; set; } = UserKind.Default;

    public void RemoveGroup(string group) { }
    public void ClearGroups() => Groups = [];
    public void AddGroup(IReadOnlyUserGroup group) => Groups = Groups.Append(group);

    public object DeepClone() => this;

    public bool IsDirty() => false;
    public bool IsPropertyDirty(string propertyName) => false;
    public IEnumerable<string> GetDirtyProperties() => [];
    public void ResetDirtyProperties() { }
    public void DisableChangeTracking() { }
    public void EnableChangeTracking() { }
    public bool WasDirty() => false;
    public bool WasPropertyDirty(string propertyName) => false;
    public void ResetWereDirtyProperties() { }
    public void ResetDirtyProperties(bool rememberPreviouslyChangedProperties) { }
    public IEnumerable<string> GetWereDirtyProperties() => [];

    private sealed class ProfileStub(int id, string? name) : IProfile
    {
        public int Id => id;
        public string? Name { get => name; set { } }
    }

    private sealed class FakeGroup(string alias, string[] verbs) : IReadOnlyUserGroup
    {
        public int Id => 1;
        public Guid Key { get; } = Guid.NewGuid();
        public string? Name => alias;
        public string Alias => alias;
        public string? Description => null;
        public string? Icon => null;
        public int? StartContentId => null;
        public int? StartMediaId => null;
        public int? StartElementId => null;
        public IEnumerable<string> AllowedSections => [];
        public ISet<string> Permissions { get; } = new HashSet<string>(verbs);
        public ISet<IGranularPermission> GranularPermissions { get; } = new HashSet<IGranularPermission>();
        public bool HasAccessToAllLanguages => true;
        public IEnumerable<int> AllowedLanguages => [];
    }
}
