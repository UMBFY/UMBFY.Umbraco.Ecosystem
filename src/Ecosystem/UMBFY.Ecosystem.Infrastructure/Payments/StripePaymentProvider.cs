using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed partial class StripePaymentProvider : IPaymentProvider
{
    private const string StripeApiBase = "https://api.stripe.com/v1/";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly EcosystemCommerceOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IHostEnvironment? _environment;

    public StripePaymentProvider(
        IOptions<EcosystemCommerceOptions> options,
        IHttpClientFactory httpClientFactory,
        IHostEnvironment? environment = null)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _environment = environment;
    }

    public string ProviderName => "Stripe";

    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CreateCheckoutSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureConfigured();
        if (request.PurchaseId is not null)
        {
            return await CreateSandboxPurchaseCheckoutAsync(request, cancellationToken).ConfigureAwait(false);
        }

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
            ["line_items[0][quantity]"] = "1",
        };

        string? providerPriceReference = GetMetadataOrNull(request, "providerPriceReference")
            ?? GetMetadataOrNull(request, "price");
        if (!string.IsNullOrWhiteSpace(providerPriceReference))
        {
            form["line_items[0][price]"] = providerPriceReference;
        }
        else
        {
            form["line_items[0][price_data][currency]"] = GetMetadata(request, "currency", "gbp");
            form["line_items[0][price_data][unit_amount]"] = GetMetadata(request, "amountMinor", "0");
            form["line_items[0][price_data][recurring][interval]"] = GetMetadata(request, "billingInterval", "month");
            form["line_items[0][price_data][product_data][name]"] = GetMetadata(request, "productName", "UMBFY Product");
        }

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

    public async Task<PaymentWebhookResult> ParseAndValidateWebhookAsync(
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
            return new PaymentWebhookResult { IsValid = false };
        }

        PaymentWebhookResult? purchaseResult = await TryParseSandboxPurchaseEventAsync(
            body, signatureHeader, cancellationToken).ConfigureAwait(false);
        if (purchaseResult is not null)
        {
            return purchaseResult;
        }

        StripeEventEnvelope? envelope = JsonSerializer.Deserialize<StripeEventEnvelope>(body, JsonOptions);
        if (envelope is null || string.IsNullOrWhiteSpace(envelope.Id))
        {
            return new PaymentWebhookResult { IsValid = false };
        }

        PaymentEventType eventType = MapStripeEventType(envelope.Type);
        StripeEventData? data = envelope.Data?.Object;
        Guid? checkoutSessionId = TryParseGuid(data?.ClientReferenceId)
            ?? TryParseGuid(data?.Metadata?.GetValueOrDefault("checkoutSessionId"));
        Guid? organizationId = TryParseGuid(data?.Metadata?.GetValueOrDefault("organizationId"));
        Guid? orgSubscriptionId = TryParseGuid(data?.Metadata?.GetValueOrDefault("subscriptionId"));

        IReadOnlyList<PaymentWebhookLineItem> lines = MapLines(data?.Lines?.Data);

        string? invoiceRef = eventType switch
        {
            PaymentEventType.InvoiceCreated
                or PaymentEventType.InvoiceFinalized
                or PaymentEventType.InvoicePaid
                or PaymentEventType.InvoicePaymentFailed
                or PaymentEventType.InvoiceVoided => data?.Id,
            _ => data?.Invoice,
        };

        string? paymentRef = data?.PaymentIntent ?? data?.Charge;
        string? refundRef = eventType is PaymentEventType.RefundCreated
            or PaymentEventType.RefundSucceeded
            or PaymentEventType.RefundFailed
            ? data?.Id
            : null;
        string? creditNoteRef = eventType == PaymentEventType.CreditNoteCreated ? data?.Id : null;

        long? total = data?.Total ?? data?.AmountDue ?? data?.Amount;
        long? amountPaid = data?.AmountPaid ?? data?.AmountReceived;
        long? subtotal = data?.Subtotal;
        long? tax = data?.Tax;
        long? discount = data?.TotalDiscountAmounts is { Count: > 0 } discounts
            ? discounts.Sum(x => x.Amount)
            : data?.Discount;

        return new PaymentWebhookResult
        {
            IsValid = true,
            ProviderEventId = envelope.Id,
            InternalEventType = eventType,
            CheckoutSessionId = checkoutSessionId,
            OrganizationId = organizationId,
            OrgSubscriptionId = orgSubscriptionId,
            ProviderSubscriptionReference = data?.Subscription
                ?? (eventType is PaymentEventType.SubscriptionCreated
                    or PaymentEventType.SubscriptionUpdated
                    or PaymentEventType.SubscriptionCanceled
                    ? data?.Id
                    : null),
            ProviderCustomerReference = data?.Customer,
            ProviderInvoiceReference = invoiceRef,
            ProviderPaymentReference = paymentRef,
            ProviderRefundReference = refundRef,
            ProviderCreditNoteReference = creditNoteRef,
            InvoiceNumber = data?.Number,
            Currency = data?.Currency?.ToUpperInvariant(),
            SubtotalMinor = subtotal,
            TaxMinor = tax,
            DiscountMinor = discount,
            TotalMinor = total,
            AmountPaidMinor = amountPaid,
            TaxInclusive = data?.TaxInclusive,
            TaxJurisdiction = data?.CustomerTaxIds is { Count: > 0 } taxIds
                ? taxIds[0].Country
                : null,
            HostedInvoiceUrl = data?.HostedInvoiceUrl,
            ReceiptUrl = data?.ReceiptUrl ?? data?.InvoicePdf,
            FailureCategory = data?.LastPaymentError?.Code ?? data?.BillingReason,
            PaymentMethodBrand = data?.PaymentMethodDetails?.Card?.Brand,
            PaymentMethodLast4 = data?.PaymentMethodDetails?.Card?.Last4,
            LineItems = lines,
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
        };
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
        if (string.IsNullOrWhiteSpace(providerInvoiceReference))
        {
            return null;
        }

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
            throw new InvalidOperationException($"Stripe invoice lookup failed: {body}");
        }

        StripeEventData? invoice = JsonSerializer.Deserialize<StripeEventData>(body, JsonOptions);
        return invoice is null ? null : MapProviderInvoice(invoice);
    }

    public async Task<IReadOnlyList<ProviderInvoiceDto>> ListInvoicesAsync(
        string? providerCustomerReference,
        int take,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        take = Math.Clamp(take <= 0 ? 50 : take, 1, 100);
        var query = new StringBuilder($"{StripeApiBase}invoices?limit={take}");
        if (!string.IsNullOrWhiteSpace(providerCustomerReference))
        {
            query.Append("&customer=").Append(Uri.EscapeDataString(providerCustomerReference));
        }

        using HttpRequestMessage httpRequest = new(HttpMethod.Get, query.ToString());
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);

        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Stripe invoice list failed: {body}");
        }

        StripeListResponse? list = JsonSerializer.Deserialize<StripeListResponse>(body, JsonOptions);
        if (list?.Data is null)
        {
            return [];
        }

        return list.Data.Select(MapProviderInvoice).ToList();
    }

    public async Task<ProviderRefundResult> CreateRefundAsync(
        ProviderRefundRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureConfigured();
        if (request.PurchaseId is not null)
        {
            return await CreateSandboxPurchaseRefundAsync(request, cancellationToken).ConfigureAwait(false);
        }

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

        StripeEventData? refund = JsonSerializer.Deserialize<StripeEventData>(body, JsonOptions);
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
        if (string.IsNullOrWhiteSpace(providerCustomerReference))
        {
            throw new ArgumentException("Customer reference is required.", nameof(providerCustomerReference));
        }

        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            throw new ArgumentException("returnUrl is required.", nameof(returnUrl));
        }

        EnsureConfigured();

        using HttpRequestMessage httpRequest = new(HttpMethod.Post, $"{StripeApiBase}billing_portal/sessions")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["customer"] = providerCustomerReference,
                ["return_url"] = returnUrl,
            }),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);

        HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
        using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Stripe payment method session failed: {body}");
        }

        StripeCheckoutSessionResponse? session = JsonSerializer.Deserialize<StripeCheckoutSessionResponse>(
            body,
            JsonOptions);
        if (session is null || string.IsNullOrWhiteSpace(session.Url))
        {
            throw new InvalidOperationException("Stripe returned an invalid billing portal session.");
        }

        return new ProviderPaymentMethodSessionResult
        {
            Url = session.Url,
            ExpiresUtc = session.ExpiresAt is long unix
                ? DateTimeOffset.FromUnixTimeSeconds(unix)
                : DateTimeOffset.UtcNow.AddHours(1),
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

    private static ProviderInvoiceDto MapProviderInvoice(StripeEventData invoice) =>
        new()
        {
            ProviderInvoiceReference = invoice.Id ?? string.Empty,
            InvoiceNumber = invoice.Number,
            Status = invoice.Status ?? "open",
            Currency = invoice.Currency?.ToUpperInvariant() ?? "GBP",
            SubtotalMinor = invoice.Subtotal ?? 0,
            TaxMinor = invoice.Tax ?? 0,
            DiscountMinor = invoice.TotalDiscountAmounts?.Sum(x => x.Amount) ?? invoice.Discount ?? 0,
            TotalMinor = invoice.Total ?? invoice.AmountDue ?? 0,
            AmountPaidMinor = invoice.AmountPaid ?? 0,
            AmountDueMinor = invoice.AmountDue ?? Math.Max(0, (invoice.Total ?? 0) - (invoice.AmountPaid ?? 0)),
            TaxInclusive = invoice.TaxInclusive ?? false,
            HostedInvoiceUrl = invoice.HostedInvoiceUrl,
            ReceiptUrl = invoice.InvoicePdf,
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
            Lines = MapLines(invoice.Lines?.Data),
        };

    private static IReadOnlyList<PaymentWebhookLineItem> MapLines(List<StripeInvoiceLine>? lines)
    {
        if (lines is null || lines.Count == 0)
        {
            return [];
        }

        return lines.Select(line =>
        {
            long taxMinor = line.TaxAmounts?.Sum(t => t.Amount) ?? 0;
            long subtotalMinor = line.AmountExcludingTax ?? Math.Max(0, (line.Amount ?? 0) - taxMinor);
            long totalMinor = line.Amount ?? (subtotalMinor + taxMinor);
            return new PaymentWebhookLineItem
            {
                Description = line.Description ?? "Line",
                Quantity = line.Quantity <= 0 ? 1 : line.Quantity,
                UnitAmountMinor = line.UnitAmount ?? (line.Quantity > 0 ? subtotalMinor / line.Quantity : subtotalMinor),
                SubtotalMinor = subtotalMinor,
                TaxMinor = taxMinor,
                DiscountMinor = 0,
                TotalMinor = totalMinor,
                PeriodStartUtc = line.Period?.Start is long start
                    ? DateTimeOffset.FromUnixTimeSeconds(start)
                    : null,
                PeriodEndUtc = line.Period?.End is long end
                    ? DateTimeOffset.FromUnixTimeSeconds(end)
                    : null,
            };
        }).ToList();
    }

    private static string GetMetadata(CreateCheckoutSessionRequest request, string key, string fallback) =>
        GetMetadataOrNull(request, key) ?? fallback;

    private static string? GetMetadataOrNull(CreateCheckoutSessionRequest request, string key) =>
        request.Metadata.TryGetValue(key, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : null;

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

    private static bool ValidateStripeSignature(
        string payload, string signatureHeader, string secret, bool requireFresh = false)
    {
        string? timestamp = null;
        var signatures = new List<string>();
        foreach (string part in signatureHeader.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] pair = part.Split('=', 2);
            if (pair.Length != 2)
            {
                continue;
            }

            if (pair[0] == "t")
            {
                if (timestamp is not null)
                {
                    return false;
                }

                timestamp = pair[1];
            }
            else if (pair[0] == "v1")
            {
                signatures.Add(pair[1]);
            }
        }

        if (timestamp is null || signatures.Count == 0)
        {
            return false;
        }

        if (requireFresh)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out long signedAt)
                || signedAt < now - 300 || signedAt > now + 300)
            {
                return false;
            }
        }

        byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
        byte[] payloadBytes = Encoding.UTF8.GetBytes($"{timestamp}.{payload}");
        string expectedHex = Convert.ToHexString(HMACSHA256.HashData(keyBytes, payloadBytes));
        return signatures.Any(signature => CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expectedHex),
            Encoding.UTF8.GetBytes(signature.ToUpperInvariant())));
    }

    private sealed class StripeCheckoutSessionResponse
    {
        public string? Id { get; set; }

        public string? Url { get; set; }

        public long? ExpiresAt { get; set; }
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

    private sealed class StripeListResponse
    {
        public List<StripeEventData>? Data { get; set; }
    }

    private sealed class StripeEventData
    {
        public string? Id { get; set; }

        public string? Object { get; set; }

        public string? Status { get; set; }

        public string? Number { get; set; }

        public string? Customer { get; set; }

        public string? Subscription { get; set; }

        public string? Invoice { get; set; }

        public string? Charge { get; set; }

        public string? PaymentIntent { get; set; }

        public string? ClientReferenceId { get; set; }

        public string? Currency { get; set; }

        public string? HostedInvoiceUrl { get; set; }

        public string? InvoicePdf { get; set; }

        public string? ReceiptUrl { get; set; }

        public string? BillingReason { get; set; }

        public long? Amount { get; set; }

        public long? AmountDue { get; set; }

        public long? AmountPaid { get; set; }

        public long? AmountReceived { get; set; }

        public long? Subtotal { get; set; }

        public long? Tax { get; set; }

        public long? Discount { get; set; }

        public long? Total { get; set; }

        public bool? TaxInclusive { get; set; }

        public long? Created { get; set; }

        public long? DueDate { get; set; }

        public long? CurrentPeriodStart { get; set; }

        public long? CurrentPeriodEnd { get; set; }

        public long? PeriodStart { get; set; }

        public long? PeriodEnd { get; set; }

        public Dictionary<string, string>? Metadata { get; set; }

        public StripeLinesWrapper? Lines { get; set; }

        public List<StripeDiscountAmount>? TotalDiscountAmounts { get; set; }

        public List<StripeTaxId>? CustomerTaxIds { get; set; }

        public StripePaymentError? LastPaymentError { get; set; }

        public StripePaymentMethodDetails? PaymentMethodDetails { get; set; }

        public StripeStatusTransitions? StatusTransitions { get; set; }
    }

    private sealed class StripeLinesWrapper
    {
        public List<StripeInvoiceLine>? Data { get; set; }
    }

    private sealed class StripeInvoiceLine
    {
        public string? Description { get; set; }

        public int Quantity { get; set; }

        public long? Amount { get; set; }

        public long? AmountExcludingTax { get; set; }

        public long? UnitAmount { get; set; }

        public List<StripeTaxAmount>? TaxAmounts { get; set; }

        public StripePeriod? Period { get; set; }
    }

    private sealed class StripeTaxAmount
    {
        public long Amount { get; set; }
    }

    private sealed class StripePeriod
    {
        public long? Start { get; set; }

        public long? End { get; set; }
    }

    private sealed class StripeDiscountAmount
    {
        public long Amount { get; set; }
    }

    private sealed class StripeTaxId
    {
        public string? Country { get; set; }
    }

    private sealed class StripePaymentError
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
