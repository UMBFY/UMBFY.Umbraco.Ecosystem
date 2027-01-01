using System.Reflection;
using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class AdministratorAccessTests
{
    private static readonly string[] GrantPaths =
    [
        SubmissionAccessResolver.ReadGroupKeysPath, SubmissionExportAccessResolver.ExportGroupKeysPath,
        SubmissionDeleteAccessResolver.DeleteGroupKeysPath, WorkflowAccessResolver.ViewGroupKeysPath,
        WorkflowAccessResolver.ManageGroupKeysPath, WorkflowDiagnosticsAccessResolver.GroupKeysPath,
        LeadAccessResolver.ViewGroupKeysPath, LeadAccessResolver.ManageGroupKeysPath, LeadAccessResolver.DeleteGroupKeysPath,
    ];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdministratorHasEveryOperationGrantWithoutAllowlist(bool malformedConfiguration)
    {
        FakeUser user = Administrator();
        IConfiguration configuration = malformedConfiguration
            ? new ConfigurationBuilder().AddInMemoryCollection(
                GrantPaths.ToDictionary(path => path + ":0", _ => (string?)"malformed")).Build()
            : new ConfigurationBuilder().Build();
        var access = new FormSiteAccess(Guid.NewGuid(), user.Key);
        var fixture = new Resolvers(user, configuration, access);

        Assert.True(fixture.Read.CanRead());
        Assert.True(fixture.Leads.CanView());
        foreach (var result in await fixture.ResolveAllAsync(access.SiteRootKey))
            Assert.Equal(access, result);
        // A granted operation is not an authorization decision for an unrelated root.
        Assert.All(await fixture.ResolveAllAsync(Guid.NewGuid()), result => Assert.Null(result));
        Assert.All(await fixture.ResolveAllAsync(Guid.Empty), result => Assert.Null(result));

        // Site authorization must still succeed and the resolved actor must match.
        fixture.Roots.Access = null;
        Assert.All(await fixture.ResolveAllAsync(access.SiteRootKey), result => Assert.Null(result));
        fixture.Roots.Access = access with { ActorKey = Guid.NewGuid() };
        Assert.All(await fixture.ResolveAllAsync(access.SiteRootKey), result => Assert.Null(result));
    }

    [Fact]
    public async Task AdministratorMustStillBeAuthenticatedApprovedUnlockedAndHaveInqivoSection()
    {
        FakeUser user = Administrator();
        var access = new FormSiteAccess(Guid.NewGuid(), user.Key);
        var fixture = new Resolvers(user, new ConfigurationBuilder().Build(), access);
        user.AllowedSections = [Constants.Applications.Content];
        Assert.All(await fixture.ResolveAllAsync(access.SiteRootKey), result => Assert.Null(result));
        user.AllowedSections = [InqivoConstants.SectionAlias];
        user.IsLockedOut = true;
        Assert.All(await fixture.ResolveAllAsync(access.SiteRootKey), result => Assert.Null(result));
        user.IsLockedOut = false;
        user.IsApproved = false;
        Assert.All(await fixture.ResolveAllAsync(access.SiteRootKey), result => Assert.Null(result));
        user.IsApproved = true;
        fixture.Accessor.BackOfficeSecurity = new TestSecurity(user, authenticated: false);
        Assert.All(await fixture.ResolveAllAsync(access.SiteRootKey), result => Assert.Null(result));
    }

    [Fact]
    public async Task NonAdministratorNamedAdminHasNoImplicitGrants_AndIndependentGrantsRemainRequired()
    {
        var user = new FakeUser { AllowedSections = [InqivoConstants.SectionAlias] };
        Guid groupKey = Guid.NewGuid();
        user.AddGroup(Group(groupKey, "ordinary-editor"));
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var access = new FormSiteAccess(Guid.NewGuid(), user.Key);
        var fixture = new Resolvers(user, config, access);
        Assert.Equal("admin", user.Username); // A user name is not membership in the native Administrators group.
        Assert.All(await fixture.ResolveAllAsync(access.SiteRootKey), result => Assert.Null(result));

        config[WorkflowAccessResolver.ManageGroupKeysPath + ":0"] = groupKey.ToString("D");
        Assert.Null(await fixture.Workflows.ResolveManageAsync(access.SiteRootKey, default));
        config[WorkflowAccessResolver.ViewGroupKeysPath + ":0"] = groupKey.ToString("D");
        Assert.Equal(access, await fixture.Workflows.ResolveManageAsync(access.SiteRootKey, default));
        Assert.Null(await fixture.Diagnostics.ResolveAsync(access.SiteRootKey, default));
        Assert.Null(await fixture.Read.ResolveReadAsync(access.SiteRootKey, default));

        config[SubmissionAccessResolver.ReadGroupKeysPath + ":0"] = groupKey.ToString("D");
        Assert.Equal(access, await fixture.Read.ResolveReadAsync(access.SiteRootKey, default));
        Assert.Null(await fixture.Export.ResolveExportAsync(access.SiteRootKey, default));
        Assert.Null(await fixture.Delete.ResolveDeleteAsync(access.SiteRootKey, default));
        config[SubmissionAccessResolver.ReadGroupKeysPath + ":1"] = "malformed";
        Assert.Null(await fixture.Read.ResolveReadAsync(access.SiteRootKey, default));
    }

    [Fact]
    public async Task AdministratorMembershipRevocationDuringRootResolutionDeniesTheOperation()
    {
        FakeUser user = Administrator();
        var access = new FormSiteAccess(Guid.NewGuid(), user.Key);
        var fixture = new Resolvers(user, new ConfigurationBuilder().Build(), access);
        fixture.Roots.BeforeReturn = user.ClearGroups;
        Assert.Null(await fixture.Workflows.ResolveManageAsync(access.SiteRootKey, default));
        Assert.All(await fixture.ResolveAllAsync(access.SiteRootKey), result => Assert.Null(result));
    }

    private static FakeUser Administrator()
    {
        var user = new FakeUser { AllowedSections = [InqivoConstants.SectionAlias] };
        user.AddGroup(Group(Constants.Security.AdminGroupKey, Constants.Security.AdminGroupAlias));
        return user;
    }

    private static IReadOnlyUserGroup Group(Guid key, string alias)
    {
        var group = DispatchProxy.Create<IReadOnlyUserGroup, GroupProxy>();
        var proxy = (GroupProxy)(object)group;
        proxy.Key = key;
        proxy.Alias = alias;
        return group;
    }

    public class GroupProxy : DispatchProxy
    {
        public Guid Key { get; set; }
        public string Alias { get; set; } = "";
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_Key" => Key,
            "get_Alias" => Alias,
            _ => throw new NotSupportedException(targetMethod?.Name),
        };
    }

    private sealed class Resolvers
    {
        public Resolvers(IUser user, IConfiguration configuration, FormSiteAccess access)
        {
            Accessor = new TestAccessor(user);
            Roots = new TestRoots(access);
            Read = new SubmissionAccessResolver(Accessor, configuration, Roots);
            Export = new SubmissionExportAccessResolver(Read, Accessor, configuration);
            Delete = new SubmissionDeleteAccessResolver(Read, Accessor, configuration);
            Workflows = new WorkflowAccessResolver(Accessor, configuration, Roots);
            Diagnostics = new WorkflowDiagnosticsAccessResolver(Accessor, configuration, Workflows);
            Leads = new LeadAccessResolver(Accessor, configuration, Roots);
        }

        public TestAccessor Accessor { get; }
        public TestRoots Roots { get; }
        public SubmissionAccessResolver Read { get; }
        public SubmissionExportAccessResolver Export { get; }
        public SubmissionDeleteAccessResolver Delete { get; }
        public WorkflowAccessResolver Workflows { get; }
        public WorkflowDiagnosticsAccessResolver Diagnostics { get; }
        public LeadAccessResolver Leads { get; }

        public async Task<FormSiteAccess?[]> ResolveAllAsync(Guid root) =>
        [
            await Read.ResolveReadAsync(root, default),
            await Export.ResolveExportAsync(root, default),
            await Delete.ResolveDeleteAsync(root, default),
            await Workflows.ResolveViewAsync(root, default),
            await Workflows.ResolveManageAsync(root, default),
            await Diagnostics.ResolveAsync(root, default),
            await Leads.ResolveAsync(root, LeadGrant.View, default),
            await Leads.ResolveAsync(root, LeadGrant.Manage, default),
            await Leads.ResolveAsync(root, LeadGrant.Delete, default),
        ];
    }

    private sealed class TestRoots(FormSiteAccess initial) : IFormSiteAccessResolver
    {
        public FormSiteAccess? Access { get; set; } = initial;
        public Action? BeforeReturn { get; set; }
        public Task<FormSiteAccess?> ResolveAsync(Guid root, CancellationToken cancellationToken = default)
        {
            BeforeReturn?.Invoke();
            return Task.FromResult(Access?.SiteRootKey == root ? Access : null);
        }
    }

    private sealed class TestAccessor(IUser user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; } = new TestSecurity(user, true);
    }

    private sealed class TestSecurity(IUser user, bool authenticated) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;
        public bool IsAuthenticated() => authenticated;
        public bool UserHasSectionAccess(string section, IUser userObject) =>
            userObject.AllowedSections.Contains(section, StringComparer.OrdinalIgnoreCase);
    }
}
