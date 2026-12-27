using System.Globalization;
using System.Text;
using NPoco;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

/// <summary>A stored contact form submission.</summary>
public sealed record FormSubmission(
    Guid Key,
    DateTime CreatedUtc,
    Guid SiteKey,
    Guid PageKey,
    Guid BlockKey,
    string FormName,
    string Name,
    string Email,
    string? Phone,
    string? Company,
    string? Subject,
    string Message,
    bool Consent,
    string DeliveryStatus);

public interface IFormSubmissionStore
{
    Task SaveAsync(FormSubmission submission, CancellationToken cancellationToken = default);

    Task UpdateDeliveryStatusAsync(Guid key, string status, CancellationToken cancellationToken = default);

    /// <summary>Newest first; <paramref name="pages"/> limits the list to those pages (null: all).</summary>
    Task<IReadOnlyList<FormSubmission>> ListAsync(int skip, int take, IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default);

    Task<int> CountAsync(IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default);

    /// <summary>The pages something was sent from, the most recently used first (at most <see cref="EnquiryPages.Max"/>).</summary>
    Task<IReadOnlyCollection<Guid>> PagesAsync(CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid key, CancellationToken cancellationToken = default);
}

public static class FormSubmissionStatus
{
    public const string Sent = "sent";
    public const string NotConfigured = "email-not-configured";
    public const string NoRecipient = "no-recipient";
    public const string Failed = "email-failed";
    public const string Pending = "pending";
}

/// <summary>CSV export of submissions (UTF-8, every cell quoted, spreadsheet formulas neutralised).</summary>
public static class FormSubmissionCsv
{
    public static string Write(IEnumerable<FormSubmission> items)
    {
        StringBuilder sb = new();
        sb.AppendLine("Date (UTC),Form,Name,Email,Phone,Company,Subject,Message,Consent,Delivery");
        foreach (FormSubmission s in items)
        {
            sb.AppendJoin(',', new[]
            {
                s.CreatedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                s.FormName, s.Name, s.Email, s.Phone, s.Company, s.Subject, s.Message,
                s.Consent ? "yes" : "no", s.DeliveryStatus,
            }.Select(Cell)).AppendLine();
        }

        return sb.ToString();
    }

    private static string Cell(string? value)
    {
        string text = value ?? string.Empty;
        if (text.Length > 0 && "=+-@\t\r".Contains(text[0], StringComparison.Ordinal))
        {
            text = "'" + text;
        }

        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}

/// <summary>The page filter shared by the enquiry and signup lists.</summary>
internal static class EnquiryPages
{
    /// <summary>SQL Server takes at most 2100 parameters in a query.</summary>
    public const int Max = 2000;

    public static string Where(IReadOnlyCollection<Guid>? pages) => pages is null ? string.Empty : " WHERE pageKey IN (@pages)";

    public static object[] Args(IReadOnlyCollection<Guid>? pages) => pages is null ? [] : [new { pages }];
}

/// <summary>NPoco store (SQLite + SQL Server) using Umbraco scopes.</summary>
public sealed class NPocoFormSubmissionStore : IFormSubmissionStore
{
    private readonly IScopeProvider _scopes;

    public NPocoFormSubmissionStore(IScopeProvider scopes) => _scopes = scopes;

    public Task SaveAsync(FormSubmission submission, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopes.CreateScope();
        scope.Database.Insert(FormSubmissionDto.From(submission));
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task UpdateDeliveryStatusAsync(Guid key, string status, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopes.CreateScope();
        scope.Database.Execute(
            $"UPDATE {FormSubmissionDto.TableName} SET deliveryStatus = @0 WHERE submissionKey = @1",
            status,
            key);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<FormSubmission>> ListAsync(int skip, int take, IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (pages is { Count: 0 })
        {
            return Task.FromResult<IReadOnlyList<FormSubmission>>([]);
        }

        using IScope scope = _scopes.CreateScope(autoComplete: true);
        List<FormSubmissionDto> rows = scope.Database.SkipTake<FormSubmissionDto>(
            Math.Max(0, skip),
            Math.Clamp(take, 1, 200),
            $"SELECT * FROM {FormSubmissionDto.TableName}{EnquiryPages.Where(pages)} ORDER BY createdUtc DESC",
            EnquiryPages.Args(pages));
        return Task.FromResult<IReadOnlyList<FormSubmission>>(rows.Select(r => r.ToModel()).ToArray());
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
            $"SELECT COUNT(*) FROM {FormSubmissionDto.TableName}{EnquiryPages.Where(pages)}",
            EnquiryPages.Args(pages)));
    }

    public Task<IReadOnlyCollection<Guid>> PagesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopes.CreateScope(autoComplete: true);
        return Task.FromResult<IReadOnlyCollection<Guid>>(scope.Database
            .Fetch<Guid>($"SELECT pageKey FROM {FormSubmissionDto.TableName} GROUP BY pageKey ORDER BY MAX(createdUtc) DESC")
            .Take(EnquiryPages.Max)
            .ToArray());
    }

    public Task<bool> DeleteAsync(Guid key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopes.CreateScope();
        int affected = scope.Database.Execute($"DELETE FROM {FormSubmissionDto.TableName} WHERE submissionKey = @0", key);
        scope.Complete();
        return Task.FromResult(affected > 0);
    }
}

[TableName(TableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class FormSubmissionDto
{
    public const string TableName = "umbfyStarterKitFormSubmission";

    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyStarterKitFormSubmission")]
    public int Id { get; set; }

    [Column("submissionKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyStarterKitFormSubmission_key")]
    public Guid SubmissionKey { get; set; }

    [Column("createdUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyStarterKitFormSubmission_created")]
    public DateTime CreatedUtc { get; set; }

    [Column("siteKey")]
    public Guid SiteKey { get; set; }

    [Column("pageKey")]
    public Guid PageKey { get; set; }

    [Column("blockKey")]
    public Guid BlockKey { get; set; }

    [Column("formName")]
    [Length(256)]
    public string FormName { get; set; } = string.Empty;

    [Column("name")]
    [Length(200)]
    public string Name { get; set; } = string.Empty;

    [Column("email")]
    [Length(320)]
    public string Email { get; set; } = string.Empty;

    [Column("phone")]
    [Length(50)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Phone { get; set; }

    [Column("company")]
    [Length(200)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Company { get; set; }

    [Column("subject")]
    [Length(200)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Subject { get; set; }

    [Column("message")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string Message { get; set; } = string.Empty;

    [Column("consent")]
    public bool Consent { get; set; }

    [Column("deliveryStatus")]
    [Length(64)]
    public string DeliveryStatus { get; set; } = FormSubmissionStatus.Pending;

    public static FormSubmissionDto From(FormSubmission s) => new()
    {
        SubmissionKey = s.Key,
        CreatedUtc = s.CreatedUtc,
        SiteKey = s.SiteKey,
        PageKey = s.PageKey,
        BlockKey = s.BlockKey,
        FormName = s.FormName,
        Name = s.Name,
        Email = s.Email,
        Phone = s.Phone,
        Company = s.Company,
        Subject = s.Subject,
        Message = s.Message,
        Consent = s.Consent,
        DeliveryStatus = s.DeliveryStatus,
    };

    public FormSubmission ToModel() => new(
        SubmissionKey,
        DateTime.SpecifyKind(CreatedUtc, DateTimeKind.Utc),
        SiteKey,
        PageKey,
        BlockKey,
        FormName,
        Name,
        Email,
        Phone,
        Company,
        Subject,
        Message,
        Consent,
        DeliveryStatus);
}

public sealed class CreateStarterKitFormTables : AsyncMigrationBase
{
    public CreateStarterKitFormTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(FormSubmissionDto.TableName))
        {
            Create.Table<FormSubmissionDto>().Do();
        }

        return Task.CompletedTask;
    }
}
