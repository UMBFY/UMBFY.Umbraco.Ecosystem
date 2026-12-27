using Microsoft.Extensions.DependencyInjection;
using NPoco;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Internal.Persistence;

/// <summary>
/// Makes Umbraco's automatic-relations update safe on SQLite.
/// <para>
/// After every content, media or member save Umbraco runs <c>ContentRelationsUpdate</c> in a scope of its own that
/// takes no lock: it reads the existing relations, then deletes and inserts. Umbraco opens SQLite transactions as
/// deferred, and SQLite cannot turn a transaction that has read into a writer once another connection has committed
/// since: it answers "database is locked" (SQLITE_BUSY_SNAPSHOT) at once, and retrying inside the same transaction
/// can never succeed. Umbraco's own distributed background-job runner commits to <c>umbracoDistributedJob</c> every
/// five seconds on every site, so on SQLite any save can fail this way, and an import of forty pages usually does:
/// that is the "database is locked" (or, through Umbraco's retry policy, the hang) on the first website of a new
/// site.
/// </para>
/// <para>
/// The wrapper below opens the transaction as the writer before Umbraco's handler reads anything, with a write that
/// matches no row (the same one Content Studio's job store uses). A writer waits for the database lock with the
/// connection's busy timeout instead of failing, and Umbraco's handler then runs in that transaction as a child
/// scope. Nothing else changes: the same handler, the same notifications, the same phase. On SQL Server the wrapper
/// calls Umbraco's handler directly.
/// </para>
/// </summary>
internal static class SqliteWriterFirstRelations
{
    /// <summary>Umbraco's handler, by name: it is internal, so it cannot be named as a type.</summary>
    internal const string UmbracoHandlerTypeName = "Umbraco.Cms.Infrastructure.Persistence.Relations.ContentRelationsUpdate";

    /// <summary>A write that matches no row: it makes the transaction the writer and changes nothing.</summary>
    internal const string BecomeWriter = $"DELETE FROM {Constants.DatabaseSchema.Tables.Lock} WHERE id IS NULL";

    /// <summary>
    /// Install the guard once, even when both extensions compile this source into their own assemblies.
    /// Type identity differs between those assemblies, so the assembly-independent status type name is the marker.
    /// </summary>
    internal static void Register(IServiceCollection services)
    {
        if (services.Any(d => d.ServiceType.FullName == typeof(SqliteWriterFirstRelationsStatus).FullName))
        {
            return;
        }

        services.AddSingleton(new SqliteWriterFirstRelationsStatus(Wrap(services)));
        services.AddTransient<INotificationHandler<UmbracoApplicationStartingNotification>, SqliteWriterFirstRelationsStatus.Reporter>();
    }

    /// <summary>
    /// Replaces each registration of Umbraco's relations handler with the wrapper around it. Returns how many
    /// registrations were wrapped; 0 when Umbraco no longer has the handler (then nothing changes).
    /// </summary>
    public static int Wrap(IServiceCollection services)
    {
        int wrapped = 0;
        for (int i = 0; i < services.Count; i++)
        {
            ServiceDescriptor descriptor = services[i];
            if (descriptor.IsKeyedService
                || descriptor.ImplementationType?.FullName != UmbracoHandlerTypeName
                || !descriptor.ServiceType.IsGenericType
                || descriptor.ServiceType.GetGenericTypeDefinition() != typeof(INotificationHandler<>))
            {
                continue;
            }

            Type handlerType = descriptor.ImplementationType;
            Type notificationType = descriptor.ServiceType.GetGenericArguments()[0];
            Type wrapperType = typeof(SqliteWriterFirstNotificationHandler<>).MakeGenericType(notificationType);

            services[i] = new ServiceDescriptor(
                descriptor.ServiceType,
                provider => ActivatorUtilities.CreateInstance(
                    provider,
                    wrapperType,
                    ActivatorUtilities.CreateInstance(provider, handlerType)),
                descriptor.Lifetime);
            wrapped++;
        }

        return wrapped;
    }
}

/// <summary>Runs Umbraco's relations handler in a transaction that, on SQLite, starts as the writer.</summary>
/// <remarks>
/// It is a distributed-cache handler like the one it wraps, so Umbraco calls it at the same point: when the scope
/// that saved the content has completed.
/// </remarks>
internal sealed class SqliteWriterFirstNotificationHandler<TNotification> : IDistributedCacheNotificationHandler<TNotification>
    where TNotification : INotification
{
    private readonly INotificationHandler<TNotification> _inner;
    private readonly IScopeProvider _scopeProvider;

    public SqliteWriterFirstNotificationHandler(object inner, IScopeProvider scopeProvider)
    {
        _inner = (INotificationHandler<TNotification>)inner;
        _scopeProvider = scopeProvider;
    }

    internal INotificationHandler<TNotification> Inner => _inner;

    public void Handle(TNotification notification) => Run(() => _inner.Handle(notification));

    public void Handle(IEnumerable<TNotification> notifications)
    {
        TNotification[] batch = [.. notifications];
        Run(() => _inner.Handle(batch));
    }

    private void Run(Action handle)
    {
        using IScope scope = _scopeProvider.CreateScope();
        if (scope.SqlContext.DatabaseType == DatabaseType.SQLite)
        {
            scope.Database.Execute(SqliteWriterFirstRelations.BecomeWriter);
        }

        handle();
        scope.Complete();
    }
}

/// <summary>How many of Umbraco's relations-handler registrations were wrapped, reported once at startup.</summary>
internal sealed record SqliteWriterFirstRelationsStatus(int Wrapped)
{
    /// <summary>Says at startup whether the SQLite protection is in place, so an Umbraco upgrade that renames
    /// the handler shows in the log instead of as "database is locked" on the next import.</summary>
    internal sealed class Reporter : INotificationHandler<UmbracoApplicationStartingNotification>
    {
        private readonly SqliteWriterFirstRelationsStatus _status;
        private readonly Microsoft.Extensions.Logging.ILogger<Reporter> _logger;

        public Reporter(SqliteWriterFirstRelationsStatus status, Microsoft.Extensions.Logging.ILogger<Reporter> logger)
        {
            _status = status;
            _logger = logger;
        }

        public void Handle(UmbracoApplicationStartingNotification notification)
        {
            if (_status.Wrapped > 0)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogDebug(
                    _logger, "UMBFY: Umbraco's relations update starts as the writer on SQLite ({Count} handlers)", _status.Wrapped);
            }
            else
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(
                    _logger, "UMBFY: Umbraco's relations handler {Type} was not found, so saves on SQLite are not protected from \"database is locked\"", SqliteWriterFirstRelations.UmbracoHandlerTypeName);
            }
        }
    }
}
