using Club.Common.Config;
using Club.Common.Payments;
using Club.Data;
using Club.Entities;
using Club.Features.Payment.Events;
using Club.Services;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Club.Features.Payment.Result;

internal static class PaymentResultHandler
{
    public static async Task HandleAsync(HttpContext httpContext, IPaymentFactory paymentFactory, ILogger logger, CancellationToken ct)
    {
        // The GET verb is always the shopper's browser return — it must never receive raw JSON.
        // The POST verb is the gateway's ITN/webhook, which keeps the JSON contract below.
        var isGetRequest = string.Equals(httpContext.Request.Method, HttpMethods.Get, StringComparison.OrdinalIgnoreCase);

        var providerName = httpContext.Request.RouteValues["provider"]?.ToString();

        if (string.IsNullOrWhiteSpace(providerName))
        {
            logger.LogWarning("Webhook received with empty provider name.");
            await SendInvalidRequestAsync(httpContext, "Payment provider is missing.", isGetRequest, ct);
            return;
        }

        IPaymentProvider provider;
        try
        {
            provider = paymentFactory.GetProvider(providerName);
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning("Webhook received for unknown provider '{Provider}': {Message}", providerName, ex.Message);
            await SendInvalidRequestAsync(httpContext, $"Unknown payment provider '{providerName}'.", isGetRequest, ct);
            return;
        }

        httpContext.Request.EnableBuffering();

        string transactionId;
        try
        {
            transactionId = await ExtractTransactionIdAsync(httpContext, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to extract transaction ID from {Provider} webhook payload.", providerName);
            await SendInvalidRequestAsync(httpContext, "Failed to read the payment notification.", isGetRequest, ct);
            return;
        }

        if (string.IsNullOrWhiteSpace(transactionId))
        {
            logger.LogWarning("No transaction ID could be extracted from {Provider} webhook payload.", providerName);
            await SendInvalidRequestAsync(httpContext, "No transaction ID was provided.", isGetRequest, ct);
            return;
        }

        var paymentLogger = httpContext.RequestServices.GetRequiredService<PaymentLogger>();
        var dbContext = httpContext.RequestServices.GetRequiredService<AppDbContext>();

        var payment = await dbContext.Payment.FirstOrDefaultAsync(p => p.TransactionId == transactionId, ct);

        if (payment is not null)
        {
            await paymentLogger.LogAsync(payment.Id, transactionId, providerName, "itn.received", "processing", $"ITN received from {providerName}", null, ct);
        }

        PaymentResult? result = null;
        try
        {
            logger.LogInformation("Processing webhook for provider '{Provider}', transaction '{TransactionId}'.", providerName, transactionId);

            httpContext.Request.Body.Position = 0;

            result = await provider.ProcessResponseAsync(httpContext);

            logger.LogInformation(
                "Webhook processed for provider '{Provider}', transaction '{TransactionId}': Success={Success}, Event={Event}",
                providerName,
                result.TransactionId,
                result.Success,
                result.EventType
            );

            if (payment is not null)
            {
                await paymentLogger.LogAsync(
                    payment.Id,
                    transactionId,
                    providerName,
                    result.Success ? "itn.verified" : "itn.verification_failed",
                    result.Success ? "completed" : "failed",
                    result.Success ? "ITN signature and server verification passed" : $"ITN verification failed: {result.Metadata?.GetValueOrDefault("error")}",
                    new
                    {
                        eventType = result.EventType,
                        status = result.Status,
                        metadata = result.Metadata,
                    },
                    ct
                );
            }

            await PersistAndUpdateBookingAsync(httpContext, result, providerName, logger, ct);

            if (payment is not null)
            {
                var finalStatus = result.Success ? "completed" : "failed";
                await paymentLogger.LogAsync(
                    payment.Id,
                    transactionId,
                    providerName,
                    result.Success ? "payment.completed" : "payment.failed",
                    finalStatus,
                    result.Success ? "Payment completed successfully" : $"Payment failed: {result.Metadata?.GetValueOrDefault("error")}",
                    new { providerReference = result.Metadata?.GetValueOrDefault("providerReference") },
                    ct
                );
            }

            if (isGetRequest)
            {
                var frontendBaseUrl = GetPaymentConfig(httpContext).FrontendBaseUrl;

                // Verification may not echo an ID. Keep the known stored association for navigation,
                // without treating an unverified return as settlement.
                var returnTransactionId = result.TransactionId;
                if (!result.Success && (string.IsNullOrWhiteSpace(returnTransactionId) || returnTransactionId == "unknown") && payment is not null)
                    returnTransactionId = payment.TransactionId;
                var queryParams = new Dictionary<string, string> { ["transactionId"] = returnTransactionId };

                if (!result.Success)
                {
                    queryParams["error"] = result.Metadata?.GetValueOrDefault("error") ?? "Payment processing failed.";
                }

                var isSuccess = result.Success;
                var segment = isSuccess ? "success" : "failure";
                var query = string.Join("&", queryParams.Select(kvp => $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
                var redirectUrl = $"{frontendBaseUrl.TrimEnd('/')}/payment/{segment}?{query}";

                httpContext.Response.StatusCode = StatusCodes.Status302Found;
                httpContext.Response.Headers.Location = redirectUrl;
                httpContext.Response.ContentLength = 0;
                await httpContext.Response.StartAsync(ct);
            }
            else
            {
                httpContext.Response.StatusCode = StatusCodes.Status200OK;
                await httpContext.Response.WriteAsJsonAsync(
                    new
                    {
                        result.Success,
                        result.TransactionId,
                        result.EventType,
                        result.Status,
                    },
                    cancellationToken: ct
                );
            }
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Webhook processing failed for provider '{Provider}', transaction '{TransactionId}'.",
                providerName,
                result?.TransactionId ?? transactionId
            );

            // Persistence may have rolled back after mutating tracked entities. Logging must not
            // accidentally save those rejected settlement changes outside the transaction.
            dbContext.ChangeTracker.Clear();
            if (payment is not null)
            {
                await paymentLogger.LogAsync(
                    payment.Id,
                    transactionId,
                    providerName,
                    "itn.processing_error",
                    "failed",
                    $"ITN processing error: {ex.Message}",
                    null,
                    ct
                );
            }

            if (isGetRequest)
            {
                await SendInvalidRequestAsync(httpContext, "Payment processing failed. Please try again.", isGetRequest: true, ct, payment?.TransactionId);
                return;
            }

            httpContext.Response.StatusCode = StatusCodes.Status200OK;
            await httpContext.Response.WriteAsJsonAsync(
                new
                {
                    Success = false,
                    TransactionId = transactionId,
                    Error = "Webhook processing failed. Gateway may retry.",
                },
                cancellationToken: ct
            );
        }
    }

    private static async Task PersistAndUpdateBookingAsync(
        HttpContext httpContext,
        PaymentResult result,
        string providerName,
        ILogger logger,
        CancellationToken ct
    )
    {
        var dbContext = httpContext.RequestServices.GetRequiredService<AppDbContext>();

        var internalTransactionId = result.TransactionId;
        if (string.IsNullOrWhiteSpace(internalTransactionId) || internalTransactionId == "unknown")
        {
            logger.LogWarning("Payment result has no valid transaction ID.");
            return;
        }

        var payment = await dbContext.Payment.FirstOrDefaultAsync(p => p.TransactionId == internalTransactionId, ct);

        if (payment is null)
        {
            logger.LogWarning("Payment record not found for transaction '{TransactionId}'.", internalTransactionId);
            return;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var paymentBooking = await dbContext.PaymentBooking.AsNoTracking().FirstOrDefaultAsync(pb => pb.PaymentId == payment.Id, ct);
        var booking = paymentBooking is null ? null : await BookingPayments.LockAsync(dbContext, paymentBooking.BookingId, ct);
        await dbContext.Entry(payment).ReloadAsync(ct);

        // Both the shopper return (GET) and the gateway's ITN/webhook (POST) can deliver the same
        // successful result, and either may arrive first. Only apply the payment once so amounts
        // are not credited twice (e.g. AmountPaid double-incremented) for a single transaction.
        if (BookingPayments.IsSettled(payment.PaymentStatusId))
        {
            logger.LogInformation("Payment '{TransactionId}' is already completed; skipping duplicate processing.", internalTransactionId);
            return;
        }

        if (!string.Equals(payment.ProviderName, providerName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Payment provider '{providerName}' does not match the stored provider '{payment.ProviderName}'.");

        if (result.Success)
        {
            if (result.Amount is { } amount && amount != payment.Amount)
                throw new InvalidOperationException($"Provider amount R{amount:F2} does not match the expected payment amount R{payment.Amount:F2}.");
            if (!string.IsNullOrWhiteSpace(result.Currency) && !string.Equals(result.Currency, "ZAR", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Payment currency '{result.Currency}' is not supported.");
        }

        var bookingId = paymentBooking?.BookingId ?? 0;

        if (result.Success)
        {
            payment.PaymentStatusId = (int)Common.Enums.PaymentStatusEnum.Completed;
            payment.PaymentStatusDate = DateTime.UtcNow;
            payment.ProviderReference ??= result.Metadata?.GetValueOrDefault("providerReference");

            if (booking is not null)
                await BookingPayments.ApplyAsync(dbContext, booking, payment, ct);

            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await new PaymentSucceededEvent
            {
                TransactionId = internalTransactionId,
                PaymentId = payment.Id,
                BookingId = bookingId,
                Amount = payment.Amount,
                ProviderReference = payment.ProviderReference,
            }.PublishAsync(Mode.WaitForNone, ct);
        }
        else
        {
            if (result.EventType == "payment.pending")
            {
                // Gateway reported the transaction as pending (e.g. Payfast EFT). Keep the payment in
                // its pending state instead of marking it failed; a later captured webhook will move it
                // to completed.
                logger.LogInformation("Payment '{TransactionId}' is pending; leaving payment in pending state.", internalTransactionId);
            }
            else
            {
                payment.PaymentStatusId = (int)Common.Enums.PaymentStatusEnum.Failed;
                payment.PaymentStatusDate = DateTime.UtcNow;
                payment.ErrorMessage = result.Metadata?.GetValueOrDefault("error");

                await dbContext.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                await new PaymentFailedEvent
                {
                    TransactionId = internalTransactionId,
                    PaymentId = payment.Id,
                    BookingId = bookingId,
                    ErrorMessage = payment.ErrorMessage,
                }.PublishAsync(Mode.WaitForNone, ct);
            }
        }
    }

    private static async Task<string> ExtractTransactionIdAsync(HttpContext context, CancellationToken ct)
    {
        var queryTransactionId = context.Request.Query["merchantTransactionId"].ToString();
        if (!string.IsNullOrWhiteSpace(queryTransactionId))
        {
            return queryTransactionId;
        }

        var payfastQueryId = context.Request.Query["m_payment_id"].ToString();
        if (!string.IsNullOrWhiteSpace(payfastQueryId))
        {
            return payfastQueryId;
        }

        var peachQueryId = context.Request.Query["id"].ToString();
        if (!string.IsNullOrWhiteSpace(peachQueryId))
        {
            return peachQueryId;
        }

        var resourcePath = context.Request.Query["resourcePath"].ToString();
        if (!string.IsNullOrWhiteSpace(resourcePath))
        {
            return resourcePath.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty;
        }

        context.Request.Body.Position = 0;

        using var reader = new StreamReader(context.Request.Body, leaveOpen: true);
        var body = await reader.ReadToEndAsync(ct);

        context.Request.Body.Position = 0;

        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("merchantTransactionId", out var mti) && mti.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                return mti.GetString() ?? string.Empty;
            }

            if (doc.RootElement.TryGetProperty("m_payment_id", out var mpi) && mpi.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                return mpi.GetString() ?? string.Empty;
            }

            if (doc.RootElement.TryGetProperty("id", out var id) && id.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                return id.GetString() ?? string.Empty;
            }
        }
        catch { }

        var parsed = System.Web.HttpUtility.ParseQueryString(body);
        var extractedId = parsed["m_payment_id"] ?? parsed["merchantTransactionId"] ?? parsed["id"];

        return extractedId ?? string.Empty;
    }

    private static async Task SendInvalidRequestAsync(HttpContext context, string error, bool isGetRequest, CancellationToken ct, string? transactionId = null)
    {
        if (isGetRequest)
        {
            // The shopper's browser lands here on the payment return — never surface raw JSON.
            // Redirect straight to the frontend failure page (with the reason) instead.
            var frontendBaseUrl = GetPaymentConfig(context).FrontendBaseUrl;

            var redirectUrl = $"{frontendBaseUrl.TrimEnd('/')}/payment/failure?error={Uri.EscapeDataString(error)}";
            if (transactionId is not null)
                redirectUrl += $"&transactionId={Uri.EscapeDataString(transactionId)}";

            context.Response.StatusCode = StatusCodes.Status302Found;
            context.Response.Headers.Location = redirectUrl;
            context.Response.ContentLength = 0;
            await context.Response.StartAsync(ct);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsJsonAsync(new { Success = false, Error = "Invalid webhook request." }, cancellationToken: ct);
    }

    private static PaymentConfig GetPaymentConfig(HttpContext context)
    {
        return context.RequestServices.GetRequiredService<IOptions<PaymentConfig>>().Value;
    }
}
