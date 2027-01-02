using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>Separates purchase checkouts from legacy subscription references and test payment identities.</summary>
internal static class PerpetualPurchaseCheckout
{
    private const string Prefix = "purchase:";
    private const string InvoicePrefix = "in_test_purchase_";
    private const string PaymentPrefix = "pi_test_purchase_";

    public static string Reference(Guid purchaseId) => $"{Prefix}{purchaseId:D}";

    public static bool IsPurchase(string? reference) =>
        reference?.StartsWith(Prefix, StringComparison.Ordinal) == true;

    public static bool TryGetPurchaseId(string? reference, out Guid purchaseId)
    {
        purchaseId = Guid.Empty;
        return IsPurchase(reference) && Guid.TryParseExact(reference![Prefix.Length..], "D", out purchaseId);
    }

    public static string InvoiceReference(Guid checkoutId) => $"{InvoicePrefix}{checkoutId:N}";

    public static string PaymentReference(Guid checkoutId) => $"{PaymentPrefix}{checkoutId:N}";

    public static bool IsPurchaseLedgerReference(string? invoice, string? payment) =>
        invoice?.StartsWith(InvoicePrefix, StringComparison.Ordinal) == true
        || payment?.StartsWith(PaymentPrefix, StringComparison.Ordinal) == true;

    public static object TestPayment(CheckoutSession session, ProductPrice price) => new
    {
        eventId = $"evt_test_purchase_{session.Id:N}",
        type = "purchase.completed",
        checkoutSessionId = session.Id.ToString("D"),
        providerCheckoutSessionReference = session.ProviderSessionReference,
        organizationId = session.OrganizationId.ToString("D"),
        providerInvoiceReference = InvoiceReference(session.Id),
        providerPaymentReference = PaymentReference(session.Id),
        currency = price.Currency,
        subtotalMinor = price.AmountMinor,
        taxMinor = 0L,
        discountMinor = 0L,
        totalMinor = price.AmountMinor,
        amountPaidMinor = price.AmountMinor,
    };
}
