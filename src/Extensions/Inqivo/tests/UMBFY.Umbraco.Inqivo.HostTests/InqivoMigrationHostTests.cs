using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Persistence;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Infrastructure.Migrations;
using IScope = Umbraco.Cms.Infrastructure.Scoping.IScope;
using IScopeProvider = Umbraco.Cms.Infrastructure.Scoping.IScopeProvider;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.HostTests;

public sealed class InqivoMigrationHostTests(InqivoMigrationHost host) : IClassFixture<InqivoMigrationHost>
{
    [Fact]
    public void Startup_AppliesOnlyFormsTables_OnRequestedProvider()
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(host.UsesSqlServer, scope.Database.DatabaseType != DatabaseType.SQLite);
        string[] tables = [.. scope.SqlContext.SqlSyntax.GetTablesInSchema(scope.Database)];
        Assert.Equal(
            new[] { "umbfyInqivoForm", "umbfyInqivoFormVersion" },
            tables.Where(t => t.StartsWith("umbfyInqivo", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Replay_PreservesDraftAndPublishedSnapshot()
    {
        InqivoFormDto form = NewForm();
        InqivoFormVersionDto version = NewVersion(form.Id);
        form.PublishedVersionNumber = 1;
        form.DraftDefinitionJson = "{\"description\":\"" + new string('x', 5000) + "\"}";
        Insert(form);
        Insert(version);

        using (ICoreScope scope = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            scope.EagerWriteLock(Constants.Locks.KeyValues);
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new InqivoPackageMigrationPlan(), string.Empty);
            Assert.True(result.Successful, result.Exception?.ToString());
            scope.Complete();
        }

        using IScope after = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        InqivoFormDto draft = Assert.Single(after.Database.Fetch<InqivoFormDto>(new Sql("SELECT * FROM umbfyInqivoForm WHERE id = @0", form.Id)));
        InqivoFormVersionDto published = Assert.Single(after.Database.Fetch<InqivoFormVersionDto>(new Sql("SELECT * FROM umbfyInqivoFormVersion WHERE id = @0", version.Id)));
        Assert.Equal((form.SiteRootKey, form.DraftDefinitionJson, 1, 1), (draft.SiteRootKey, draft.DraftDefinitionJson, draft.Revision, draft.PublishedVersionNumber.GetValueOrDefault()));
        Assert.Null(draft.ArchivedUtc);
        Assert.Null(draft.ArchivedBy);
        Assert.Equal((version.FormId, version.VersionNumber, version.DefinitionJson), (published.FormId, published.VersionNumber, published.DefinitionJson));
    }

    [Fact]
    public void VersionNumber_IsUniqueWithinForm_AndRequiresExistingParent()
    {
        InqivoFormDto first = NewForm();
        InqivoFormDto second = NewForm();
        Insert(first);
        Insert(second);
        Insert(NewVersion(first.Id));
        Insert(NewVersion(second.Id));

        Exception duplicate = Assert.ThrowsAny<Exception>(() => Insert(NewVersion(first.Id)));
        AssertConstraint(duplicate, unique: true);
        Exception orphan = Assert.ThrowsAny<Exception>(() => Insert(NewVersion(Guid.NewGuid())));
        AssertConstraint(orphan, unique: false);
    }

    [Fact]
    public void DraftRevisionAndSiteScope_SupportAtomicCompareAndSet()
    {
        InqivoFormDto form = NewForm();
        Insert(form);

        using IScope scope = host.Get<IScopeProvider>().CreateScope();
        const string sql = "UPDATE umbfyInqivoForm SET revision = revision + 1 WHERE id = @0 AND siteRootKey = @1 AND revision = @2";
        Assert.Equal(0, scope.Database.Execute(sql, form.Id, Guid.NewGuid(), 1));
        Assert.Equal(0, scope.Database.Execute(sql, form.Id, form.SiteRootKey, 2));
        Assert.Equal(1, scope.Database.Execute(sql, form.Id, form.SiteRootKey, 1));
        Assert.Equal(0, scope.Database.Execute(sql, form.Id, form.SiteRootKey, 1));
        scope.Complete();
    }

    [Fact]
    public void FormLifecycle_IsScoped_AndPublishedVersionsRemainUnchanged()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        FormSiteAccess other = NewAccess();
        FormDefinition initial = Assert.IsType<FormDefinition>(FormTemplates.Create("contact"));
        FormDraft created = Success(store.Create(access, "Contact", initial));
        Guid id = created.Summary.Id;
        Assert.Equal(1, created.Summary.Revision);
        Assert.Null(created.Summary.PublishedVersionNumber);
        Assert.Equal(FormOperationStatus.NotFound, store.GetDraft(other, id).Status);
        Assert.Empty(store.List(other, 1, 10).Items);
        Assert.Equal(FormOperationStatus.NotFound, store.SaveDraft(other, id, 1, "Foreign", initial).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.Publish(other, id, 1).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.Archive(other, id, 1).Status);

        FormDraft published = Success(store.Publish(access, id, 1));
        Assert.Equal(2, published.Summary.Revision);
        Assert.Equal(1, published.Summary.PublishedVersionNumber);
        FormVersion first = Success(store.GetVersion(access, id, 1));

        FormDefinition renamed = initial with
        {
            Fields = [initial.Fields[2], initial.Fields[0] with { Label = "Full name" }, initial.Fields[1]],
        };
        FormDraft draft = Success(store.SaveDraft(access, id, 2, "Contact updated", renamed));
        Assert.Equal(3, draft.Summary.Revision);
        Assert.Equal(1, draft.Summary.PublishedVersionNumber);
        Assert.Equal(FormOperationStatus.Conflict, store.SaveDraft(access, id, 2, "Stale", initial).Status);
        Assert.Equal(FormOperationStatus.Conflict, store.Publish(access, id, 2).Status);

        FormDraft secondPublished = Success(store.Publish(access, id, 3));
        Assert.Equal(2, secondPublished.Summary.PublishedVersionNumber);
        Assert.Equal(4, secondPublished.Summary.Revision);
        Assert.Equal("Contact", Success(store.GetVersion(access, id, 1)).Summary.DisplayName);
        Assert.Equal(first.Definition.Fields.Select(f => f.Label), Success(store.GetVersion(access, id, 1)).Definition.Fields.Select(f => f.Label));
        FormVersion second = Success(store.GetVersion(access, id, 2));
        Assert.Equal(renamed.Fields.Select(f => f.Id), second.Definition.Fields.Select(f => f.Id));
        Assert.Equal(access.ActorKey, second.Summary.PublishedBy);
        Assert.Equal(new[] { 2, 1 }, store.ListVersions(access, id, 1, 10).Items.Select(v => v.Number));
        Assert.Equal(FormOperationStatus.NotFound, store.GetVersion(other, id, 1).Status);
        Assert.Empty(store.ListVersions(other, id, 1, 10).Items);
        Assert.Single(store.List(access, 1, 10).Items);

        FormDraft archived = Success(store.Archive(access, id, 4));
        Assert.NotNull(archived.Summary.ArchivedUtc);
        Assert.Equal(5, archived.Summary.Revision);
        Assert.Equal(FormOperationStatus.Archived, store.SaveDraft(access, id, 5, "No", initial).Status);
        Assert.Equal(FormOperationStatus.Archived, store.Publish(access, id, 5).Status);
        Assert.Equal(FormOperationStatus.Archived, store.Archive(access, id, 5).Status);
        Assert.Equal(2, store.ListVersions(access, id, 1, 10).Total);
        Assert.Equal("Contact", Success(store.GetVersion(access, id, 1)).Summary.DisplayName);
    }

    [Fact]
    public async Task ConcurrentPublishers_OnlyOneCanAdvanceTheSameDraft()
    {
        FormSiteAccess access = NewAccess();
        Guid id;
        using (IServiceScope services = host.Services.CreateScope())
        {
            IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
            id = Success(store.Create(access, "Concurrent", FormTemplates.Create("contact")!)).Summary.Id;
        }

        using var start = new Barrier(2);
        Task<FormResult<FormDraft>> PublishAsync() => Task.Run(() =>
        {
            using IServiceScope services = host.Services.CreateScope();
            IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return store.Publish(access, id, 1);
        });

        FormResult<FormDraft>[] results = await Task.WhenAll(PublishAsync(), PublishAsync());
        Assert.Single(results, result => result.Status == FormOperationStatus.Success);
        Assert.Single(results, result => result.Status == FormOperationStatus.Conflict);
        using IServiceScope after = host.Services.CreateScope();
        IFormStore final = after.ServiceProvider.GetRequiredService<IFormStore>();
        FormDraft draft = Success(final.GetDraft(access, id));
        Assert.Equal(2, draft.Summary.Revision);
        Assert.Equal(1, draft.Summary.PublishedVersionNumber);
        Assert.Single(final.ListVersions(access, id, 1, 10).Items);
    }

    [Fact]
    public void InvalidDraftAndCorruptPublicationPointer_DoNotWriteHistory()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        Guid blank = Success(store.Create(access, "Blank", FormDefinition.Empty())).Summary.Id;
        Assert.Equal(FormOperationStatus.Invalid, store.Publish(access, blank, 1).Status);
        Assert.Equal(0, store.ListVersions(access, blank, 1, 10).Total);
        Assert.Equal(1, Success(store.GetDraft(access, blank)).Summary.Revision);

        FormDefinition definition = FormTemplates.Create("contact")!;
        Guid id = Success(store.Create(access, "Bad pointer", definition)).Summary.Id;
        // Simulate an invalid pointer left by an out-of-band database change.
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoForm SET publishedVersionNumber = 7 WHERE id = @0", id);
            scope.Complete();
        }
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.Publish(access, id, 1).Status);
        FormDraft after = Success(store.GetDraft(access, id));
        Assert.Equal(7, after.Summary.PublishedVersionNumber);
        Assert.Equal(1, after.Summary.Revision);
        Assert.Empty(store.ListVersions(access, id, 1, 10).Items);

        FormDefinition changedKind = definition with
        {
            Fields = [definition.Fields[0] with { Kind = FormFieldKind.Number }, definition.Fields[1], definition.Fields[2]],
        };
        Assert.Equal(FormOperationStatus.Invalid, store.SaveDraft(access, id, 1, "Changed", changedKind).Status);
    }

    [Fact]
    public void UnknownSchemaVersionCannotBeReadOrOverwritten()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        FormDefinition definition = FormTemplates.Create("contact")!;
        Guid id = Success(store.Create(access, "Future format", definition)).Summary.Id;
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoForm SET draftSchemaVersion = 999 WHERE id = @0", id);
            scope.Complete();
        }
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.GetDraft(access, id).Status);
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.SaveDraft(access, id, 1, "No overwrite", definition).Status);
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.Publish(access, id, 1).Status);
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.Archive(access, id, 1).Status);
        Assert.Equal(1, Assert.Single(store.List(access, 1, 10).Items).Revision);
        Assert.Empty(store.ListVersions(access, id, 1, 10).Items);
    }

    [Fact]
    public async Task ApplicationResolvesScopeForEveryOperation_AndNeverUsesAnUntrustedActor()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        var resolver = new TestResolver(access);
        var application = new FormService(resolver, store);
        Guid root = access.SiteRootKey;

        FormDraft created = Success(await application.CreateAsync(root, "Scoped", "contact"));
        Guid id = created.Summary.Id;
        _ = Success(await application.PublishAsync(root, id, 1));
        Assert.Equal(access.ActorKey, Success(await application.GetVersionAsync(root, id, 1)).Summary.PublishedBy);

        // Revocation on the same service instance cannot leave cached authorization.
        resolver.Access = null;
        Assert.Equal(FormOperationStatus.Forbidden, (await application.ListAsync(root, 1, 10)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.GetDraftAsync(root, id)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.CreateAsync(root, "Denied", "contact")).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.SaveDraftAsync(root, id, 2, "Denied", created.Definition)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.PublishAsync(root, id, 2)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.ArchiveAsync(root, id, 2)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.ListVersionsAsync(root, id, 1, 10)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.GetVersionAsync(root, id, 1)).Status);
        Assert.Single(store.List(access, 1, 10).Items);
        Assert.Equal(2, Success(store.GetDraft(access, id)).Summary.Revision);
        Assert.Single(store.ListVersions(access, id, 1, 10).Items);

        resolver.Access = access;
        Assert.Equal(FormOperationStatus.Forbidden, (await application.GetDraftAsync(Guid.NewGuid(), id)).Status);
    }

    [Fact]
    public async Task ActualNativeScope_RequiresAuthenticationSectionAndRootBrowse()
    {
        IShortStringHelper strings = host.Get<IShortStringHelper>();
        string alias = "inqivoRoot" + Guid.NewGuid().ToString("N");
        var type = new ContentType(strings, Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = alias, Name = "Inqivo test root", AllowedAsRoot = true,
        };
        var typeCreated = await host.Get<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey);
        Assert.True(typeCreated.Success, typeCreated.Result.ToString());

        IContentService content = host.Get<IContentService>();
        IContent rootA = content.Create("Site A", Constants.System.Root, alias);
        IContent rootB = content.Create("Site B", Constants.System.Root, alias);
        Assert.True(content.Save(rootA).Success);
        Assert.True(content.Save(rootB).Success);

        IUser allowed = await CreateEditorAsync(rootA.Id, hasSection: true, canBrowse: true);
        IUser deniedSection = await CreateEditorAsync(rootA.Id, hasSection: false, canBrowse: true);
        IUser deniedBrowse = await CreateEditorAsync(rootA.Id, hasSection: true, canBrowse: false);
        var accessor = new TestSecurityAccessor(allowed);
        var resolver = new FormSiteAccessResolver(accessor, host.Get<IEntityService>(), host.Get<AppCaches>(),
            host.Get<IContentPermissionService>());

        FormSiteAccess resolved = Assert.IsType<FormSiteAccess>(await resolver.ResolveAsync(rootA.Key));
        Assert.Equal(rootA.Key, resolved.SiteRootKey);
        Assert.Equal(allowed.Key, resolved.ActorKey);
        Assert.Null(await resolver.ResolveAsync(rootB.Key));
        Assert.Null(await resolver.ResolveAsync(Guid.Empty));
        Assert.Null(await resolver.ResolveAsync(Guid.NewGuid()));

        accessor.BackOfficeSecurity = new TestSecurity(deniedSection);
        Assert.Null(await resolver.ResolveAsync(rootA.Key));
        accessor.BackOfficeSecurity = new TestSecurity(deniedBrowse);
        Assert.Null(await resolver.ResolveAsync(rootA.Key));
        accessor.BackOfficeSecurity = new TestSecurity(null);
        Assert.Null(await resolver.ResolveAsync(rootA.Key));
    }

    private async Task<IUser> CreateEditorAsync(int rootId, bool hasSection, bool canBrowse)
    {
        string unique = Guid.NewGuid().ToString("N");
        string email = unique + "@example.invalid";
        var group = new UserGroup(host.Get<IShortStringHelper>())
        {
            Key = Guid.NewGuid(),
            Name = "Inqivo test editor " + unique,
            Alias = "inqivoEditor" + unique,
            StartContentId = rootId,
            Permissions = canBrowse ? new HashSet<string> { ActionBrowse.ActionLetter } : [],
            HasAccessToAllLanguages = true,
        };
        group.AddAllowedSection(Constants.Applications.Content);
        if (hasSection)
            group.AddAllowedSection(InqivoConstants.SectionAlias);

        using (ICoreScope scope = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            scope.EagerWriteLock(Constants.Locks.KeyValues);
            var createdGroup = await host.Get<IUserGroupService>().CreateAsync(group, Constants.Security.SuperUserKey);
            Assert.True(createdGroup.Success, createdGroup.Status.ToString());
            var createdUser = await host.Get<IUserService>().CreateAsync(Constants.Security.SuperUserKey,
                new UserCreateModel
                {
                    Email = email, UserName = email, Name = "Inqivo test editor", Kind = UserKind.Default,
                    UserGroupKeys = new HashSet<Guid> { group.Key },
                }, approveUser: true);
            Assert.True(createdUser.Success, createdUser.Status.ToString());
            scope.Complete();
        }

        return host.Get<IUserService>().GetByEmail(email)!;
    }

    private sealed class TestSecurityAccessor(IUser user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; } = new TestSecurity(user);
    }

    private sealed class TestSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;
        public bool IsAuthenticated() => user is not null;
        public bool UserHasSectionAccess(string section, IUser userObject) =>
            userObject.AllowedSections.Contains(section, StringComparer.OrdinalIgnoreCase);
    }

    private static T Success<T>(FormResult<T> result) where T : class
    {
        Assert.Equal(FormOperationStatus.Success, result.Status);
        return Assert.IsType<T>(result.Value);
    }

    private static FormSiteAccess NewAccess() => new(Guid.NewGuid(), Guid.NewGuid());

    private sealed class TestResolver(FormSiteAccess? access) : IFormSiteAccessResolver
    {
        public FormSiteAccess? Access { get; set; } = access;
        public Task<FormSiteAccess?> ResolveAsync(Guid siteRootKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Access);
    }

    private void Insert<T>(T dto) where T : class
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope();
        scope.Database.Insert(dto);
        scope.Complete();
    }

    private void AssertConstraint(Exception error, bool unique)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (host.UsesSqlServer && current is SqlException sql)
            {
                Assert.True(unique ? sql.Number is 2601 or 2627 : sql.Number == 547, $"Unexpected SQL Server error {sql.Number}");
                return;
            }

            if (!host.UsesSqlServer && current is SqliteException sqlite)
            {
                Assert.Equal(unique ? 2067 : 787, sqlite.SqliteExtendedErrorCode);
                return;
            }
        }

        Assert.Fail($"Expected a provider constraint violation but got {error.GetType().Name}.");
    }

    private static InqivoFormDto NewForm() => new()
    {
        Id = Guid.NewGuid(),
        SiteRootKey = Guid.NewGuid(),
        DisplayName = "Example draft",
        DraftDefinitionJson = "{\"fields\":[]}",
        CreatedUtc = DateTime.UtcNow,
        UpdatedUtc = DateTime.UtcNow,
        CreatedBy = Guid.NewGuid(),
        UpdatedBy = Guid.NewGuid(),
    };

    private static InqivoFormVersionDto NewVersion(Guid formId) => new()
    {
        Id = Guid.NewGuid(),
        FormId = formId,
        VersionNumber = 1,
        DisplayName = "Published example",
        DefinitionJson = "{\"fields\":[]}",
        PublishedUtc = DateTime.UtcNow,
        PublishedBy = Guid.NewGuid(),
    };
}
