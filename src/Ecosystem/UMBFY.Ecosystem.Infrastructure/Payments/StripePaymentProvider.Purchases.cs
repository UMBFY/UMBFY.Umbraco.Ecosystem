using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed partial class StripePaymentProvider
{
    // Deliberately not a live-payment feature flag. Live checkout requires a reviewed later release.
    public bool SupportsSandboxPurchases =>
        (_environment?.IsDevelopment() == true || _environment?.IsStaging() == true)
        && string.Equals(_options.Provider, "Stripe", StringComparison.OrdinalIgnoreCase)
        && (_options.StripeSecretKey ?? string.Empty).StartsWith("sk_test_", StringComparison.Ordinal)
        && !string.IsNullOrWhiteSpace(_options.StripeWebhookSecret);

    private async Task<CheckoutSessionResult> CreateSandboxPurchaseCheckoutAsync(
        CreateCheckoutSessionRequest request,
        CancellationToken cancellationToken)
    {
        string? price = GetMetadataOrNull(request, "providerPriceReference");
        string? currency = GetMetadataOrNull(request, "currency");
        if (!SupportsSandboxPurchases
            || request.PurchaseId is not Guid purchaseId || purchaseId == Guid.Empty
            || !IsStripeId(price, "price_")
            || currency is null
            || !long.TryParse(GetMetadataOrNull(request, "amountMinor"), NumberStyles.None,
                CultureInfo.InvariantCulture, out long amount) || amount <= 0)
        {
            throw new InvalidOperationException("Stripe one-time purchase is not available in this configuration.");
        }

        var form = new Dictionary<string, string>
        {
            ["mode"] = "payment",
            ["success_url"] = request.SuccessUrl,
            ["cancel_url"] = request.CancelUrl,
            ["client_reference_id"] = request.CheckoutSessionId.ToString("D"),
            ["expires_at"] = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            ["line_items[0][price]"] = price!,
            ["line_items[0][quantity]"] = "1",
            ["payment_method_types[0]"] = "card",
            ["allow_promotion_codes"] = "false",
            ["automatic_tax[enabled]"] = "false",
            ["adaptive_pricing[enabled]"] = "false",
            ["invoice_creation[enabled]"] = "false",
        };
        var identity = new PurchaseIdentity(
            request.CheckoutSessionId, purchaseId, request.OrganizationId, request.ProductId,
            request.PlanId, request.PriceId);
        foreach (var entry in identity.Metadata())
        {
            form[$"metadata[{entry.Key}]"] = entry.Value;
            // Related payment-intent/charge events must never fall through to subscription handling.
            form[$"payment_intent_data[metadata][{entry.Key}]"] = entry.Value;
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, $"{StripeApiBase}checkout/sessions")
        {
            Content = new FormUrlEncodedContent(form),
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);
        message.Headers.TryAddWithoutValidation("Idempotency-Key", $"purchase-checkout-{request.CheckoutSessionId:N}");
        using JsonDocument response = await ReadPurchaseResponseAsync(message, cancellationToken).ConfigureAwait(false);
        JsonElement session = response.RootElement;
        string? id = ReadText(session, "id");
        string? url = ReadText(session, "url");
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long? expiry = ReadNumber(session, "expires_at");
        if (!IsStripeId(id, "cs_test_")
            || ReadBool(session, "livemode") != false
            || ReadText(session, "object") != "checkout.session"
            || ReadText(session, "mode") != "payment"
            || ReadText(session, "status") != "open"
            || !identity.Matches(session)
            || ReadNumber(session, "amount_subtotal") != amount
            || ReadNumber(session, "amount_total") != amount
            || !string.Equals(ReadText(session, "currency"), currency, StringComparison.OrdinalIgnoreCase)
            || expiry is null || expiry <= now || expiry > now + 86400
            || !Uri.TryCreate(url, UriKind.Absolute, out Uri? checkoutUri)
            || checkoutUri.Scheme != Uri.UriSchemeHttps
            || !string.Equals(checkoutUri.Host, "checkout.stripe.com", StringComparison.OrdinalIgnoreCase)
            || !checkoutUri.IsDefaultPort || !string.IsNullOrEmpty(checkoutUri.UserInfo))
        {
            throw new InvalidOperationException("Stripe returned an unexpected Sandbox checkout session.");
        }

        return new CheckoutSessionResult
        {
            ProviderSessionReference = id!,
            CheckoutUrl = url!,
            ExpiresUtc = DateTimeOffset.FromUnixTimeSeconds(expiry.Value),
        };
    }

    private async Task<PaymentWebhookResult?> TryParseSandboxPurchaseEventAsync(
        string body, string signatureHeader, CancellationToken cancellationToken)
    {
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement envelope = document.RootElement;
        JsonElement data = ReadField(ReadField(envelope, "data"), "object");
        string? eventType = ReadText(envelope, "type");
        string? eventId = ReadText(envelope, "id");
        bool marked = ReadField(ReadField(data, "metadata"), "umbfyPurchaseId").ValueKind != JsonValueKind.Undefined;
        bool oneTimeSession = ReadText(data, "object") == "checkout.session" && ReadText(data, "mode") == "payment";
        if (!marked && !oneTimeSession)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(eventId))
        {
            return new PaymentWebhookResult { IsValid = false };
        }

        PaymentWebhookResult ignored = new()
        {
            IsValid = true,
            ProviderEventId = eventId,
            InternalEventType = PaymentEventType.Ignored,
            RawType = eventType,
        };

        // Unrelated one-time checkout, PaymentIntent, charge, failure or expiry notifications never grant access.
        if (!marked || eventType is not ("checkout.session.completed" or "checkout.session.async_payment_succeeded"))
        {
            return ignored;
        }

        if (!SupportsSandboxPurchases
            || !ValidateStripeSignature(body, signatureHeader, _options.StripeWebhookSecret, requireFresh: true)
            || ReadBool(envelope, "livemode") != false
            || ReadBool(data, "livemode") != false
            || ReadText(data, "object") != "checkout.session"
            || ReadText(data, "mode") != "payment"
            || !PurchaseIdentity.TryRead(data, out PurchaseIdentity identity))
        {
            return new PaymentWebhookResult { IsValid = false };
        }

        if (ReadText(data, "payment_status") == "unpaid")
        {
            return ignored;
        }

        string? sessionId = ReadText(data, "id");
        string? intentId = ReadText(data, "payment_intent");
        string? currency = ReadText(data, "currency");
        long? amount = ReadNumber(data, "amount_total");
        if (ReadText(data, "payment_status") != "paid" || ReadText(data, "status") != "complete"
            || !IsStripeId(sessionId, "cs_test_") || !IsStripeId(intentId, "pi_")
            || amount is null || amount <= 0 || currency is null)
        {
            return new PaymentWebhookResult { IsValid = false };
        }

        // Fetch current provider state before the DB transaction. A signed event alone is not payment proof.
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{StripeApiBase}checkout/sessions/{sessionId}?expand%5B%5D=line_items&expand%5B%5D=payment_intent.latest_charge");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);
        using JsonDocument response = await ReadPurchaseResponseAsync(request, cancellationToken).ConfigureAwait(false);
        JsonElement session = response.RootElement;
        JsonElement intent = ReadField(session, "payment_intent");
        JsonElement charge = ReadField(intent, "latest_charge");
        JsonElement details = ReadField(session, "total_details");
        JsonElement list = ReadField(session, "line_items");
        JsonElement lines = ReadField(list, "data");
        if (ReadText(session, "id") != sessionId || ReadBool(session, "livemode") != false
            || ReadText(session, "object") != "checkout.session"
            || ReadText(session, "mode") != "payment" || ReadText(session, "status") != "complete"
            || ReadText(session, "payment_status") != "paid" || !identity.Matches(session)
            || ReadNumber(session, "amount_subtotal") != amount || ReadNumber(session, "amount_total") != amount
            || !string.Equals(ReadText(session, "currency"), currency, StringComparison.OrdinalIgnoreCase)
            || ReadNumber(details, "amount_tax") != 0 || ReadNumber(details, "amount_discount") != 0
            || ReadNumber(details, "amount_shipping") != 0
            || ReadText(intent, "id") != intentId || ReadBool(intent, "livemode") != false
            || ReadText(intent, "status") != "succeeded" || ReadNumber(intent, "amount_received") != amount
            || !string.Equals(ReadText(intent, "currency"), currency, StringComparison.OrdinalIgnoreCase)
            || ReadBool(charge, "livemode") != false
            || ReadBool(charge, "paid") != true || ReadBool(charge, "captured") != true
            || ReadBool(charge, "refunded") != false || ReadBool(charge, "disputed") != false
            || ReadNumber(charge, "amount_refunded") != 0 || ReadNumber(charge, "amount") != amount
            || !string.Equals(ReadText(charge, "currency"), currency, StringComparison.OrdinalIgnoreCase)
            || ReadBool(list, "has_more") != false || lines.ValueKind != JsonValueKind.Array || lines.GetArrayLength() != 1)
        {
            return new PaymentWebhookResult { IsValid = false };
        }

        JsonElement line = lines[0];
        JsonElement price = ReadField(line, "price");
        string? providerPrice = ReadText(price, "id");
        if (!IsStripeId(providerPrice, "price_") || ReadText(price, "type") != "one_time"
            || ReadNumber(line, "quantity") != 1 || ReadNumber(price, "unit_amount") != amount
            || ReadNumber(line, "amount_subtotal") != amount || ReadNumber(line, "amount_total") != amount
            || !string.Equals(ReadText(price, "currency"), currency, StringComparison.OrdinalIgnoreCase))
        {
            return new PaymentWebhookResult { IsValid = false };
        }

        return new PaymentWebhookResult
        {
            IsValid = true,
            ProviderEventId = eventId,
            InternalEventType = PaymentEventType.PurchaseCompleted,
            CheckoutSessionId = identity.CheckoutId,
            ProviderCheckoutSessionReference = sessionId,
            ProviderPurchaseId = identity.PurchaseId,
            OrganizationId = identity.OrganizationId,
            ProviderProductId = identity.ProductId,
            ProviderPlanId = identity.PlanId,
            ProviderPriceId = identity.PriceId,
            ProviderPriceReference = providerPrice,
            ProviderPaymentReference = intentId,
            Currency = currency,
            SubtotalMinor = amount,
            TotalMinor = amount,
            AmountPaidMinor = amount,
            TaxMinor = 0,
            DiscountMinor = 0,
            RawType = eventType,
        };
    }

    private async Task<JsonDocument> ReadPurchaseResponseAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            // Do not expose raw provider responses, which may contain customer/payment data.
            throw new InvalidOperationException("Stripe Sandbox checkout could not be verified.");
        }

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
    }

    private static JsonElement ReadField(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement field)
            ? field : default;

    private static string? ReadText(JsonElement element, string name) =>
        ReadField(element, name) is { ValueKind: JsonValueKind.String } field ? field.GetString() : null;

    private static long? ReadNumber(JsonElement element, string name) =>
        ReadField(element, name) is { ValueKind: JsonValueKind.Number } field && field.TryGetInt64(out long number)
            ? number : null;

    private static bool? ReadBool(JsonElement element, string name) => ReadField(element, name).ValueKind switch
    {
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };

    private static bool IsStripeId(string? value, string prefix) =>
        value is not null && value.Length > prefix.Length && value.Length <= 255
        && value.StartsWith(prefix, StringComparison.Ordinal)
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    private readonly record struct PurchaseIdentity(
        Guid CheckoutId, Guid PurchaseId, Guid OrganizationId, Guid ProductId, Guid PlanId, Guid PriceId)
    {
        public Dictionary<string, string> Metadata() => new()
        {
            ["checkoutSessionId"] = CheckoutId.ToString("D"),
            ["umbfyPurchaseId"] = PurchaseId.ToString("D"),
            ["organizationId"] = OrganizationId.ToString("D"),
            ["productId"] = ProductId.ToString("D"),
            ["planId"] = PlanId.ToString("D"),
            ["priceId"] = PriceId.ToString("D"),
        };

        public bool Matches(JsonElement session) =>
            TryRead(session, out PurchaseIdentity identity) && identity == this;

        public static bool TryRead(JsonElement session, out PurchaseIdentity identity)
        {
            identity = default;
            JsonElement metadata = ReadField(session, "metadata");
            if (!TryId(ReadText(session, "client_reference_id"), out Guid checkout)
                || !TryId(ReadText(metadata, "checkoutSessionId"), out Guid metadataCheckout)
                || checkout != metadataCheckout
                || !TryId(ReadText(metadata, "umbfyPurchaseId"), out Guid purchase)
                || !TryId(ReadText(metadata, "organizationId"), out Guid organization)
                || !TryId(ReadText(metadata, "productId"), out Guid product)
                || !TryId(ReadText(metadata, "planId"), out Guid plan)
                || !TryId(ReadText(metadata, "priceId"), out Guid price))
            {
                return false;
            }

            identity = new PurchaseIdentity(checkout, purchase, organization, product, plan, price);
            return true;
        }

        private static bool TryId(string? value, out Guid id) =>
            Guid.TryParseExact(value, "D", out id) && id != Guid.Empty;
    }
}
