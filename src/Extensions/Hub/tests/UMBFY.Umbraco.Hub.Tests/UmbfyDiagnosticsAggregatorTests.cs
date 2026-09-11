using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.Hub.Services;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class UmbfyDiagnosticsAggregatorTests
{
    [Fact]
    public void Sanitizer_Excludes_Secret_Values()
    {
        var snapshot = new UmbfyDiagnosticsSnapshot
        {
            PackageId = "UMBFY.Umbraco.Test",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Entries =
            [
                new UmbfyDiagnosticsEntry
                {
                    Key = "safe",
                    Label = "Safe",
                    Value = "ok",
                },
                new UmbfyDiagnosticsEntry
                {
                    Key = "db.ConnectionString",
                    Label = "Connection string",
                    Value = "Server=.;Password=secret",
                },
                new UmbfyDiagnosticsEntry
                {
                    Key = "token",
                    Label = "Token",
                    Value = "ApiKey=abc123;RefreshToken=zzz",
                },
                new UmbfyDiagnosticsEntry
                {
                    Key = "redis.uri",
                    Label = "Store",
                    Value = "Redis://user:pass@localhost:6379",
                },
            ],
        };

        UmbfyDiagnosticsSnapshot sanitized = UmbfyDiagnosticsSanitizer.Sanitize(snapshot);
        string json = JsonSerializer.Serialize(sanitized);

        Assert.DoesNotContain("Password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ConnectionString", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ApiKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("RefreshToken", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Redis://", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("safe", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Aggregator_Isolates_Provider_Failures()
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry([]);
        var aggregator = new UmbfyDiagnosticsAggregator(
            [
                new StubDiagnosticsProvider("UMBFY.A", succeed: true),
                new StubDiagnosticsProvider("UMBFY.B", succeed: false),
                new StubDiagnosticsProvider("UMBFY.C", succeed: true),
            ],
            registry,
            NullLogger<UmbfyDiagnosticsAggregator>.Instance);

        IReadOnlyList<UmbfyDiagnosticsSnapshot> snapshots = await aggregator.GetAllAsync();
        Assert.Equal(2, snapshots.Count);
        Assert.DoesNotContain(snapshots, item => item.PackageId == "UMBFY.B");
    }

    private sealed class StubDiagnosticsProvider(string packageId, bool succeed) : IUmbfyPackageDiagnosticsProvider
    {
        public string PackageId => packageId;
        public bool HasDiagnostics => true;

        public Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
        {
            if (!succeed)
            {
                throw new InvalidOperationException("boom");
            }

            return Task.FromResult(new UmbfyDiagnosticsSnapshot
            {
                PackageId = PackageId,
                GeneratedUtc = DateTimeOffset.UtcNow,
                Entries =
                [
                    new UmbfyDiagnosticsEntry { Key = "k", Label = "L", Value = "v" },
                ],
            });
        }
    }
}
