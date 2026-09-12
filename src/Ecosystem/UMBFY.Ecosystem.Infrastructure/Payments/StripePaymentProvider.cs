using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed class StripePaymentProvider : IPaymentProvider
{
    private const string StripeApiBase = "https://api.stripe.com/v1/";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly EcosystemCommerceOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;

    public StripePaymentProvider(
        IOptions<EcosystemCommerceOptions> options,
        IHttpClientFactory httpClientFactory)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    public string ProviderName => "Stripe";

    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CreateCheckoutSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureConfigured();

        var form = new Dictionary<string, string>
        {
            ["mode"] = "subscription",
            ["success_url"] = request.SuccessUrl,
            ["cancel_url"] = request.CancelUrl,
            ["client_reference_id"] = request.CheckoutSessionId.ToString(),
            ["metadata[checkoutSessionId]"] = request.CheckoutSessionId.ToString(),
            ["metadata[organizationId]"] = request.OrganizationId.ToString(),
            ["metadata[productId]"] = request.ProductId.ToString(),
            ["metadata[planId]"] = request.PlanId.ToString(),
            ["metadata[priceId]"] = request.PriceId.ToString(),
            ["line_items[0][price_data][currency]"] = GetMetadata(request, "currency", "gbp"),
            ["line_items[0][price_data][unit_amount]"] = GetMetadata(request, "amountMinor", "0"),
            ["line_items[0][price_data][recurring][interval]"] = GetMetadata(request, "billingInterval", "month"),
            ["line_items[0][price_data][product_data][name]"] = GetMetadata(request, "productName", "UMBFY Product"),
            ["line_items[0][quantity]"] = "1",
        };

        if (!string.IsNullOrWhiteSpace(request.CustomerEmail))
        {
            form["customer_email"] = request.CustomerEmail;
        }

        using HttpRequestMessage httpRequest = new(HttpMethod.Post, $"{StripeApiBase}checkout/sessions")
        {
            Content = new FormUrlEncodedContent(form),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);

        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);
        string responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Stripe checkout session creation failed: {responseBody}");
        }

        StripeCheckoutSessionResponse? session = JsonSerializer.Deserialize<StripeCheckoutSessionResponse>(
            responseBody,
            JsonOptions);
        if (session is null || string.IsNullOrWhiteSpace(session.Id) || string.IsNullOrWhiteSpace(session.Url))
        {
            throw new InvalidOperationException("Stripe returned an invalid checkout session response.");
        }

        return new CheckoutSessionResult
        {
            ProviderSessionReference = session.Id,
            CheckoutUrl = session.Url,
            ExpiresUtc = session.ExpiresAt is long unix
                ? DateTimeOffset.FromUnixTimeSeconds(unix)
                : DateTimeOffset.UtcNow.AddHours(1),
        };
    }

    public Task<PaymentWebhookResult> ParseAndValidateWebhookAsync(
        PaymentWebhookRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string body = Encoding.UTF8.GetString(request.Body);
        string? signatureHeader = request.SignatureHeader
            ?? request.Headers.GetValueOrDefault("Stripe-Signature");

        if (string.IsNullOrWhiteSpace(_options.StripeWebhookSecret)
            || string.IsNullOrWhiteSpace(signatureHeader)
            || !ValidateStripeSignature(body, signatureHeader, _options.StripeWebhookSecret))
        {
            return Task.FromResult(new PaymentWebhookResult { IsValid = false });
        }

        StripeEventEnvelope? envelope = JsonSerializer.Deserialize<StripeEventEnvelope>(body, JsonOptions);
        if (envelope is null || string.IsNullOrWhiteSpace(envelope.Id))
        {
            return Task.FromResult(new PaymentWebhookResult { IsValid = false });
        }

        PaymentEventType eventType = MapStripeEventType(envelope.Type);
        StripeEventData? data = envelope.Data?.Object;
        Guid? checkoutSessionId = TryParseGuid(data?.ClientReferenceId)
            ?? TryParseGuid(data?.Metadata?.GetValueOrDefault("checkoutSessionId"));
        Guid? organizationId = TryParseGuid(data?.Metadata?.GetValueOrDefault("organizationId"));
        Guid? orgSubscriptionId = TryParseGuid(data?.Metadata?.GetValueOrDefault("subscriptionId"));

        string? invoiceRef = data?.ObjectType == "invoice" ? data.Id : data?.Invoice;
        string? paymentRef = data?.ObjectType == "payment_intent" || data?.ObjectType == "charge"
            ? data.Id
            : data?.PaymentIntent ?? data?.Charge;
        string? refundRef = data?.ObjectType == "refund" ? data.Id : data?.Refund;
        string? creditNoteRef = data?.ObjectType == "credit_note" ? data.Id : null;

        return Task.FromResult(new PaymentWebhookResult
        {
            IsValid = true,
            ProviderEventId = envelope.Id,
            InternalEventType = eventType,
            CheckoutSessionId = checkoutSessionId,
            OrganizationId = organizationId,
            OrgSubscriptionId = orgSubscriptionId,
            ProviderSubscriptionReference = data?.Subscription ?? (data?.ObjectType == "subscription" ? data.Id : null),
            ProviderCustomerReference = data?.Customer,
            ProviderInvoiceReference = invoiceRef,
            ProviderPaymentReference = paymentRef,
            ProviderRefundReference = refundRef,
            ProviderCreditNoteReference = creditNoteRef,
            InvoiceNumber = data?.Number,
            Currency = data?.Currency?.ToUpperInvariant(),
            SubtotalMinor = data?.Subtotal,
            TaxMinor = data?.Tax,
            DiscountMinor = data?.TotalDiscountAmounts?.Sum(x => x.Amount) ?? data?.Discount,
            TotalMinor = data?.Total ?? data?.Amount,
            AmountPaidMinor = data?.AmountPaid ?? data?.AmountReceived,
            TaxInclusive = data?.TaxInclusive,
            TaxJurisdiction = data?.AccountCountry,
            HostedInvoiceUrl = data?.HostedInvoiceUrl,
            ReceiptUrl = data?.ReceiptUrl,
            FailureCategory = data?.LastPaymentError?.Code ?? data?.BillingReason,
            PaymentMethodBrand = data?.PaymentMethodDetails?.Card?.Brand,
            PaymentMethodLast4 = data?.PaymentMethodDetails?.Card?.Last4,
            PeriodStart = data?.CurrentPeriodStart is long start
                ? DateTimeOffset.FromUnixTimeSeconds(start)
                : data?.PeriodStart is long invoiceStart
                    ? DateTimeOffset.FromUnixTimeSeconds(invoiceStart)
                    : null,
            PeriodEnd = data?.CurrentPeriodEnd is long end
                ? DateTimeOffset.FromUnixTimeSeconds(end)
                : data?.PeriodEnd is long invoiceEnd
                    ? DateTimeOffset.FromUnixTimeSeconds(invoiceEnd)
                    : null,
            RawType = envelope.Type,
        });
    }

    public async Task CancelSubscriptionAsync(
        CancelProviderSubscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureConfigured();

        HttpMethod method = request.CancelAtPeriodEnd ? HttpMethod.Post : HttpMethod.Delete;
        string path = $"subscriptions/{request.ProviderSubscriptionReference}";

        using HttpRequestMessage httpRequest = new(method, $"{StripeApiBase}{path}");
        if (request.CancelAtPeriodEnd)
        {
            httpRequest.Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["cancel_at_period_end"] = "true",
            });
        }
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);

        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            throw new InvalidOperationException($"Stripe subscription cancel failed: {responseBody}");
        }
    }

    public async Task<ProviderInvoiceDto?> GetInvoiceAsync(
        string providerInvoiceReference,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerInvoiceReference);
        EnsureConfigured();

        using HttpRequestMessage httpRequest = new(
            HttpMethod.Get,
            $"{StripeApiBase}invoices/{Uri.EscapeDataString(providerInvoiceReference)}");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);

        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Stripe get invoice failed: {body}");
        }

        StripeEventData? invoice = JsonSerializer.Deserialize<StripeEventData>(body, JsonOptions);
        return invoice is null ? null : MapInvoice(invoice);
    }

    public async Task<IReadOnlyList<ProviderInvoiceDto>> ListInvoicesAsync(
        string? providerCustomerReference,
        int take,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        take = Math.Clamp(take <= 0 ? 20 : take, 1, 100);

        string url = $"{StripeApiBase}invoices?limit={take}";
        if (!string.IsNullOrWhiteSpace(providerCustomerReference))
        {
            url += $"&customer={Uri.EscapeDataString(providerCustomerReference)}";
        }

        using HttpRequestMessage httpRequest = new(HttpMethod.Get, url);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);

        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Stripe list invoices failed: {body}");
        }

        StripeInvoiceListResponse? list = JsonSerializer.Deserialize<StripeInvoiceListResponse>(body, JsonOptions);
        return list?.Data?.Select(MapInvoice).ToList() ?? [];
    }

    public async Task<ProviderRefundResult> CreateRefundAsync(
        ProviderRefundRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureConfigured();

        var form = new Dictionary<string, string>
        {
            ["payment_intent"] = request.ProviderPaymentReference,
            ["amount"] = request.AmountMinor.ToString(),
        };
        if (!string.IsNullOrWhiteSpace(request.Reason))
        {
            form["reason"] = "requested_by_customer";
            form["metadata[reason]"] = request.Reason;
        }

        using HttpRequestMessage httpRequest = new(HttpMethod.Post, $"{StripeApiBase}refunds")
        {
            Content = new FormUrlEncodedContent(form),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            httpRequest.Headers.TryAddWithoutValidation("Idempotency-Key", request.IdempotencyKey);
        }

        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Stripe refund failed: {body}");
        }

        StripeRefundResponse? refund = JsonSerializer.Deserialize<StripeRefundResponse>(body, JsonOptions);
        if (refund is null || string.IsNullOrWhiteSpace(refund.Id))
        {
            throw new InvalidOperationException("Stripe returned an invalid refund response.");
        }

        return new ProviderRefundResult
        {
            ProviderRefundReference = refund.Id,
            Status = refund.Status ?? "pending",
            AmountMinor = refund.Amount ?? request.AmountMinor,
            Currency = (refund.Currency ?? request.Currency).ToUpperInvariant(),
        };
    }

    public async Task<ProviderPaymentMethodSessionResult> CreatePaymentMethodUpdateSessionAsync(
        string providerCustomerReference,
        string returnUrl,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(providerCustomerReference);
        ArgumentException.ThrowIfNullOrWhiteSpace(returnUrl);
        EnsureConfigured();

        var form = new Dictionary<string, string>
        {
            ["customer"] = providerCustomerReference,
            ["return_url"] = returnUrl,
        };

        using HttpRequestMessage httpRequest = new(HttpMethod.Post, $"{StripeApiBase}billing_portal/sessions")
        {
            Content = new FormUrlEncodedContent(form),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);

        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Stripe billing portal session failed: {body}");
        }

        StripePortalSessionResponse? session = JsonSerializer.Deserialize<StripePortalSessionResponse>(body, JsonOptions);
        if (session is null || string.IsNullOrWhiteSpace(session.Url))
        {
            throw new InvalidOperationException("Stripe returned an invalid portal session response.");
        }

        return new ProviderPaymentMethodSessionResult
        {
            Url = session.Url,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1),
        };
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.StripeSecretKey))
        {
            throw new InvalidOperationException(
                "Stripe is not configured. Set Ecosystem:Commerce:StripeSecretKey.");
        }
    }

    private static ProviderInvoiceDto MapInvoice(StripeEventData invoice) =>
        new()
        {
            ProviderInvoiceReference = invoice.Id ?? string.Empty,
            InvoiceNumber = invoice.Number,
            Status = invoice.Status ?? "open",
            Currency = invoice.Currency?.ToUpperInvariant() ?? "GBP",
            SubtotalMinor = invoice.Subtotal ?? 0,
            TaxMinor = invoice.Tax ?? 0,
            DiscountMinor = invoice.TotalDiscountAmounts?.Sum(x => x.Amount) ?? invoice.Discount ?? 0,
            TotalMinor = invoice.Total ?? 0,
            AmountPaidMinor = invoice.AmountPaid ?? 0,
            AmountDueMinor = invoice.AmountDue ?? Math.Max(0, (invoice.Total ?? 0) - (invoice.AmountPaid ?? 0)),
            TaxInclusive = invoice.TaxInclusive ?? false,
            TaxJurisdiction = invoice.AccountCountry,
            HostedInvoiceUrl = invoice.HostedInvoiceUrl,
            ReceiptUrl = invoice.ReceiptUrl,
            ProviderSubscriptionReference = invoice.Subscription,
            ProviderCustomerReference = invoice.Customer,
            ProviderPaymentReference = invoice.PaymentIntent ?? invoice.Charge,
            IssuedUtc = invoice.Created is long created
                ? DateTimeOffset.FromUnixTimeSeconds(created)
                : null,
            DueUtc = invoice.DueDate is long due
                ? DateTimeOffset.FromUnixTimeSeconds(due)
                : null,
            PaidUtc = invoice.StatusTransitions?.PaidAt is long paid
                ? DateTimeOffset.FromUnixTimeSeconds(paid)
                : null,
        };

    private static string GetMetadata(CreateCheckoutSessionRequest request, string key, string fallback) =>
        request.Metadata.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : fallback;

    private static Guid? TryParseGuid(string? value) =>
        Guid.TryParse(value, out Guid id) ? id : null;

    private static PaymentEventType MapStripeEventType(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "checkout.session.completed" => PaymentEventType.CheckoutCompleted,
            "customer.subscription.created" => PaymentEventType.SubscriptionCreated,
            "customer.subscription.updated" => PaymentEventType.SubscriptionUpdated,
            "customer.subscription.deleted" => PaymentEventType.SubscriptionCanceled,
            "invoice.created" => PaymentEventType.InvoiceCreated,
            "invoice.finalized" => PaymentEventType.InvoiceFinalized,
            "invoice.paid" => PaymentEventType.InvoicePaid,
            "invoice.payment_failed" => PaymentEventType.InvoicePaymentFailed,
            "invoice.voided" => PaymentEventType.InvoiceVoided,
            "charge.succeeded" or "payment_intent.succeeded" => PaymentEventType.PaymentSucceeded,
            "charge.failed" or "payment_intent.payment_failed" => PaymentEventType.PaymentFailed,
            "charge.refunded" or "refund.created" => PaymentEventType.RefundCreated,
            "refund.updated" => PaymentEventType.RefundSucceeded,
            "refund.failed" => PaymentEventType.RefundFailed,
            "credit_note.created" => PaymentEventType.CreditNoteCreated,
            _ => PaymentEventType.SubscriptionUpdated,
        };

    private static bool ValidateStripeSignature(string payload, string signatureHeader, string secret)
    {
        Dictionary<string, string> parts = signatureHeader
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Split('=', 2))
            .Where(pair => pair.Length == 2)
            .ToDictionary(pair => pair[0], pair => pair[1], StringComparer.Ordinal);

        if (!parts.TryGetValue("t", out string? timestamp) || !parts.TryGetValue("v1", out string? signature))
        {
            return false;
        }

        string signedPayload = $"{timestamp}.{payload}";
        byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(signedPayload);
        byte[] expected = HMACSHA256.HashData(keyBytes, payloadBytes);
        string expectedHex = Convert.ToHexString(expected).ToLowerInvariant();

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expectedHex),
            Encoding.UTF8.GetBytes(signature.ToLowerInvariant()));
    }

    private sealed class StripeCheckoutSessionResponse
    {
        public string? Id { get; set; }

        public string? Url { get; set; }

        public long? ExpiresAt { get; set; }
    }

    private sealed class StripePortalSessionResponse
    {
        public string? Url { get; set; }
    }

    private sealed class StripeRefundResponse
    {
        public string? Id { get; set; }

        public string? Status { get; set; }

        public long? Amount { get; set; }

        public string? Currency { get; set; }
    }

    private sealed class StripeInvoiceListResponse
    {
        public List<StripeEventData>? Data { get; set; }
    }

    private sealed class StripeEventEnvelope
    {
        public string? Id { get; set; }

        public string? Type { get; set; }

        public StripeEventDataWrapper? Data { get; set; }
    }

    private sealed class StripeEventDataWrapper
    {
        public StripeEventData? Object { get; set; }
    }

    private sealed class StripeEventData
    {
        public string? Id { get; set; }

        public string? Object { get; set; }

        public string? ObjectType => Object;

        public string? Customer { get; set; }

        public string? Subscription { get; set; }

        public string? Invoice { get; set; }

        public string? PaymentIntent { get; set; }

        public string? Charge { get; set; }

        public string? Refund { get; set; }

        public string? ClientReferenceId { get; set; }

        public string? Number { get; set; }

        public string? Currency { get; set; }

        public string? Status { get; set; }

        public long? Subtotal { get; set; }

        public long? Tax { get; set; }

        public long? Discount { get; set; }

        public long? Total { get; set; }

        public long? Amount { get; set; }

        public long? AmountPaid { get; set; }

        public long? AmountDue { get; set; }

        public long? AmountReceived { get; set; }

        public bool? TaxInclusive { get; set; }

        public string? AccountCountry { get; set; }

        public string? HostedInvoiceUrl { get; set; }

        public string? ReceiptUrl { get; set; }

        public string? BillingReason { get; set; }

        public long? CurrentPeriodStart { get; set; }

        public long? CurrentPeriodEnd { get; set; }

        public long? PeriodStart { get; set; }

        public long? PeriodEnd { get; set; }

        public long? Created { get; set; }

        public long? DueDate { get; set; }

        public Dictionary<string, string>? Metadata { get; set; }

        public List<StripeDiscountAmount>? TotalDiscountAmounts { get; set; }

        public StripeLastPaymentError? LastPaymentError { get; set; }

        public StripePaymentMethodDetails? PaymentMethodDetails { get; set; }

        public StripeStatusTransitions? StatusTransitions { get; set; }
    }

    private sealed class StripeDiscountAmount
    {
        public long Amount { get; set; }
    }

    private sealed class StripeLastPaymentError
    {
        public string? Code { get; set; }
    }

    private sealed class StripePaymentMethodDetails
    {
        public StripeCardDetails? Card { get; set; }
    }

    private sealed class StripeCardDetails
    {
        public string? Brand { get; set; }

        public string? Last4 { get; set; }
    }

    private sealed class StripeStatusTransitions
    {
        public long? PaidAt { get; set; }
    }
}
