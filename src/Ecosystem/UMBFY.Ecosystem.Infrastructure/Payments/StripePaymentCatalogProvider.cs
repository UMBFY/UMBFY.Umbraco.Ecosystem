using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed class StripePaymentCatalogProvider : IPaymentCatalogProvider
{
    private const string StripeApiBase = "https://api.stripe.com/v1/";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly EcosystemCommerceOptions _options;
    private readonly IHttpClientFactory _httpClientFactory;

    public StripePaymentCatalogProvider(
        IOptions<EcosystemCommerceOptions> options,
        IHttpClientFactory httpClientFactory)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    public string ProviderName => "Stripe";

    public PaymentProviderMode Mode =>
        (_options.StripeSecretKey ?? string.Empty).StartsWith("sk_live_", StringComparison.Ordinal)
            ? PaymentProviderMode.Live
            : PaymentProviderMode.Test;

    public async Task<PaymentCatalogConnectionResult> TestConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.StripeSecretKey))
        {
            return new PaymentCatalogConnectionResult
            {
                Result = "Failed",
                Detail = "Configuration invalid",
            };
        }

        try
        {
            using HttpRequestMessage request = CreateRequest(HttpMethod.Get, "balance");
            HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return new PaymentCatalogConnectionResult
                {
                    Result = "Connected",
                    Detail = "Stripe API reachable.",
                };
            }

            (string category, string message) = await MapErrorAsync(response, cancellationToken)
                .ConfigureAwait(false);
            return new PaymentCatalogConnectionResult
            {
                Result = "Failed",
                Detail = category,
            };
        }
        catch (HttpRequestException)
        {
            return new PaymentCatalogConnectionResult
            {
                Result = "Failed",
                Detail = "Provider unavailable",
            };
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new PaymentCatalogConnectionResult
            {
                Result = "Failed",
                Detail = "Provider unavailable",
            };
        }
    }

    public async Task<PaymentCatalogEnsureProductResult> EnsureProductAsync(
        PaymentCatalogEnsureProductRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!string.IsNullOrWhiteSpace(request.ExistingProviderProductReference))
        {
            return new PaymentCatalogEnsureProductResult
            {
                Succeeded = true,
                ProviderProductReference = request.ExistingProviderProductReference,
            };
        }

        if (string.IsNullOrWhiteSpace(_options.StripeSecretKey))
        {
            return FailProduct("Configuration invalid", "Stripe secret key is not configured.");
        }

        var form = new Dictionary<string, string>
        {
            ["name"] = request.Name,
            ["metadata[umbfyProductId]"] = request.ProductId.ToString("D"),
            ["metadata[umbfyProductCode]"] = request.Code,
        };
        if (!string.IsNullOrWhiteSpace(request.Description))
        {
            form["description"] = request.Description;
        }

        try
        {
            using HttpRequestMessage httpRequest = CreateRequest(HttpMethod.Post, "products", form, request.IdempotencyKey);
            HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
            using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
                .ConfigureAwait(false);
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                (string category, string message) = MapErrorBody(response.StatusCode, body);
                return FailProduct(category, message);
            }

            StripeIdResponse? parsed = JsonSerializer.Deserialize<StripeIdResponse>(body, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Id))
            {
                return FailProduct("Provider rejected price", "Stripe returned an invalid product response.");
            }

            return new PaymentCatalogEnsureProductResult
            {
                Succeeded = true,
                ProviderProductReference = parsed.Id,
            };
        }
        catch (HttpRequestException)
        {
            return FailProduct("Provider unavailable", "Unable to reach Stripe.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return FailProduct("Provider unavailable", "Stripe request timed out.");
        }
    }

    public async Task<PaymentCatalogEnsurePriceResult> EnsurePriceAsync(
        PaymentCatalogEnsurePriceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!string.IsNullOrWhiteSpace(request.ExistingProviderPriceReference))
        {
            return new PaymentCatalogEnsurePriceResult
            {
                Succeeded = true,
                ProviderPriceReference = request.ExistingProviderPriceReference,
            };
        }

        if (string.IsNullOrWhiteSpace(_options.StripeSecretKey))
        {
            return FailPrice("Configuration invalid", "Stripe secret key is not configured.");
        }

        string currency = request.Currency.Trim().ToLowerInvariant();
        if (currency.Length != 3)
        {
            return FailPrice("Invalid currency", "Currency must be a 3-letter ISO code.");
        }

        var form = new Dictionary<string, string>
        {
            ["currency"] = currency,
            ["unit_amount"] = request.AmountMinor.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["product"] = request.ProviderProductReference,
            ["metadata[umbfyPriceId]"] = request.PriceId.ToString("D"),
            ["metadata[umbfyProductId]"] = request.ProductId.ToString("D"),
        };

        string? recurring = MapRecurringInterval(request.BillingInterval);
        if (recurring is not null)
        {
            form["recurring[interval]"] = recurring;
        }

        try
        {
            using HttpRequestMessage httpRequest = CreateRequest(HttpMethod.Post, "prices", form, request.IdempotencyKey);
            HttpClient client = _httpClientFactory.CreateClient(nameof(StripePaymentProvider));
            using HttpResponseMessage response = await client.SendAsync(httpRequest, cancellationToken)
                .ConfigureAwait(false);
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                (string category, string message) = MapErrorBody(response.StatusCode, body);
                return FailPrice(category, message);
            }

            StripeIdResponse? parsed = JsonSerializer.Deserialize<StripeIdResponse>(body, JsonOptions);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.Id))
            {
                return FailPrice("Provider rejected price", "Stripe returned an invalid price response.");
            }

            return new PaymentCatalogEnsurePriceResult
            {
                Succeeded = true,
                ProviderPriceReference = parsed.Id,
            };
        }
        catch (HttpRequestException)
        {
            return FailPrice("Provider unavailable", "Unable to reach Stripe.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return FailPrice("Provider unavailable", "Stripe request timed out.");
        }
    }

    private HttpRequestMessage CreateRequest(
        HttpMethod method,
        string relativePath,
        IReadOnlyDictionary<string, string>? form = null,
        string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(method, $"{StripeApiBase}{relativePath}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.StripeSecretKey);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        }

        if (form is not null)
        {
            request.Content = new FormUrlEncodedContent(form);
        }

        return request;
    }

    private static async Task<(string Category, string Message)> MapErrorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return MapErrorBody(response.StatusCode, body);
    }

    private static (string Category, string Message) MapErrorBody(HttpStatusCode statusCode, string body)
    {
        string? stripeCode = null;
        string? stripeType = null;
        string? stripeMessage = null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            if (doc.RootElement.TryGetProperty("error", out JsonElement error))
            {
                if (error.TryGetProperty("code", out JsonElement code))
                {
                    stripeCode = code.GetString();
                }

                if (error.TryGetProperty("type", out JsonElement type))
                {
                    stripeType = type.GetString();
                }

                if (error.TryGetProperty("message", out JsonElement message))
                {
                    stripeMessage = message.GetString();
                }
            }
        }
        catch (JsonException)
        {
            // Ignore parse failures; map from status only.
        }

        if (statusCode == HttpStatusCode.Unauthorized
            || string.Equals(stripeType, "invalid_request_error", StringComparison.OrdinalIgnoreCase)
                && string.Equals(stripeCode, "api_key_expired", StringComparison.OrdinalIgnoreCase))
        {
            return ("Authentication failed", "Stripe authentication failed.");
        }

        if (string.Equals(stripeCode, "parameter_invalid_string_empty", StringComparison.OrdinalIgnoreCase)
            || ContainsCurrencyHint(stripeCode, stripeMessage))
        {
            return ("Invalid currency", "Stripe rejected the currency.");
        }

        if (statusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound or (HttpStatusCode)402)
        {
            return ("Provider rejected price", "Stripe rejected the catalog object.");
        }

        if ((int)statusCode >= 500 || statusCode == HttpStatusCode.RequestTimeout)
        {
            return ("Provider unavailable", "Stripe is temporarily unavailable.");
        }

        return ("Configuration invalid", "Stripe request could not be completed with the current configuration.");
    }

    private static bool ContainsCurrencyHint(string? code, string? message)
    {
        if (string.Equals(code, "currency_unsupported", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(message)
            && message.Contains("currency", StringComparison.OrdinalIgnoreCase);
    }

    private static string? MapRecurringInterval(string billingInterval)
    {
        if (string.Equals(billingInterval, "Monthly", StringComparison.OrdinalIgnoreCase)
            || string.Equals(billingInterval, "Month", StringComparison.OrdinalIgnoreCase))
        {
            return "month";
        }

        if (string.Equals(billingInterval, "Yearly", StringComparison.OrdinalIgnoreCase)
            || string.Equals(billingInterval, "Annual", StringComparison.OrdinalIgnoreCase)
            || string.Equals(billingInterval, "Year", StringComparison.OrdinalIgnoreCase))
        {
            return "year";
        }

        return null;
    }

    private static PaymentCatalogEnsureProductResult FailProduct(string category, string message) => new()
    {
        Succeeded = false,
        ErrorCategory = category,
        SafeErrorMessage = message,
    };

    private static PaymentCatalogEnsurePriceResult FailPrice(string category, string message) => new()
    {
        Succeeded = false,
        ErrorCategory = category,
        SafeErrorMessage = message,
    };

    private sealed class StripeIdResponse
    {
        public string? Id { get; set; }
    }
}
