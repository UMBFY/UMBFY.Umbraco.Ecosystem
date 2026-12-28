using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

[TableName(MediaOrderPersistenceConstants.OperationTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class MediaOperationDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyMediaOrderOperation")]
    public int Id { get; set; }

    [Column("operationKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyMediaOrderOperation_operationKey", ForColumns = "operationKey")]
    public Guid OperationKey { get; set; }

    [Column("operationType")]
    [Length(64)]
    public string OperationType { get; set; } = string.Empty;

    [Column("initiatedBy")]
    public Guid InitiatedBy { get; set; }

    [Column("status")]
    [Length(32)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderOperation_status", ForColumns = "status")]
    public string Status { get; set; } = MediaOperationStatus.Pending;

    [Column("totalCount")]
    public int TotalCount { get; set; }

    [Column("successCount")]
    public int SuccessCount { get; set; }

    [Column("failureCount")]
    public int FailureCount { get; set; }

    [Column("sanitizedSummary")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? SanitizedSummary { get; set; }

    [Column("startedUtc")]
    public DateTime StartedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("cancelRequested")]
    public bool CancelRequested { get; set; }
}

[TableName(MediaOrderPersistenceConstants.OperationItemTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class MediaOperationItemDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyMediaOrderOperationItem")]
    public int Id { get; set; }

    [Column("operationKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderOperationItem_operationKey", ForColumns = "operationKey")]
    public Guid OperationKey { get; set; }

    [Column("mediaKey")]
    public Guid MediaKey { get; set; }

    [Column("status")]
    [Length(32)]
    public string Status { get; set; } = MediaOperationStatus.Pending;

    [Column("errorCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? ErrorCode { get; set; }

    [Column("detail")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(500)]
    public string? Detail { get; set; }
}

public static class MediaOperationStatus
{
    public const string Pending = "Pending";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string CompletedWithErrors = "CompletedWithErrors";
    public const string Cancelled = "Cancelled";
    public const string Failed = "Failed";
}
