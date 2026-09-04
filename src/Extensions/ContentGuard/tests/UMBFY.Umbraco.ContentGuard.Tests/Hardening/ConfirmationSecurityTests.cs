using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Hardening;

public sealed class ConfirmationSecurityTests
{
    private static readonly Guid UserA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UserB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Target = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public void Replay_FailsAfterSingleConsume()
    {
        var store = CreateStore();
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMinutes(5));
        Assert.True(store.TryConsume(UserA, Target, "fp-1"));
        Assert.False(store.TryConsume(UserA, Target, "fp-1"));
    }

    [Fact]
    public void CrossUser_Fails()
    {
        var store = CreateStore();
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMinutes(5));
        Assert.False(store.TryConsume(UserB, Target, "fp-1"));
        Assert.True(store.TryConsume(UserA, Target, "fp-1"));
    }

    [Fact]
    public void CrossOperation_Fails()
    {
        var store = CreateStore();
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMinutes(5), ContentGuardOperation.SafeDelete);
        Assert.False(store.TryConsume(UserA, Target, "fp-1", ContentGuardOperation.Publish));
        Assert.True(store.TryConsume(UserA, Target, "fp-1", ContentGuardOperation.SafeDelete));
    }

    [Fact]
    public void WrongTarget_Fails()
    {
        var store = CreateStore();
        var other = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMinutes(5));
        Assert.False(store.TryConsume(UserA, other, "fp-1"));
    }

    [Fact]
    public void WrongFingerprint_Fails()
    {
        var store = CreateStore();
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMinutes(5));
        Assert.False(store.TryConsume(UserA, Target, "fp-tampered"));
    }

    [Fact]
    public void WrongContext_Fails()
    {
        var store = CreateStore();
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMinutes(5), ContentGuardOperation.Publish, "en");
        Assert.False(store.TryConsume(UserA, Target, "fp-1", ContentGuardOperation.Publish, "da"));
        Assert.True(store.TryConsume(UserA, Target, "fp-1", ContentGuardOperation.Publish, "en"));
    }

    [Fact]
    public void ExpiredTicket_Fails()
    {
        var store = CreateStore();
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMilliseconds(1));
        Thread.Sleep(20);
        Assert.False(store.TryConsume(UserA, Target, "fp-1"));
    }

    [Fact]
    public void ConcurrentConsume_OnlyOneSucceeds()
    {
        var store = CreateStore();
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMinutes(5));
        var results = new bool[20];
        Parallel.For(0, results.Length, i =>
        {
            results[i] = store.TryConsume(UserA, Target, "fp-1");
        });
        Assert.Equal(1, results.Count(x => x));
    }

    [Fact]
    public void PublishTicket_CannotAuthorizeSafeDelete()
    {
        var store = CreateStore();
        store.Register(UserA, Target, "fp-1", TimeSpan.FromMinutes(5), ContentGuardOperation.Publish);
        Assert.False(store.TryConsume(UserA, Target, "fp-1", ContentGuardOperation.SafeDelete));
    }

    private static MemorySafeDeleteConfirmationStore CreateStore()
    {
        var options = new TestOptionsMonitor(new ContentGuardOptions
        {
            SafeDelete = new SafeDeleteOptions { ConfirmationTtlSeconds = 300 },
            PublishGuard = new PublishGuardOptions { ConfirmationTtlSeconds = 300 },
        });
        return new MemorySafeDeleteConfirmationStore(options);
    }

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }
}
