using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Persistence.Repositories;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class StarterKitContentTypeCacheTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Save_InvalidatesBothCachesOnlyAfterSuccessfulWriterScopeDisposal(bool success)
    {
        var calls = new List<string>();
        using var caches = AppCaches.Create(NoAppCache.Instance);
        IAppPolicyCache isolated = caches.IsolatedCaches.GetOrCreate<IContentType>();
        isolated.Insert("dataset", () => "stale");
        var scope = Proxy.Create<ICoreScope>(method => { calls.Add(method.Name); return method.ReturnType == typeof(bool) ? true : null; });
        var scopes = Proxy.Create<ICoreScopeProvider>(_ => scope);
        var contentTypes = Proxy.Create<IContentTypeService>(_ =>
        {
            calls.Add("CreateAsync");
            return Task.FromResult(success
                ? Attempt.Succeed(ContentTypeOperationStatus.Success)
                : Attempt.Fail(ContentTypeOperationStatus.NameCannotBeEmpty));
        });
        var common = Proxy.Create<IContentTypeCommonRepository>(_ =>
        {
            Assert.Equal("stale", isolated.Get("dataset"));
            calls.Add("ClearCommonCache");
            return null;
        });
        var installer = CreateInstaller(contentTypes, common, caches, scopes);

        Attempt<ContentTypeOperationStatus> result = await installer.CreateTypeAsync(null!);

        Assert.Equal(success, result.Success);
        Assert.Equal(success
            ? ["WriteLock", "CreateAsync", "Complete", "Dispose", "ClearCommonCache"]
            : new[] { "WriteLock", "CreateAsync", "Complete", "Dispose" }, calls);
        Assert.Equal(success ? null : "stale", isolated.Get("dataset"));
    }

    [Fact]
    public async Task Reload_RecoversStaleDocumentTypeDatasetWithoutRepeatingTheSave()
    {
        Guid key = Guid.NewGuid();
        IContentType persisted = Proxy.Create<IContentType>(_ => key);
        using var caches = AppCaches.Create(NoAppCache.Instance);
        IAppPolicyCache isolated = caches.IsolatedCaches.GetOrCreate<IContentType>();
        isolated.Insert("dataset", () => "stale");
        int clears = 0;
        var common = Proxy.Create<IContentTypeCommonRepository>(_ => { clears++; return null; });
        var contentTypes = Proxy.Create<IContentTypeService>(method =>
        {
            Assert.Equal("Get", method.Name); // no CreateAsync, UpdateAsync, or other side effects
            return isolated.Get("dataset") is null ? persisted : null;
        });
        var installer = CreateInstaller(contentTypes, common, caches);

        IContentType reloaded = await installer.ReloadCreatedContentTypeAsync(key, "umbfyCtaBannerSettings", default);

        Assert.Same(persisted, reloaded);
        Assert.Equal(1, clears);
    }

    [Fact]
    public async Task Reload_RejectsWrongIdentityAndKeepsTheFailureBounded()
    {
        int clears = 0;
        IContentType other = Proxy.Create<IContentType>(_ => Guid.NewGuid());
        var installer = CreateInstaller(
            Proxy.Create<IContentTypeService>(_ => other),
            Proxy.Create<IContentTypeCommonRepository>(_ => { clears++; return null; }),
            AppCaches.NoCache);

        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            installer.ReloadCreatedContentTypeAsync(Guid.NewGuid(), "umbfyCtaBannerSettings", default));

        Assert.Contains("created but could not be reloaded", error.Message);
        Assert.Equal(2, clears);
    }

    // CI 2026-12-30 (qa / starter-kit-qa on 895b9243): a fresh install lost Card Grid's "description". The section's
    // own field was moved into the Intro Text composition, then a later step saved a copy read before that move:
    // Umbraco updated the old property row by an id that no longer existed, and the field was gone.
    [Fact]
    public void Freshness_FindsAPropertyTheDatabaseNoLongerHas()
    {
        IContentType stale = CardGrid();

        Assert.Equal("description", StarterKitContentTypeFreshness.RemovedSinceRead(stale, new HashSet<int> { 6 }));
        Assert.Null(StarterKitContentTypeFreshness.RemovedSinceRead(stale, new HashSet<int> { 5, 6 }));

        // A property added in memory has no id yet, and a type that was never saved is never stale.
        stale.AddPropertyType(new PropertyType(Strings, "Umbraco.TextBox", ValueStorageType.Nvarchar, "eyebrow") { Name = "Eyebrow" }, "content", "Content");
        Assert.Null(StarterKitContentTypeFreshness.RemovedSinceRead(stale, new HashSet<int> { 5, 6 }));
        Assert.Null(StarterKitContentTypeFreshness.RemovedSinceRead(new ContentType(Strings, -1) { Alias = "umbfyNew" }, new HashSet<int>()));
    }

    [Fact]
    public async Task Update_RefusesAStaleCopyWithoutSaving_AndClearsTheCaches()
    {
        int clears = 0;
        var contentTypes = Proxy.Create<IContentTypeService>(method => throw new InvalidOperationException(method.Name + " must not be called"));
        var installer = CreateInstaller(
            contentTypes,
            Proxy.Create<IContentTypeCommonRepository>(_ => { clears++; return null; }),
            AppCaches.NoCache,
            freshness: new StoredIds(6));

        Attempt<ContentTypeOperationStatus> result = await installer.UpdateTypeAsync(CardGrid());

        Assert.False(result.Success);
        Assert.Equal(1, clears); // the cache holds the stale copy: the next read must come from the database
    }

    [Fact]
    public async Task Update_SavesACurrentCopy()
    {
        int updates = 0;
        var contentTypes = Proxy.Create<IContentTypeService>(method =>
        {
            Assert.Equal("UpdateAsync", method.Name);
            updates++;
            return Task.FromResult(Attempt.Succeed(ContentTypeOperationStatus.Success));
        });
        var installer = CreateInstaller(
            contentTypes, Proxy.Create<IContentTypeCommonRepository>(_ => null), AppCaches.NoCache, freshness: new StoredIds(5, 6));

        Attempt<ContentTypeOperationStatus> result = await installer.UpdateTypeAsync(CardGrid());

        Assert.True(result.Success);
        Assert.Equal(1, updates);
    }

    private static readonly IShortStringHelper Strings = new DefaultShortStringHelper(new DefaultShortStringHelperConfig());

    /// <summary>Card Grid as read before the move: its own "description" (id 5) and "heading" (id 6).</summary>
    private static IContentType CardGrid()
    {
        var type = new ContentType(Strings, -1) { Alias = "umbfyCardGrid", Id = 10 };
        type.AddPropertyType(new PropertyType(Strings, "Umbraco.TextArea", ValueStorageType.Ntext, "description") { Name = "Description", Id = 5 }, "content", "Content");
        type.AddPropertyType(new PropertyType(Strings, "Umbraco.TextBox", ValueStorageType.Nvarchar, "heading") { Name = "Heading", Id = 6 }, "content", "Content");
        return type;
    }

    private sealed class StoredIds(params int[] ids) : IStarterKitContentTypeFreshness
    {
        public IReadOnlySet<int> StoredPropertyTypeIds(int contentTypeId) => ids.ToHashSet();
    }

    private static StarterKitComponentSchemaInstaller CreateInstaller(
        IContentTypeService contentTypes,
        IContentTypeCommonRepository common,
        AppCaches caches,
        ICoreScopeProvider? scopes = null,
        IStarterKitContentTypeFreshness? freshness = null) =>
        new(contentTypes, null!, null!, null!, null!, null!, null!, null!, null!,
            NullLogger<StarterKitComponentSchemaInstaller>.Instance,
            scopes: scopes, commonContentTypes: common, appCaches: caches, freshness: freshness);

    private class Proxy : DispatchProxy
    {
        private Func<MethodInfo, object?> _invoke = null!;

        public static T Create<T>(Func<MethodInfo, object?> invoke) where T : class
        {
            T proxy = Create<T, Proxy>();
            ((Proxy)(object)proxy)._invoke = invoke;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => _invoke(targetMethod!);
    }
}
