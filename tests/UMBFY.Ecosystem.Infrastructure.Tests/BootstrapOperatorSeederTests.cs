using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

public sealed class BootstrapOperatorSeederTests : IAsyncLifetime
{
    private const string ValidPassword = "Bootstrap-Operator-Pw-1!";

    private SqliteConnection? _connection;
    private EcosystemDbContext? _db;
    private readonly ICredentialHasher _hasher = new Pbkdf2CredentialHasher();

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        _db = new EcosystemDbContext(
            new DbContextOptionsBuilder<EcosystemDbContext>().UseSqlite(_connection).Options);
        await _db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        if (_db is not null)
        {
            await _db.DisposeAsync();
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task NotConfigured_DoesNothing()
    {
        BootstrapOperatorResult result = await BootstrapOperatorSeeder
            .SeedAsync(_db!, _hasher, new EcosystemAdminOptions());

        Assert.Equal(BootstrapOperatorResult.NotConfigured, result);
        Assert.False(await _db!.UmbfyOperators.AnyAsync());
    }

    [Fact]
    public async Task Configured_CreatesActiveSuperAdminWithVerifiablePassword()
    {
        var options = new EcosystemAdminOptions
        {
            BootstrapOperatorEmail = " ops@umbfy.com ",
            BootstrapOperatorPassword = ValidPassword,
            BootstrapOperatorDisplayName = "Platform Ops",
        };

        BootstrapOperatorResult result = await BootstrapOperatorSeeder.SeedAsync(_db!, _hasher, options);

        Assert.Equal(BootstrapOperatorResult.Created, result);
        UmbfyOperator created = await _db!.UmbfyOperators.SingleAsync();
        Assert.Equal("ops@umbfy.com", created.Email);
        Assert.Equal("Platform Ops", created.DisplayName);
        Assert.Equal(OperatorRole.SuperAdmin, created.Role);
        Assert.Equal(OperatorStatus.Active, created.Status);
        Assert.True(created.CanAuthenticate);
        Assert.NotEmpty(created.SecurityStamp);
        Assert.True(_hasher.Verify(ValidPassword, created.PasswordHash, created.PasswordSalt));
        Assert.DoesNotContain(ValidPassword, created.PasswordHash, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExistingOperator_IsNeverOverwritten()
    {
        (string hash, string salt) = _hasher.Hash("Pre-existing-Operator-Pw-1!");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        _db!.UmbfyOperators.Add(new UmbfyOperator
        {
            Id = Guid.NewGuid(),
            Email = "existing@umbfy.com",
            DisplayName = "Existing",
            PasswordHash = hash,
            PasswordSalt = salt,
            Role = OperatorRole.ReadOnly,
            Status = OperatorStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await _db.SaveChangesAsync();

        BootstrapOperatorResult result = await BootstrapOperatorSeeder.SeedAsync(
            _db,
            _hasher,
            new EcosystemAdminOptions
            {
                BootstrapOperatorEmail = "attacker@umbfy.com",
                BootstrapOperatorPassword = ValidPassword,
            });

        Assert.Equal(BootstrapOperatorResult.SkippedOperatorsExist, result);
        UmbfyOperator only = await _db.UmbfyOperators.SingleAsync();
        Assert.Equal("existing@umbfy.com", only.Email);
        Assert.Equal(OperatorRole.ReadOnly, only.Role);
    }

    [Fact]
    public async Task ConcurrentSeed_LosesRaceGracefully_WithoutFailingStartup()
    {
        // Simulates a second instance that passed the empty-table check before the first one
        // committed: the unique index on Email rejects its insert, and it must not throw.
        var options = new EcosystemAdminOptions
        {
            BootstrapOperatorEmail = "ops@umbfy.com",
            BootstrapOperatorPassword = ValidPassword,
        };

        await using var other = new EcosystemDbContext(
            new DbContextOptionsBuilder<EcosystemDbContext>().UseSqlite(_connection!).Options);

        Task<BootstrapOperatorResult> first = BootstrapOperatorSeeder.SeedAsync(_db!, _hasher, options);
        Task<BootstrapOperatorResult> second = BootstrapOperatorSeeder.SeedAsync(other, _hasher, options);
        BootstrapOperatorResult[] results = await Task.WhenAll(first, second);

        Assert.Contains(BootstrapOperatorResult.Created, results);
        Assert.Equal(1, await _db!.UmbfyOperators.CountAsync());
    }

    [Theory]
    [InlineData("ops@umbfy.com", "short")]
    [InlineData("not-an-email", ValidPassword)]
    [InlineData("", ValidPassword)]
    public async Task InvalidConfiguration_ThrowsAndWritesNothing(string email, string password)
    {
        var options = new EcosystemAdminOptions
        {
            BootstrapOperatorEmail = email,
            BootstrapOperatorPassword = password,
        };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => BootstrapOperatorSeeder.SeedAsync(_db!, _hasher, options));
        Assert.False(await _db!.UmbfyOperators.AnyAsync());
    }
}
