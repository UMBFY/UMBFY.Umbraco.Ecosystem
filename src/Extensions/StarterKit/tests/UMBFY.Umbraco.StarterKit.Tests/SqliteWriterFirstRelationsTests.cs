using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using UMBFY.Umbraco.Internal.Persistence;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Infrastructure.Scoping;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// The SQLite "database is locked" on a new site's first import (RELEASE-GATES §26): Umbraco's relations update reads
/// before it writes in a transaction that takes no lock, so a commit by Umbraco's background-job runner in between
/// fails the save. The wrapper makes that transaction the writer first.
/// </summary>
public sealed class SqliteWriterFirstRelationsTests
{
    [Fact]
    public void UmbracoStillHasTheRelationsHandlerThisWraps()
    {
        // The handler is internal and found by name. If an Umbraco release renames or removes it, the protection is
        // silently gone: this fails on that release, on both channels the package supports.
        Type? handler = typeof(IScopeProvider).Assembly.GetType(SqliteWriterFirstRelations.UmbracoHandlerTypeName);

        Assert.NotNull(handler);
        Assert.True(typeof(INotificationHandler<ContentSavedNotification>).IsAssignableFrom(handler));
        Assert.True(typeof(INotificationHandler<MediaSavedNotification>).IsAssignableFrom(handler));
        Assert.True(typeof(IDistributedCacheNotificationHandler).IsAssignableFrom(handler));
    }

    [Fact]
    public void EveryRegistrationOfTheHandlerIsWrapped_AndNothingElse()
    {
        Type handler = typeof(IScopeProvider).Assembly.GetType(SqliteWriterFirstRelations.UmbracoHandlerTypeName)!;
        ServiceCollection services = new();
        ((ICollection<ServiceDescriptor>)services).Add(new ServiceDescriptor(typeof(INotificationHandler<ContentSavedNotification>), handler, ServiceLifetime.Transient));
        ((ICollection<ServiceDescriptor>)services).Add(new ServiceDescriptor(typeof(INotificationHandler<MediaSavedNotification>), handler, ServiceLifetime.Transient));
        services.AddTransient<INotificationHandler<ContentSavedNotification>, OtherHandler>();

        Assert.Equal(2, SqliteWriterFirstRelations.Wrap(services));
        Assert.Equal(3, services.Count);
        Assert.All(services.Take(2), d =>
        {
            Assert.Null(d.ImplementationType);
            Assert.NotNull(d.ImplementationFactory);
            Assert.Equal(ServiceLifetime.Transient, d.Lifetime);
        });
        Assert.Equal(typeof(OtherHandler), services[2].ImplementationType);

        // Wrapping twice (two packages, or a composer that runs again) wraps nothing more.
        Assert.Equal(0, SqliteWriterFirstRelations.Wrap(services));
    }

    [Fact]
    public void RegisterInstallsTheGuardAndReporterOnlyOnce()
    {
        Type handler = typeof(IScopeProvider).Assembly.GetType(SqliteWriterFirstRelations.UmbracoHandlerTypeName)!;
        ServiceCollection services = new();
        ((ICollection<ServiceDescriptor>)services).Add(new ServiceDescriptor(typeof(INotificationHandler<ContentSavedNotification>), handler, ServiceLifetime.Transient));

        SqliteWriterFirstRelations.Register(services);
        SqliteWriterFirstRelations.Register(services);

        Assert.Single(services.Where(d => d.ServiceType == typeof(SqliteWriterFirstRelationsStatus)));
        Assert.Single(services.Where(d => d.ServiceType == typeof(INotificationHandler<UmbracoApplicationStartingNotification>)));
        Assert.Single(services.Where(d => d.ServiceType == typeof(INotificationHandler<ContentSavedNotification>)));
        Assert.DoesNotContain(services, d => d.ImplementationType == handler);
    }

    [Fact]
    public void TheWrapperIsADistributedCacheHandler_SoUmbracoRunsItWhereItRanItsOwn()
    {
        // Umbraco runs these handlers when the saving scope completes, selected by this marker interface.
        Assert.True(typeof(IDistributedCacheNotificationHandler)
            .IsAssignableFrom(typeof(SqliteWriterFirstNotificationHandler<ContentSavedNotification>)));
    }

    [Fact]
    public void TheWrapperRunsTheInnerHandlerOnceForABatch_AndCompletesItsScope()
    {
        Recorder calls = new();
        IScope scope = Fake<IScope>(calls, name => name switch
        {
            "get_SqlContext" => Fake<global::Umbraco.Cms.Infrastructure.Persistence.ISqlContext>(
                calls, n => n == "get_DatabaseType" ? NPoco.DatabaseType.PostgreSQL : null),
            _ => null,
        });
        IScopeProvider scopes = Fake<IScopeProvider>(calls, name => name == "CreateScope" ? scope : null);
        CountingHandler inner = new();

        SqliteWriterFirstNotificationHandler<ContentSavedNotification> wrapper = new(inner, scopes);
        wrapper.Handle([Notification(), Notification()]);

        Assert.Equal(1, inner.Batches);
        Assert.Equal(2, inner.Notifications);
        Assert.Equal(1, calls.Count("Complete"));
        Assert.Equal(1, calls.Count("Dispose"));
        // Not SQLite (any other provider): no extra statement.
        Assert.Equal(0, calls.Count("get_Database"));
    }

    private static ContentSavedNotification Notification() =>
        new(Array.Empty<global::Umbraco.Cms.Core.Models.IContent>(), new EventMessages());

    private static T Fake<T>(Recorder calls, Func<string, object?> answer)
        where T : class
    {
        T proxy = DispatchProxy.Create<T, FakeProxy>();
        FakeProxy fake = (FakeProxy)(object)proxy;
        fake.Calls = calls;
        fake.Answer = answer;
        return proxy;
    }

    public sealed class Recorder
    {
        private readonly List<string> _names = [];

        public void Add(string name) => _names.Add(name);

        public int Count(string name) => _names.Count(n => n == name);
    }

    public class FakeProxy : DispatchProxy
    {
        internal Recorder Calls { get; set; } = null!;

        internal Func<string, object?> Answer { get; set; } = _ => null;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            string name = targetMethod!.Name;
            Calls.Add(name);
            object? value = Answer(name);
            if (value is not null || !targetMethod.ReturnType.IsValueType || targetMethod.ReturnType == typeof(void))
            {
                return value;
            }

            return Activator.CreateInstance(targetMethod.ReturnType);
        }
    }

    private sealed class OtherHandler : INotificationHandler<ContentSavedNotification>
    {
        public void Handle(ContentSavedNotification notification)
        {
        }
    }

    private sealed class CountingHandler : INotificationHandler<ContentSavedNotification>
    {
        public int Batches { get; private set; }

        public int Notifications { get; private set; }

        public void Handle(ContentSavedNotification notification) => Notifications++;

        public void Handle(IEnumerable<ContentSavedNotification> notifications)
        {
            Batches++;
            foreach (ContentSavedNotification _ in notifications)
            {
                Notifications++;
            }
        }
    }
}
