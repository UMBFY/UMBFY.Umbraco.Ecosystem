using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>A page that counts for the plan, and what the UMBFY portal still has to hear about it. Only on limited plans.</summary>
[TableName(ContentStudioPersistenceConstants.PlanUseTableName)]
[PrimaryKey("reference", AutoIncrement = false)]
[ExplicitColumns]
public sealed class PlanUseDto
{
    /// <summary>Which page, by id. The same page is never counted twice.</summary>
    [Column("reference")]
    [Length(100)]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioPlanUse")]
    public string Reference { get; set; } = string.Empty;

    /// <summary>The job that decides whether the page counts.</summary>
    [Column("jobId")]
    public Guid JobId { get; set; }

    /// <summary>One of <see cref="PlanUseStates"/>.</summary>
    [Column("state")]
    [Length(16)]
    public string State { get; set; } = string.Empty;

    /// <summary>False until the portal knows the state.</summary>
    [Column("settled")]
    public bool Settled { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}

public static class PlanUseStates
{
    /// <summary>The job is not finished.</summary>
    public const string Held = "held";
    public const string Used = "used";

    /// <summary>The job failed or was stopped, or the result was rejected.</summary>
    public const string Returned = "returned";
}
