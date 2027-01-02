using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed partial class StripePaymentProvider
{
    private async Task<ProviderRefundResult> CreateSandboxPurchaseRefundAsync(
        ProviderRefundRequest request, CancellationToken cancellationToken)
    {
        if (!SupportsSandboxPurchases
            || request.PurchaseId is not Guid purchaseId || purchaseId == Guid.Empty
            || !Guid.TryParseExact(request.IdempotencyKey, "N", out Guid refundId) || refundId == Guid.Empty
            || !IsStripeId(request.ProviderPaymentReference, "pi_") || request.AmountMinor <= 0)
        {
            throw new InvalidOperationException("Stripe Sandbox purchase refund is not available.");
        }

        var form = new Dictionary<string, string>
        {
            ["payment_intent"] = request.ProviderPaymentReference,
            ["amount"] = request.AmountMinor.ToString(CultureInfo.InvariantCulture),
            ["reason"] = "requested_by_customer",
            ["metadata[umbfyPurchaseId]"] = purchaseId.ToString("D"),
            ["metadata[umbfyRefundId]"] = refundId.ToString("D"),
        };
        using var message = new HttpRequestMessage(HttpMethod.Post, $"{StripeApiBase}refunds")
        {
            Content = new FormUrlEncodedContent(form),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);
        message.Headers.TryAddWithoutValidation("Idempotency-Key", request.IdempotencyKey);
        using JsonDocument response = await ReadPurchaseResponseAsync(message, cancellationToken).ConfigureAwait(false);
        RefundEvidence evidence = ReadRefundEvidence(response.RootElement);
        if (evidence.PaymentReference != request.ProviderPaymentReference
            || evidence.Amount != request.AmountMinor
            || !string.Equals(evidence.Currency, request.Currency, StringComparison.OrdinalIgnoreCase)
            || evidence.PurchaseId != purchaseId || evidence.ReservationId != refundId)
        {
            throw new InvalidOperationException("Stripe refund does not match its reserved purchase.");
        }

        return new ProviderRefundResult
        {
            ProviderRefundReference = evidence.RefundReference,
            ProviderPaymentReference = evidence.PaymentReference,
            Status = evidence.Status,
            AmountMinor = evidence.Amount,
            Currency = evidence.Currency,
        };
    }

    // Called only after the standard provider signature has been checked. The payment service selects
    // purchase-related candidates using the persisted payment; unrelated subscription events keep their path.
    internal SandboxRefundCandidate? ReadSandboxRefundCandidate(PaymentWebhookRequest request)
    {
        using JsonDocument document = JsonDocument.Parse(request.Body);
        JsonElement envelope = document.RootElement;
        string? type = ReadText(envelope, "type");
        JsonElement data = ReadField(ReadField(envelope, "data"), "object");
        if (type is not ("refund.created" or "refund.updated" or "refund.failed" or "charge.refund.updated")
            || ReadText(data, "object") != "refund")
        {
            return null;
        }

        JsonElement metadata = ReadField(data, "metadata");
        bool marked = ReadField(metadata, "umbfyPurchaseId").ValueKind != JsonValueKind.Undefined
            || ReadField(metadata, "umbfyRefundId").ValueKind != JsonValueKind.Undefined;
        string? header = request.SignatureHeader ?? request.Headers.GetValueOrDefault("Stripe-Signature");
        bool fresh = ReadBool(envelope, "livemode") == false && !string.IsNullOrWhiteSpace(header)
            && ValidateStripeSignature(Encoding.UTF8.GetString(request.Body), header, _options.StripeWebhookSecret, requireFresh: true);
        return new SandboxRefundCandidate(
            ReadText(envelope, "id"), type, ReadText(data, "id"), ReadText(data, "payment_intent"),
            ReadNumber(data, "amount"), ReadText(data, "currency"),
            TryParseGuid(ReadText(metadata, "umbfyPurchaseId")), TryParseGuid(ReadText(metadata, "umbfyRefundId")),
            marked, fresh);
    }

    internal async Task<PaymentWebhookResult> VerifySandboxPurchaseRefundAsync(
        SandboxRefundCandidate candidate, CancellationToken cancellationToken)
    {
        if (!SupportsSandboxPurchases || !candidate.Fresh
            || string.IsNullOrWhiteSpace(candidate.EventId)
            || !IsStripeId(candidate.RefundReference, "re_")
            || !IsStripeId(candidate.PaymentReference, "pi_")
            || candidate.Amount is null || candidate.Amount <= 0 || candidate.Currency is null
            || (candidate.Marked && (candidate.PurchaseId is null || candidate.ReservationId is null)))
        {
            throw new InvalidOperationException("Invalid Stripe Sandbox purchase refund event.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{StripeApiBase}refunds/{candidate.RefundReference}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);
        using JsonDocument response = await ReadPurchaseResponseAsync(request, cancellationToken).ConfigureAwait(false);
        RefundEvidence evidence = ReadRefundEvidence(response.RootElement);
        if (evidence.RefundReference != candidate.RefundReference
            || evidence.PaymentReference != candidate.PaymentReference
            || evidence.Amount != candidate.Amount
            || !string.Equals(evidence.Currency, candidate.Currency, StringComparison.OrdinalIgnoreCase)
            || (candidate.Marked && (evidence.PurchaseId != candidate.PurchaseId
                || evidence.ReservationId != candidate.ReservationId)))
        {
            throw new InvalidOperationException("Stripe refund proof does not match the signed event.");
        }

        return new PaymentWebhookResult
        {
            IsValid = true,
            ProviderEventId = candidate.EventId,
            InternalEventType = PaymentEventType.PurchaseRefundChanged,
            ProviderPurchaseId = evidence.PurchaseId,
            ProviderRefundReservationId = evidence.ReservationId,
            ProviderRefundReference = evidence.RefundReference,
            ProviderRefundStatus = evidence.Status,
            ProviderPaymentReference = evidence.PaymentReference,
            TotalMinor = evidence.Amount,
            Currency = evidence.Currency,
            RawType = candidate.EventType,
        };
    }

    private static RefundEvidence ReadRefundEvidence(JsonElement data)
    {
        string? reference = ReadText(data, "id");
        string? payment = ReadText(data, "payment_intent");
        long? amount = ReadNumber(data, "amount");
        string? currency = ReadText(data, "currency");
        string? status = ReadText(data, "status");
        JsonElement metadata = ReadField(data, "metadata");
        bool marked = ReadField(metadata, "umbfyPurchaseId").ValueKind != JsonValueKind.Undefined
            || ReadField(metadata, "umbfyRefundId").ValueKind != JsonValueKind.Undefined;
        Guid? purchaseId = TryParseGuid(ReadText(metadata, "umbfyPurchaseId"));
        Guid? reservationId = TryParseGuid(ReadText(metadata, "umbfyRefundId"));
        if (ReadText(data, "object") != "refund" || !IsStripeId(reference, "re_") || !IsStripeId(payment, "pi_")
            || amount is null || amount <= 0 || string.IsNullOrWhiteSpace(currency)
            || status is not ("succeeded" or "pending" or "requires_action" or "failed" or "canceled")
            || (marked && (purchaseId is null || reservationId is null)))
        {
            throw new InvalidOperationException("Stripe returned invalid Sandbox refund evidence.");
        }

        return new RefundEvidence(reference!, payment!, amount.Value, currency, status, purchaseId, reservationId);
    }

    internal sealed record SandboxRefundCandidate(
        string? EventId, string EventType, string? RefundReference, string? PaymentReference,
        long? Amount, string? Currency, Guid? PurchaseId, Guid? ReservationId, bool Marked, bool Fresh);

    private sealed record RefundEvidence(string RefundReference, string PaymentReference, long Amount, string Currency,
        string Status, Guid? PurchaseId, Guid? ReservationId);
}
