using System.Text.Json;
using System.Text.Json.Serialization;
using Club.Common.Config;
using Club.Common.Payments;
using Club.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Club.Common.Payments.Provider.Peach;

public class PeachProvider(IPaymentOptionsAccessor<PeachOptions> optionsAccessor, HttpClient httpClient, IOptions<PaymentConfig> paymentConfig)
    : IPaymentProvider
{
    private const string ProviderNameValue = "peach";
    private readonly HttpClient _httpClient = httpClient;
    private readonly PaymentConfig _paymentConfig = paymentConfig.Value;

    public string ProviderName => ProviderNameValue;

    public bool SupportsRecurring => false;

    public async Task<PaymentResponse> ProcessPaymentAsync(PaymentRequest request, CancellationToken ct)
    {
        try
        {
            var options = await RequireOptionsAsync(ct);
            var shopperResultUrl = _paymentConfig.PublicUrl($"/payment/result/{ProviderName}");

            var payload = new
            {
                authentication = new
                {
                    userId = options.UserId,
                    password = options.Password,
                    entityId = options.EntityId,
                },
                merchantTransactionId = request.TransactionId,
                amount = request.Amount.ToString("F2"),
                currency = request.Currency,
                paymentBrand = "PEACHEFT",
                paymentType = "DB",
                shopperResultUrl,
            };

            var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{options.BaseUrl.TrimEnd('/')}/payments") { Content = JsonContent.Create(payload) };

            var response = await _httpClient.SendAsync(httpRequest, ct);
            var result = await response.Content.ReadFromJsonAsync<PeachCheckoutResponse>(cancellationToken: ct);

            if (result is null || !response.IsSuccessStatusCode)
            {
                return new PaymentResponse
                {
                    Success = false,
                    TransactionId = request.TransactionId,
                    ErrorMessage = result?.Result?.Description ?? "Peach Payments checkout request failed.",
                };
            }

            return new PaymentResponse
            {
                Success = true,
                TransactionId = request.TransactionId,
                ProviderReference = result.Id,
                RedirectUrl = result.Redirect?.Url,
                Status = result.Result?.Code,
            };
        }
        catch (Exception ex)
        {
            return new PaymentResponse
            {
                Success = false,
                TransactionId = request.TransactionId,
                ErrorMessage = $"Peach Payments error: {ex.Message}",
            };
        }
    }

    public async Task<PaymentResult> ProcessResponseAsync(HttpContext context)
    {
        context.Request.EnableBuffering();

        try
        {
            var options = await RequireOptionsAsync(context.RequestAborted);
            var paymentId = await ExtractPaymentIdAsync(context.Request, context.RequestAborted);
            if (string.IsNullOrWhiteSpace(paymentId))
                return FailedResult("Peach callback did not include a payment id.");

            // Both the shopper redirect and provider webhook are treated only as hints. The payment
            // state is always fetched from Peach server-to-server so an unsigned or replayed callback
            // body cannot settle a payment.
            var payload = await QueryPaymentStatusAsync(paymentId, options, context.RequestAborted);
            var isSuccess = IsSuccessResultCode(payload.Result?.Code);
            var errorMessage = isSuccess ? null : payload.Result?.Description;

            if (isSuccess && payload.Amount is null)
                return FailedResult("Peach payment status was missing the payment amount.");

            var transactionId = payload.MerchantTransactionId;
            if (isSuccess && string.IsNullOrWhiteSpace(transactionId))
                return FailedResult("Peach payment status was missing the merchant transaction id.");

            return new PaymentResult
            {
                Success = isSuccess,
                TransactionId = transactionId ?? payload.Id ?? "unknown",
                EventType = payload.PaymentType ?? "webhook",
                Status = payload.Result?.Code,
                Amount = payload.Amount,
                Currency = payload.Currency,
                Metadata = new Dictionary<string, string>
                {
                    ["provider"] = ProviderName,
                    ["paymentId"] = paymentId,
                    ["providerReference"] = payload.Id ?? string.Empty,
                    ["resultDescription"] = payload.Result?.Description ?? string.Empty,
                    ["redirectUrl"] = payload.Redirect?.Url ?? string.Empty,
                    ["paymentBrand"] = payload.PaymentBrand ?? string.Empty,
                    ["error"] = errorMessage ?? string.Empty,
                },
            };
        }
        catch (Exception ex)
        {
            return FailedResult($"Failed to process Peach Payments response: {ex.Message}");
        }
    }

    private static async Task<string?> ExtractPaymentIdAsync(HttpRequest request, CancellationToken ct)
    {
        var queryId = request.Query["id"].ToString();
        if (!string.IsNullOrWhiteSpace(queryId))
            return queryId;

        var resourcePath = request.Query["resourcePath"].ToString();
        if (!string.IsNullOrWhiteSpace(resourcePath))
            return ParsePaymentIdFromResourcePath(resourcePath);

        if (!HttpMethods.IsPost(request.Method))
            return null;

        request.Body.Position = 0;
        try
        {
            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
            request.Body.Position = 0;

            if (
                document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("id", out var idProperty)
                && idProperty.ValueKind == JsonValueKind.String
            )
                return idProperty.GetString();
        }
        catch (JsonException)
        {
            request.Body.Position = 0;
        }

        return null;
    }

    private static string? ParsePaymentIdFromResourcePath(string resourcePath)
    {
        var path = resourcePath.TrimEnd('/');
        var lastSlash = path.LastIndexOf('/');
        if (lastSlash < 0)
            return null;

        var prefix = path[..lastSlash];
        if (prefix is not ("/payments" or "/v1/payments"))
            return null;

        var id = path[(lastSlash + 1)..];
        return string.IsNullOrWhiteSpace(id) || id.Contains('?') ? null : id;
    }

    private async Task<PeachPaymentPayload> QueryPaymentStatusAsync(string paymentId, PeachOptions options, CancellationToken ct)
    {
        var uri = QueryHelpers.AddQueryString(
            $"{options.BaseUrl.TrimEnd('/')}/payments/{Uri.EscapeDataString(paymentId)}",
            new Dictionary<string, string?>
            {
                ["authentication.entityId"] = options.EntityId,
                ["authentication.userId"] = options.UserId,
                ["authentication.password"] = options.Password,
            }
        );

        var response = await _httpClient.GetAsync(uri, ct);
        var payload = await response.Content.ReadFromJsonAsync<PeachPaymentPayload>(cancellationToken: ct);

        if (payload is null || !response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(payload?.Result?.Description ?? "Failed to query Peach payment status from callback.");
        }

        return payload;
    }

    private async Task<PeachOptions> RequireOptionsAsync(CancellationToken ct)
    {
        return await optionsAccessor.GetAsync(ct)
            ?? throw new InvalidOperationException(
                "No enabled Peach provider configuration was found. " + "Seed or configure payment provider settings before processing payments."
            );
    }

    private static PaymentResult FailedResult(string error)
    {
        return new PaymentResult
        {
            Success = false,
            TransactionId = "unknown",
            EventType = "webhook.error",
            Status = "failed",
            Metadata = new Dictionary<string, string> { ["provider"] = ProviderNameValue, ["error"] = error },
        };
    }

    private sealed class PeachCheckoutResponse
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("result")]
        public PeachResultPayload? Result { get; set; }

        [JsonPropertyName("redirect")]
        public PeachRedirectPayload? Redirect { get; set; }
    }

    private sealed class PeachPaymentPayload
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("merchantTransactionId")]
        public string? MerchantTransactionId { get; set; }

        [JsonPropertyName("paymentType")]
        public string? PaymentType { get; set; }

        [JsonPropertyName("paymentBrand")]
        public string? PaymentBrand { get; set; }

        [JsonPropertyName("amount")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public decimal? Amount { get; set; }

        [JsonPropertyName("currency")]
        public string? Currency { get; set; }

        [JsonPropertyName("result")]
        public PeachResultPayload? Result { get; set; }

        [JsonPropertyName("redirect")]
        public PeachRedirectPayload? Redirect { get; set; }
    }

    private sealed class PeachResultPayload
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }

    private sealed class PeachRedirectPayload
    {
        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("method")]
        public string? Method { get; set; }
    }

    private static bool IsSuccessResultCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        return code.StartsWith("000.", StringComparison.Ordinal);
    }
}
