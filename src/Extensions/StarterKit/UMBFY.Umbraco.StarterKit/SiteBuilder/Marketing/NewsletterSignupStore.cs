using System.Text.Json;
using NPoco;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;
using Umbraco.Cms.Infrastructure.Scoping;

using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

/// <summary>
/// A newsletter signup: the consent record (what the visitor agreed to, when and where) plus its
/// delivery state. IP addresses are passed to the tool once and never stored.
/// </summary>
public sealed record NewsletterSignup(
    Guid Key,
    DateTime CreatedUtc,
    Guid SiteKey,
    Guid PageKey,
    Guid BlockKey,
    string Source,
    string Connection,
    string ListId,
    string Email,
    string? FirstName,
    string? LastName,
    bool DoubleOptIn,
    string? ConsentText,
    string? SourceUrl,
    IReadOnlyList<string> Tags,
    IReadOnlyDictionary<string, string> Attribution,
    string Status,
    int Attempts,
    string? Detail);

public static class NewsletterSignupStatus
{
    public const string Pending = "pending";
    public const string Delivered = "delivered";
    public const string Failed = "failed";
    public const string Rejected = "rejected";
}

public static class NewsletterSignupSource
{
    public const string Newsletter = "newsletter";
    public const string ContactForm = "contact-form";
}

public interface INewsletterSignupStore
{
    Task SaveAsync(NewsletterSignup signup, CancellationToken cancellationToken = default);

    Task UpdateStatusAsync(Guid key, string status, int attempts, string? detail, CancellationToken cancellationToken = default);

    /// <summary>Failed signups younger than <paramref name="since"/> with fewer than <paramref name="maxAttempts"/> attempts.</summary>
    Task<IReadOnlyList<NewsletterSignup>> ListRetryableAsync(int maxAttempts, DateTime since, int take, CancellationToken cancellationToken = default);

    /// <summary>Newest first; <paramref name="pages"/> limits the list to those pages (null: all).</summary>
    Task<IReadOnlyList<NewsletterSignup>> ListAsync(int skip, int take, IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default);

    Task<int> CountAsync(IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default);

    /// <summary>The pages something was sent from, the most recently used first (at most <see cref="EnquiryPages.Max"/>).</summary>
    Task<IReadOnlyCollection<Guid>> PagesAsync(CancellationToken cancellationToken = default);
}

public sealed class NPocoNewsletterSignupStore : INewsletterSignupStore
{
    private readonly IScopeProvider _scopes;

    public NPocoNewsletterSignupStore(IScopeProvider scopes) => _scopes = scopes;

    public Task SaveAsync(NewsletterSignup signup, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopes.CreateScope();
        scope.Database.Insert(NewsletterSignupDto.From(signup));
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task UpdateStatusAsync(Guid key, string status, int attempts, string? detail, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopes.CreateScope();
        scope.Database.Execute(
            $"UPDATE {NewsletterSignupDto.TableName} SET status = @0, attempts = @1, detail = @2, updatedUtc = @3 WHERE signupKey = @4",
            status,
            attempts,
            (object?)NewsletterSignupDto.Trim(detail, 500) ?? DBNull.Value,
            DateTime.UtcNow,
            key);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<NewsletterSignup>> ListRetryableAsync(int maxAttempts, DateTime since, int take, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopes.CreateScope(autoComplete: true);
        List<NewsletterSignupDto> rows = scope.Database.SkipTake<NewsletterSignupDto>(
            0,
            Math.Clamp(take, 1, 200),
            $"SELECT * FROM {NewsletterSignupDto.TableName} WHERE status = @0 AND attempts < @1 AND createdUtc >= @2 ORDER BY createdUtc",
            NewsletterSignupStatus.Failed,
            maxAttempts,
            since);
        return Task.FromResult<IReadOnlyList<NewsletterSignup>>(rows.Select(r => r.ToModel()).ToArray());
    }

    public Task<IReadOnlyList<NewsletterSignup>> ListAsync(int skip, int take, IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (pages is { Count: 0 })
        {
            return Task.FromResult<IReadOnlyList<NewsletterSignup>>([]);
        }

        using IScope scope = _scopes.CreateScope(autoComplete: true);
        List<NewsletterSignupDto> rows = scope.Database.SkipTake<NewsletterSignupDto>(
            Math.Max(0, skip),
            Math.Clamp(take, 1, 200),
            $"SELECT * FROM {NewsletterSignupDto.TableName}{EnquiryPages.Where(pages)} ORDER BY createdUtc DESC",
            EnquiryPages.Args(pages));
        return Task.FromResult<IReadOnlyList<NewsletterSignup>>(rows.Select(r => r.ToModel()).ToArray());
    }

    public Task<int> CountAsync(IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (pages is { Count: 0 })
        {
            return Task.FromResult(0);
        }

        using IScope scope = _scopes.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {NewsletterSignupDto.TableName}{EnquiryPages.Where(pages)}",
            EnquiryPages.Args(pages)));
    }

    public Task<IReadOnlyCollection<Guid>> PagesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopes.CreateScope(autoComplete: true);
        return Task.FromResult<IReadOnlyCollection<Guid>>(scope.Database
            .Fetch<Guid>($"SELECT pageKey FROM {NewsletterSignupDto.TableName} GROUP BY pageKey ORDER BY MAX(createdUtc) DESC")
            .Take(EnquiryPages.Max)
            .ToArray());
    }
}

[TableName(TableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class NewsletterSignupDto
{
    public const string TableName = "umbfyStarterKitNewsletterSignup";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyStarterKitNewsletterSignup")]
    public int Id { get; set; }

    [Column("signupKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyStarterKitNewsletterSignup_key")]
    public Guid SignupKey { get; set; }

    [Column("createdUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyStarterKitNewsletterSignup_created")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("siteKey")]
    public Guid SiteKey { get; set; }

    [Column("pageKey")]
    public Guid PageKey { get; set; }

    [Column("blockKey")]
    public Guid BlockKey { get; set; }

    [Column("source")]
    [Length(32)]
    public string Source { get; set; } = NewsletterSignupSource.Newsletter;

    [Column("connectionName")]
    [Length(100)]
    public string ConnectionName { get; set; } = string.Empty;

    [Column("listId")]
    [Length(200)]
    public string ListId { get; set; } = string.Empty;

    [Column("email")]
    [Length(320)]
    public string Email { get; set; } = string.Empty;

    [Column("firstName")]
    [Length(200)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? FirstName { get; set; }

    [Column("lastName")]
    [Length(200)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? LastName { get; set; }

    [Column("doubleOptIn")]
    public bool DoubleOptIn { get; set; }

    [Column("consentText")]
    [Length(1000)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? ConsentText { get; set; }

    [Column("sourceUrl")]
    [Length(2000)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? SourceUrl { get; set; }

    [Column("tags")]
    [Length(1000)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Tags { get; set; }

    [Column("attribution")]
    [Length(2000)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Attribution { get; set; }

    [Column("status")]
    [Length(32)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyStarterKitNewsletterSignup_status")]
    public string Status { get; set; } = NewsletterSignupStatus.Pending;

    [Column("attempts")]
    public int Attempts { get; set; }

    [Column("detail")]
    [Length(500)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Detail { get; set; }

    public static NewsletterSignupDto From(NewsletterSignup s) => new()
    {
        SignupKey = s.Key,
        CreatedUtc = s.CreatedUtc,
        UpdatedUtc = s.CreatedUtc,
        SiteKey = s.SiteKey,
        PageKey = s.PageKey,
        BlockKey = s.BlockKey,
        Source = s.Source,
        ConnectionName = Trim(s.Connection, 100)!,
        ListId = Trim(s.ListId, 200)!,
        Email = s.Email,
        FirstName = Trim(s.FirstName, 200),
        LastName = Trim(s.LastName, 200),
        DoubleOptIn = s.DoubleOptIn,
        ConsentText = Trim(s.ConsentText, 1000),
        SourceUrl = Trim(s.SourceUrl, 2000),
        Tags = s.Tags.Count == 0 ? null : Trim(JsonSerializer.Serialize(s.Tags, Json), 1000),
        Attribution = s.Attribution.Count == 0 ? null : Trim(JsonSerializer.Serialize(s.Attribution, Json), 2000),
        Status = s.Status,
        Attempts = s.Attempts,
        Detail = Trim(s.Detail, 500),
    };

    public NewsletterSignup ToModel() => new(
        SignupKey,
        DateTime.SpecifyKind(CreatedUtc, DateTimeKind.Utc),
        SiteKey,
        PageKey,
        BlockKey,
        Source,
        ConnectionName,
        ListId,
        Email,
        FirstName,
        LastName,
        DoubleOptIn,
        ConsentText,
        SourceUrl,
        Read<string[]>(Tags) ?? [],
        Read<Dictionary<string, string>>(Attribution) ?? new Dictionary<string, string>(),
        Status,
        Attempts,
        Detail);

    internal static string? Trim(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];

    private static T? Read<T>(string? json)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed class CreateStarterKitMarketingTables : AsyncMigrationBase
{
    public CreateStarterKitMarketingTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(NewsletterSignupDto.TableName))
        {
            Create.Table<NewsletterSignupDto>().Do();
        }

        return Task.CompletedTask;
    }
}
