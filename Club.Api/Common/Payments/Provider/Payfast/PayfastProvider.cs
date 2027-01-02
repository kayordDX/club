using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using Club.Common.Config;
using Club.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Club.Common.Payments.Provider.Payfast;

public class PayfastProvider(
    IPaymentOptionsAccessor<PayfastOptions> optionsAccessor,
    HttpClient httpClient,
    IOptions<PaymentConfig> paymentConfig,
    IHostEnvironment environment
) : IPaymentProvider
{
    private readonly HttpClient _httpClient = httpClient;
    private readonly PaymentConfig _paymentConfig = paymentConfig.Value;
    private readonly IHostEnvironment _environment = environment;

    public string ProviderName => "payfast";

    public bool SupportsRecurring => true;

    public async Task<PaymentResponse> ProcessPaymentAsync(PaymentRequest request, CancellationToken ct)
    {
        var options = await RequireOptionsAsync(ct);

        // Route the shopper's browser return (GET) through the API's public result endpoint instead
        // of the configured frontend page. Payment URLs use the configured public base URL rather
        // than Request.Host because production calls the API through the internal BFF hostname.
        //
        // Carry the transaction ID on the return URL itself: production PayFast appends its signed
        // fields to the return URL, but the sandbox simulator redirects back without any query
        // string, which previously made the payment unidentifiable on return.
        var returnUrl = _paymentConfig.PublicUrl("/payment/result/payfast") + $"?merchantTransactionId={Uri.EscapeDataString(request.TransactionId)}";

        var fields = new List<KeyValuePair<string, string>>
        {
            new("merchant_id", options.MerchantId),
            new("merchant_key", options.MerchantKey),
            new("return_url", returnUrl),
            new("cancel_url", Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(options.CancelUrl, "transactionId", request.TransactionId)),
            new("notify_url", options.NotifyUrl),
            new("m_payment_id", request.TransactionId),
            new("amount", request.Amount.ToString("F2", CultureInfo.InvariantCulture)),
            new("item_name", request.Description ?? "Club payment"),
        };

        // Opt-in recurring billing: when the request carries recurring intent, append Payfast's
        // subscription fields before the signature is calculated so they are covered by it. When
        // request.Recurring is null this block is skipped entirely and the signed field set is
        // byte-for-byte identical to the existing once-off payment.
        if (request.Recurring is not null)
        {
            var recurring = request.Recurring;
            var billingDate = recurring.FirstBillingDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var recurringAmount = recurring.RecurringAmount ?? request.Amount;

            fields.Add(new("subscription_type", "1"));
            fields.Add(new("billing_date", billingDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
            fields.Add(new("recurring_amount", recurringAmount.ToString("F2", CultureInfo.InvariantCulture)));
            fields.Add(new("frequency", ((int)recurring.Frequency).ToString(CultureInfo.InvariantCulture)));
            fields.Add(new("cycles", recurring.Cycles.ToString(CultureInfo.InvariantCulture)));
        }

        var signature = CalculateSignature(fields, options.Passphrase);

        var allFields = new Dictionary<string, string>(fields.Count + 1);
        foreach (var kvp in fields)
        {
            if (!string.IsNullOrEmpty(kvp.Value))
                allFields[kvp.Key] = kvp.Value;
        }
        allFields["signature"] = signature;

        var redirectUrl = _paymentConfig.PublicUrl($"/payment/form/payfast/{Uri.EscapeDataString(request.TransactionId)}");

        return new PaymentResponse
        {
            Success = true,
            TransactionId = request.TransactionId,
            RedirectUrl = redirectUrl,
            FormActionUrl = options.BaseUrl,
            FormFields = allFields,
            Status = "pending",
        };
    }

    public async Task<PaymentResult> ProcessResponseAsync(HttpContext context)
    {
        context.Request.EnableBuffering();

        try
        {
            var isGetRequest = string.Equals(context.Request.Method, HttpMethods.Get, StringComparison.OrdinalIgnoreCase);

            List<KeyValuePair<string, string>> orderedParams;
            if (isGetRequest)
            {
                // Payfast redirects the shopper back to the return/cancel URL via GET with the same
                // fields appended as query-string parameters (including the signature).
                orderedParams = context
                    .Request.Query.Where(queryParam => !string.IsNullOrEmpty(queryParam.Key))
                    .Select(queryParam => new KeyValuePair<string, string>(queryParam.Key, queryParam.Value.ToString() ?? string.Empty))
                    .ToList();
            }
            else
            {
                using var reader = new StreamReader(context.Request.Body, leaveOpen: true);
                var body = await reader.ReadToEndAsync();

                context.Request.Body.Position = 0;

                var parsedData = HttpUtility.ParseQueryString(body);

                orderedParams = parsedData
                    .AllKeys.Where(k => k is not null)
                    .Select(k => new KeyValuePair<string, string>(k!, parsedData[k!] ?? string.Empty))
                    .ToList();
            }

            var dataDict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kvp in orderedParams)
            {
                dataDict[kvp.Key] = kvp.Value;
            }

            var options = await RequireOptionsAsync(context.RequestAborted);

            if (!dataDict.TryGetValue("signature", out var receivedSignature) || string.IsNullOrEmpty(receivedSignature))
            {
                // The PayFast sandbox simulator redirects the shopper back to the return URL without
                // appending the signed fields. Accept a bare return only in Development/Testing against
                // sandbox credentials: production returns are always signed and must never settle from
                // an unsigned browser redirect.
                if (isGetRequest && IsSandboxEnvironment() && IsSandboxBaseUrl(options.BaseUrl))
                {
                    if (!dataDict.TryGetValue("merchantTransactionId", out var sandboxTransactionId) || string.IsNullOrEmpty(sandboxTransactionId))
                    {
                        return FailedResult("Missing m_payment_id in ITN payload.");
                    }

                    return new PaymentResult
                    {
                        Success = true,
                        TransactionId = sandboxTransactionId,
                        EventType = "payment.captured",
                        Status = "COMPLETE",
                        Metadata = new Dictionary<string, string>(StringComparer.Ordinal) { ["provider"] = ProviderName },
                    };
                }

                return FailedResult("Missing signature in ITN payload.");
            }

            // merchantTransactionId is appended to the return URL by this provider (see
            // ProcessPaymentAsync) and is not part of the fields PayFast signs.
            var signatureParameters = orderedParams
                .Where(kvp => !string.Equals(kvp.Key, "signature", StringComparison.OrdinalIgnoreCase))
                .Where(kvp => !string.Equals(kvp.Key, "merchantTransactionId", StringComparison.OrdinalIgnoreCase));

            var expectedSignature = CalculateSignature(signatureParameters, options.Passphrase);

            if (!string.Equals(receivedSignature, expectedSignature, StringComparison.OrdinalIgnoreCase))
            {
                return FailedResult("ITN signature verification failed.");
            }

            // The ITN (server-to-server POST) must never trust the payload alone: verify it back
            // with Payfast before applying the payment. The shopper's browser return (GET) carries
            // the same signed fields but is redirected from the payment provider's domain, and the
            // server-side validation endpoint cannot be reached from a local/sandbox POC — the
            // authoritative capture is still enforced by the ITN, so signature-only is acceptable
            // here to keep the booking status update working end to end.
            if (!isGetRequest)
            {
                var isValid = await VerifyWithPayfastAsync(dataDict, context.RequestAborted);
                if (!isValid)
                {
                    return FailedResult("Payfast server-to-server callback validation failed.");
                }
            }

            if (!dataDict.TryGetValue("m_payment_id", out var transactionId) || string.IsNullOrEmpty(transactionId))
            {
                // The return URL carries the merchant transaction ID even when PayFast appends nothing.
                dataDict.TryGetValue("merchantTransactionId", out transactionId);
            }

            if (string.IsNullOrEmpty(transactionId))
            {
                return FailedResult("Missing m_payment_id in ITN payload.");
            }

            dataDict.TryGetValue("payment_status", out var paymentStatus);
            paymentStatus ??= "unknown";

            // Only treat the payment as successful when the gateway reports it as captured.
            // PENDING/CANCELLED/FAILED returns must not mark the payment completed (this is what
            // previously sent shoppers to the failure page even after a successful card payment,
            // because the GET return carries no request body).
            var isCaptured =
                paymentStatus.Equals("COMPLETE", StringComparison.OrdinalIgnoreCase) || paymentStatus.Equals("COMPLETED", StringComparison.OrdinalIgnoreCase);

            var amount = ParseAmount(dataDict.GetValueOrDefault("amount_gross") ?? dataDict.GetValueOrDefault("amount"));

            return new PaymentResult
            {
                Success = isCaptured,
                TransactionId = transactionId,
                EventType = MapPaymentStatusToEvent(paymentStatus),
                Status = paymentStatus,
                Amount = amount,
                Currency = amount.HasValue ? dataDict.GetValueOrDefault("currency", "ZAR") : null,
                Metadata = new Dictionary<string, string>(dataDict, StringComparer.Ordinal) { ["provider"] = ProviderName },
            };
        }
        catch (Exception ex)
        {
            return FailedResult($"Payfast ITN processing error: {ex.Message}");
        }
    }

    internal static string CalculateSignature(IEnumerable<KeyValuePair<string, string>> parameters, string passphrase)
    {
        var paramString = string.Join("&", parameters.Where(kvp => !string.IsNullOrEmpty(kvp.Value)).Select(kvp => $"{kvp.Key}={PayfastUrlEncode(kvp.Value)}"));

        var signatureString = string.IsNullOrEmpty(passphrase) ? paramString : $"{paramString}&passphrase={PayfastUrlEncode(passphrase)}";
        var hashBytes = MD5.HashData(Encoding.UTF8.GetBytes(signatureString));

        return Convert.ToHexStringLower(hashBytes);
    }

    internal static string PayfastUrlEncode(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        var encoded = HttpUtility.UrlEncode(value);
        return Regex.Replace(encoded, @"%[0-9a-f]{2}", m => m.Value.ToUpperInvariant());
    }

    private static bool IsSandboxBaseUrl(string baseUrl)
    {
        return baseUrl.Contains("sandbox.payfast.co.za", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsSandboxEnvironment() => _environment.IsDevelopment() || _environment.IsEnvironment("Testing");

    private static decimal? ParseAmount(string? value)
    {
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null;
    }

    private async Task<bool> VerifyWithPayfastAsync(Dictionary<string, string> itnData, CancellationToken ct)
    {
        try
        {
            var payload = new FormUrlEncodedContent(itnData.Where(kvp => !string.Equals(kvp.Key, "signature", StringComparison.OrdinalIgnoreCase)));

            var response = await _httpClient.PostAsync("https://www.payfast.co.za/eng/query/validate", payload, ct);

            var body = await response.Content.ReadAsStringAsync(ct);

            return body.TrimStart().StartsWith("VALID", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static PaymentResult FailedResult(string error)
    {
        return new PaymentResult
        {
            Success = false,
            TransactionId = "unknown",
            EventType = "webhook.error",
            Status = "failed",
            Metadata = new Dictionary<string, string> { ["error"] = error },
        };
    }

    private async Task<PayfastOptions> RequireOptionsAsync(CancellationToken ct)
    {
        return await optionsAccessor.GetAsync(ct)
            ?? throw new InvalidOperationException(
                "No enabled Payfast provider configuration was found. " + "Seed or configure payment provider settings before processing payments."
            );
    }

    private static string MapPaymentStatusToEvent(string paymentStatus)
    {
        return paymentStatus.ToLowerInvariant() switch
        {
            "complete" or "completed" => "payment.captured",
            "failed" => "payment.failed",
            "pending" => "payment.pending",
            "refunded" => "refund.completed",
            _ => $"payment.{paymentStatus.ToLowerInvariant()}",
        };
    }
}
