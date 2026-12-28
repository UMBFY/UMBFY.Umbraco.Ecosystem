namespace UMBFY.Ecosystem.Domain.Enums;

public enum BillingType
{
    Subscription = 0,
    PerpetualPurchase = 1,
    Trial = 2,

    /// <summary>
    /// Costs nothing and never ends. Issued automatically to every connected website that has the product's package,
    /// with no checkout and no limit on the number of websites.
    /// </summary>
    Free = 3,
}
