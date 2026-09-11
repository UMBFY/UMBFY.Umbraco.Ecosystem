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
        if (string.IsNullOrWhiteSpace(_options.StripeSecretKey))
        {
            throw new InvalidOperationException(
                "Stripe checkout is not configured. Set Ecosystem:Commerce:StripeSecretKey.");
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

        return Task.FromResult(new PaymentWebhookResult
        {
            IsValid = true,
            ProviderEventId = envelope.Id,
            InternalEventType = eventType,
            CheckoutSessionId = checkoutSessionId,
            ProviderSubscriptionReference = data?.Subscription ?? data?.Id,
            ProviderCustomerReference = data?.Customer,
            PeriodStart = data?.CurrentPeriodStart is long start
                ? DateTimeOffset.FromUnixTimeSeconds(start)
                : null,
            PeriodEnd = data?.CurrentPeriodEnd is long end
                ? DateTimeOffset.FromUnixTimeSeconds(end)
                : null,
            RawType = envelope.Type,
        });
    }

    public async Task CancelSubscriptionAsync(
        CancelProviderSubscriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(_options.StripeSecretKey))
        {
            throw new InvalidOperationException(
                "Stripe is not configured. Set Ecosystem:Commerce:StripeSecretKey.");
        }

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
            "invoice.paid" => PaymentEventType.PaymentSucceeded,
            "invoice.payment_failed" => PaymentEventType.PaymentFailed,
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

        public string? Customer { get; set; }

        public string? Subscription { get; set; }

        public string? ClientReferenceId { get; set; }

        public long? CurrentPeriodStart { get; set; }

        public long? CurrentPeriodEnd { get; set; }

        public Dictionary<string, string>? Metadata { get; set; }
    }
}
