using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Club.Common.Enums;
using Club.Common.Payments.Provider.Payfast;
using Club.Data;
using Club.Entities;
using Club.Services;
using IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using BookingEntity = Club.Entities.Booking;
using PaymentEntity = Club.Entities.Payment;

namespace IntegrationTests.Features.Payment;

[Collection("AppFixture collection")]
public class PaymentResultValidationTests(AppFixture app)
{
    [Fact]
    public async Task GetResult_WithoutTransactionId_RedirectsToFrontendFailurePage()
    {
        // Act - a bare browser hit on the return URL (no signed PayFast query params).
        // Use a client that does not auto-follow redirects so the Location header is inspectable.
        var redirectClient = app.CreateClient(new FastEndpoints.Testing.ClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        var response = await redirectClient.GetAsync("/payment/result/payfast", app.Context.CancellationToken);

        // Assert - the browser must never see raw JSON; bounce to the frontend failure page.
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldStartWith("http://localhost:5173/payment/failure?error=");
    }

    [Fact]
    public async Task PostResult_WithoutPayload_ReturnsInvalidWebhookJson()
    {
        // Act - the gateway's ITN/webhook contract stays JSON
        var response = await app.Client.PostAsync("/payment/result/payfast", content: null, app.Context.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync(app.Context.CancellationToken);
        body.ShouldContain("Invalid webhook request.");
    }

    [Theory]
    [InlineData(100)]
    [InlineData(40)]
    public async Task GetResult_WithMerchantTransactionId_SandboxReturn_AppliesSplitPaymentOnce(int amount)
    {
        // Arrange - a pending payment/booking as the PayFast sandbox leaves them after the form is
        // submitted, with the return URL carrying only the merchantTransactionId the provider appends
        // (the sandbox simulator redirects back without the signed fields).
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // The startup seeder skips payment provider config when no facility exists yet, so seed the
        // sandbox PayFast provider config here (the same defaults PaymentProviderConfigSeeder uses).
        await CreateFacilityWithProviderConfig(db, scope.ServiceProvider.GetRequiredService<EncryptionService>());

        var transactionId = Guid.NewGuid().ToString();

        var booking = new BookingEntity
        {
            BookingStatusId = (int)BookingStatusEnum.Pending,
            BookingStatusDate = DateTime.UtcNow,
            UserId = TestClaims.UserIdGuid,
            IsPaid = false,
            AmountOutstanding = 100m,
            AmountPaid = 0m,
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
        };
        db.Booking.Add(booking);

        var payment = new PaymentEntity
        {
            PaymentStatusId = (int)PaymentStatusEnum.Pending,
            PaymentStatus = await db.PaymentStatus.SingleAsync(s => s.Id == (int)PaymentStatusEnum.Pending, app.Context.CancellationToken),
            PaymentStatusDate = DateTime.UtcNow,
            PaymentType = await db.PaymentType.FirstAsync(app.Context.CancellationToken),
            TransactionId = transactionId,
            ProviderName = "payfast",
            Amount = amount,
        };
        db.Payment.Add(payment);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        db.PaymentBooking.Add(new PaymentBooking { PaymentId = payment.Id, BookingId = booking.Id });
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var redirectClient = app.CreateClient(new FastEndpoints.Testing.ClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        // Act - the shopper's browser return (sandbox simulator redirect, no signature)
        var response = await redirectClient.GetAsync($"/payment/result/payfast?merchantTransactionId={transactionId}", app.Context.CancellationToken);

        // Assert - the return is accepted and the booking is marked paid in the sandbox. AsNoTracking
        // reads the fresh row because the request handler wrote via its own DbContext instance.
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldStartWith("http://localhost:5173/payment/success");

        var paymentAfter = await db.Payment.AsNoTracking().SingleAsync(p => p.TransactionId == transactionId, app.Context.CancellationToken);
        paymentAfter.PaymentStatusId.ShouldBe((int)(amount == 100 ? PaymentStatusEnum.Completed : PaymentStatusEnum.Partial));

        await redirectClient.GetAsync($"/payment/result/payfast?merchantTransactionId={transactionId}", app.Context.CancellationToken);
        var bookingAfter = await db.Booking.AsNoTracking().SingleAsync(b => b.Id == booking.Id, app.Context.CancellationToken);
        bookingAfter.IsPaid.ShouldBe(amount == 100);
        bookingAfter.AmountPaid.ShouldBe((decimal)amount);
        bookingAfter.AmountOutstanding.ShouldBe(100m - amount);
        bookingAfter.BookingStatusId.ShouldBe((int)(amount == 100 ? BookingStatusEnum.Confirmed : BookingStatusEnum.Pending));

        if (amount < 100)
        {
            var balanceResponse = await app.Client.GetAsync($"/payment/booking/{booking.Id}", app.Context.CancellationToken);
            balanceResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            var balance = await balanceResponse.Content.ReadFromJsonAsync<Club.DTO.BookingPaymentDTO>(cancellationToken: app.Context.CancellationToken);
            balance!.AmountAvailable.ShouldBe(60m);

            var initiateRemaining = await app.Client.PostAsJsonAsync(
                "/payment/initiate",
                new
                {
                    BookingId = booking.Id,
                    ProviderName = "payfast",
                    Amount = 60m,
                },
                app.Context.CancellationToken
            );
            initiateRemaining.StatusCode.ShouldBe(HttpStatusCode.OK);
            var remainder = (
                await initiateRemaining.Content.ReadFromJsonAsync<Club.Features.Payment.Initiate.PaymentInitiateResponse>(app.Context.CancellationToken)
            )!;
            await redirectClient.GetAsync($"/payment/result/payfast?merchantTransactionId={remainder.TransactionId}", app.Context.CancellationToken);
            bookingAfter = await db.Booking.AsNoTracking().SingleAsync(b => b.Id == booking.Id, cancellationToken: TestContext.Current.CancellationToken);
            bookingAfter.IsPaid.ShouldBeTrue();
            bookingAfter.AmountPaid.ShouldBe(100m);
            bookingAfter.AmountOutstanding.ShouldBe(0m);
            (
                await db.Payment.AsNoTracking().SingleAsync(p => p.Id == payment.Id, cancellationToken: TestContext.Current.CancellationToken)
            ).PaymentStatusId.ShouldBe((int)PaymentStatusEnum.Completed);
        }
    }

    [Fact]
    public async Task Initiate_ReservesPendingAttempts_ServesPayfastForm_AndRejectsOverpayment()
    {
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await CreateFacilityWithProviderConfig(db, scope.ServiceProvider.GetRequiredService<EncryptionService>());
        var booking = new BookingEntity
        {
            BookingStatusId = (int)BookingStatusEnum.Pending,
            BookingStatusDate = DateTime.UtcNow,
            UserId = TestClaims.UserIdGuid,
            AmountOutstanding = 100,
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
        };
        db.Booking.Add(booking);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var response = await app.Client.PostAsJsonAsync(
            "/payment/initiate",
            new
            {
                BookingId = booking.Id,
                ProviderName = "payfast",
                Amount = 100m,
            },
            cancellationToken: TestContext.Current.CancellationToken
        );
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var payment = await db
            .PaymentBooking.Where(x => x.BookingId == booking.Id)
            .Select(x => x.Payment)
            .SingleAsync(cancellationToken: TestContext.Current.CancellationToken);
        payment.Amount.ShouldBe(100m);
        payment.FormActionUrl.ShouldNotBeNullOrWhiteSpace();
        payment.FormFieldsJson.ShouldNotBeNullOrWhiteSpace();
        var form = await app.Client.GetAsync($"/payment/form/payfast/{payment.TransactionId}", TestContext.Current.CancellationToken);
        form.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await form.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        html.ShouldContain("https://sandbox.payfast.co.za/eng/process");
        html.ShouldContain("name=\"amount\" value=\"100.00\"");
        html.ShouldContain("name=\"signature\"");

        await db
            .Payment.Where(x => x.Id == payment.Id)
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.FormFieldsJson, (string?)null), cancellationToken: TestContext.Current.CancellationToken);
        var brokenForm = await app.Client.GetAsync($"/payment/form/payfast/{payment.TransactionId}", TestContext.Current.CancellationToken);
        brokenForm.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await brokenForm.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Return to the booking and try again");
        (
            await db.Payment.AsNoTracking().SingleAsync(x => x.Id == payment.Id, cancellationToken: TestContext.Current.CancellationToken)
        ).PaymentStatusId.ShouldBe((int)PaymentStatusEnum.Failed);
        var balance = await app.Client.GetFromJsonAsync<Club.DTO.BookingPaymentDTO>(
            $"/payment/booking/{booking.Id}",
            cancellationToken: TestContext.Current.CancellationToken
        );
        balance!.AmountAvailable.ShouldBe(100m);
        var tooMuch = await app.Client.PostAsJsonAsync(
            "/payment/initiate",
            new
            {
                BookingId = booking.Id,
                ProviderName = "payfast",
                Amount = 101m,
            },
            cancellationToken: TestContext.Current.CancellationToken
        );
        tooMuch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooMuch.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("Pay the full remaining balance");
        var remainder = await app.Client.PostAsJsonAsync(
            "/payment/initiate",
            new { BookingId = booking.Id, ProviderName = "payfast" },
            cancellationToken: TestContext.Current.CancellationToken
        );
        remainder.StatusCode.ShouldBe(HttpStatusCode.OK);
        var payments = await db
            .PaymentBooking.Where(x => x.BookingId == booking.Id)
            .Select(x => x.Payment.Amount)
            .ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
        payments.Count.ShouldBe(2);
        payments.Sum().ShouldBe(200m);
        var fullyReserved = await app.Client.PostAsJsonAsync(
            "/payment/initiate",
            new
            {
                BookingId = booking.Id,
                ProviderName = "payfast",
                Amount = 1m,
            },
            cancellationToken: TestContext.Current.CancellationToken
        );
        fullyReserved.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await db.Booking.AsNoTracking().SingleAsync(x => x.Id == booking.Id, cancellationToken: TestContext.Current.CancellationToken)).AmountPaid.ShouldBe(
            0m
        );
    }

    [Fact]
    public async Task GetResult_ProviderMismatch_DoesNotSettlePayment()
    {
        // Arrange - a signed PayFast return must not settle a payment stored against another provider.
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await CreateFacilityWithProviderConfig(db, scope.ServiceProvider.GetRequiredService<EncryptionService>());
        var (booking, payment) = await CreatePendingPaymentAsync(db, "peach", 100m, TestContext.Current.CancellationToken);
        var redirectClient = app.CreateClient(new FastEndpoints.Testing.ClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        // Act
        var response = await redirectClient.GetAsync(SignedPayFastReturnUrl(payment.TransactionId, 100m), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldStartWith("http://localhost:5173/payment/failure");
        (await db.Payment.AsNoTracking().SingleAsync(p => p.Id == payment.Id, TestContext.Current.CancellationToken)).PaymentStatusId.ShouldBe(
            (int)PaymentStatusEnum.Pending
        );
        var bookingAfter = await db.Booking.AsNoTracking().SingleAsync(b => b.Id == booking.Id, TestContext.Current.CancellationToken);
        bookingAfter.AmountPaid.ShouldBe(0m);
        bookingAfter.AmountOutstanding.ShouldBe(100m);
    }

    [Fact]
    public async Task GetResult_AmountMismatch_DoesNotSettlePayment()
    {
        // Arrange - the stored payment is for R100, but the provider return reports R50.
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await CreateFacilityWithProviderConfig(db, scope.ServiceProvider.GetRequiredService<EncryptionService>());
        var (booking, payment) = await CreatePendingPaymentAsync(db, "payfast", 100m, TestContext.Current.CancellationToken);
        var redirectClient = app.CreateClient(new FastEndpoints.Testing.ClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        // Act
        var response = await redirectClient.GetAsync(SignedPayFastReturnUrl(payment.TransactionId, 50m), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldStartWith("http://localhost:5173/payment/failure");
        (await db.Payment.AsNoTracking().SingleAsync(p => p.Id == payment.Id, TestContext.Current.CancellationToken)).PaymentStatusId.ShouldBe(
            (int)PaymentStatusEnum.Pending
        );
        var bookingAfter = await db.Booking.AsNoTracking().SingleAsync(b => b.Id == booking.Id, TestContext.Current.CancellationToken);
        bookingAfter.AmountPaid.ShouldBe(0m);
        bookingAfter.AmountOutstanding.ShouldBe(100m);
    }

    [Fact]
    public async Task GetResult_UnsupportedCurrency_DoesNotSettlePayment()
    {
        // Arrange
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await CreateFacilityWithProviderConfig(db, scope.ServiceProvider.GetRequiredService<EncryptionService>());
        var (booking, payment) = await CreatePendingPaymentAsync(db, "payfast", 100m, TestContext.Current.CancellationToken);
        var redirectClient = app.CreateClient(new FastEndpoints.Testing.ClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        // Act
        var response = await redirectClient.GetAsync(
            SignedPayFastReturnUrl(payment.TransactionId, 100m, currency: "USD"),
            TestContext.Current.CancellationToken
        );

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldStartWith("http://localhost:5173/payment/failure");
        (await db.Payment.AsNoTracking().SingleAsync(p => p.Id == payment.Id, TestContext.Current.CancellationToken)).PaymentStatusId.ShouldBe(
            (int)PaymentStatusEnum.Pending
        );
        (await db.Booking.AsNoTracking().SingleAsync(b => b.Id == booking.Id, TestContext.Current.CancellationToken)).AmountPaid.ShouldBe(0m);
    }

    [Fact]
    public async Task GetResult_SignedReturnWithMatchingAmount_SettlesPayment()
    {
        // Arrange
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await CreateFacilityWithProviderConfig(db, scope.ServiceProvider.GetRequiredService<EncryptionService>());
        var (booking, payment) = await CreatePendingPaymentAsync(db, "payfast", 100m, TestContext.Current.CancellationToken);
        var redirectClient = app.CreateClient(new FastEndpoints.Testing.ClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        // Act
        var response = await redirectClient.GetAsync(SignedPayFastReturnUrl(payment.TransactionId, 100m), TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldStartWith("http://localhost:5173/payment/success");
        (await db.Payment.AsNoTracking().SingleAsync(p => p.Id == payment.Id, TestContext.Current.CancellationToken)).PaymentStatusId.ShouldBe(
            (int)PaymentStatusEnum.Completed
        );
        var bookingAfter = await db.Booking.AsNoTracking().SingleAsync(b => b.Id == booking.Id, TestContext.Current.CancellationToken);
        bookingAfter.IsPaid.ShouldBeTrue();
        bookingAfter.AmountPaid.ShouldBe(100m);
        bookingAfter.AmountOutstanding.ShouldBe(0m);
        bookingAfter.BookingStatusId.ShouldBe((int)BookingStatusEnum.Confirmed);
    }

    [Fact]
    public async Task PostLegacyCheckoutEndpoint_ReturnsNotFound()
    {
        // Act - the anonymous arbitrary-amount checkout endpoint has been removed.
        var response = await app.Client.PostAsJsonAsync(
            "/payment/checkout/payfast",
            new
            {
                amount = 1m,
                currency = "ZAR",
                transactionId = "txn-legacy",
            },
            TestContext.Current.CancellationToken
        );

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<(BookingEntity Booking, PaymentEntity Payment)> CreatePendingPaymentAsync(
        AppDbContext db,
        string providerName,
        decimal amount,
        CancellationToken ct
    )
    {
        var booking = new BookingEntity
        {
            BookingStatusId = (int)BookingStatusEnum.Pending,
            BookingStatusDate = DateTime.UtcNow,
            UserId = TestClaims.UserIdGuid,
            IsPaid = false,
            AmountOutstanding = amount,
            AmountPaid = 0m,
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
        };
        db.Booking.Add(booking);

        var payment = new PaymentEntity
        {
            PaymentStatusId = (int)PaymentStatusEnum.Pending,
            PaymentStatus = await db.PaymentStatus.SingleAsync(s => s.Id == (int)PaymentStatusEnum.Pending, ct),
            PaymentStatusDate = DateTime.UtcNow,
            PaymentType = await db.PaymentType.FirstAsync(ct),
            TransactionId = Guid.NewGuid().ToString(),
            ProviderName = providerName,
            Amount = amount,
        };
        db.Payment.Add(payment);
        await db.SaveChangesAsync(ct);

        db.PaymentBooking.Add(new PaymentBooking { PaymentId = payment.Id, BookingId = booking.Id });
        await db.SaveChangesAsync(ct);
        return (booking, payment);
    }

    private static string SignedPayFastReturnUrl(string transactionId, decimal amount, string status = "COMPLETE", string? currency = null)
    {
        var fields = new Dictionary<string, string>
        {
            ["m_payment_id"] = transactionId,
            ["pf_payment_id"] = "pf-456",
            ["payment_status"] = status,
            ["amount_gross"] = amount.ToString("0.00", CultureInfo.InvariantCulture),
        };
        if (currency is not null)
            fields["currency"] = currency;

        var query = string.Join("&", fields.Select(kvp => $"{kvp.Key}={Uri.EscapeDataString(kvp.Value)}"));
        var signature = Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes($"{query}&passphrase=jt7NOE43FZPn")));
        return $"/payment/result/payfast?{query}&signature={signature}";
    }

    private async Task<Facility> CreateFacilityWithProviderConfig(AppDbContext db, EncryptionService encryption)
    {
        var business = new Business { Name = $"Business_{Guid.NewGuid()}" };
        db.Business.Add(business);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var outletType = new OutletType { Name = $"OutletType_{Guid.NewGuid()}" };
        db.OutletType.Add(outletType);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var outlet = new Outlet
        {
            Name = $"Outlet_{Guid.NewGuid()}",
            Slug = $"outlet-{Guid.NewGuid()}",
            Business = business,
            BusinessId = business.Id,
            VatNumber = "00000000",
            DisplayName = "Test Outlet",
            OutletType = outletType,
            OutletTypeId = outletType.Id,
            IsActive = true,
        };
        db.Outlet.Add(outlet);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        await db.Database.ExecuteSqlRawAsync("INSERT INTO facility_type (name) VALUES ({0}) ON CONFLICT DO NOTHING", $"FacilityType_{Guid.NewGuid()}");

        var facilityType = await db.Database.SqlQueryRaw<FacilityType>("SELECT id, name FROM facility_type ORDER BY id DESC LIMIT 1").FirstOrDefaultAsync();

        var facility = new Facility
        {
            Name = "Payment Facility",
            Outlet = outlet,
            OutletId = outlet.Id,
            FacilityTypeId = facilityType?.Id ?? 1,
            IsActive = true,
        };
        db.Facility.Add(facility);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var options = new PayfastOptions
        {
            MerchantId = "10016644",
            MerchantKey = "g9xjpawq6f6pr",
            Passphrase = "jt7NOE43FZPn",
            BaseUrl = "https://sandbox.payfast.co.za/eng/process",
            ReturnUrl = "http://localhost:5173/payment/success",
            CancelUrl = "http://localhost:5173/payment/cancelled",
            NotifyUrl = "http://localhost:5000/payment/result/payfast",
        };
        var json = JsonSerializer.Serialize(options);
        var iv = encryption.GenerateIV();

        db.PaymentProviderConfig.Add(
            new PaymentProviderConfig
            {
                FacilityId = facility.Id,
                ProviderKey = PayfastOptions.Key,
                Type = PaymentProviderType.Payfast,
                Iv = iv,
                EncryptedSettings = encryption.Encrypt(json, iv),
                Enabled = true,
            }
        );
        await db.SaveChangesAsync(app.Context.CancellationToken);

        return facility;
    }
}
