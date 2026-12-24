namespace UMBFY.Ecosystem.Domain.Enums;

public enum EntitlementSourceType
{
    Subscription = 0,
    Purchase = 1,
    Trial = 2,
    ManualGrant = 3,

    /// <summary>The product's free plan, issued automatically. The source id is the plan.</summary>
    FreePlan = 4,
}
