using System.Net;
using System.Text;
using System.Text.Json;
using Club.Common.Config;
using Club.Common.Payments;
using Club.Common.Payments.Provider.Peach;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace UnitTests.Payments;

public class PeachProviderTests
{
    private static readonly PeachOptions TestOptions = new()
    {
        EntityId = "entity",
        UserId = "user",
        Password = "pass",
        BaseUrl = "https://peach.test/v1",
    };

    [Fact]
    public async Task ProcessResponseAsync_ForgedPostSuccessBody_UsesAuthoritativeStatus()
    {
        // Arrange - the posted body claims success, but Peach reports the payment as declined.
        var handler = new StubHttpMessageHandler(_ => """
            {
              "id": "pay-123",
              "merchantTransactionId": "txn-123",
              "amount": "100.00",
              "currency": "ZAR",
              "paymentType": "DB",
              "result": { "code": "800.100.100", "description": "Declined" }
            }
            """
        );
        var context = CreateContext(
            "POST",
            """
            {
              "id": "pay-123",
              "merchantTransactionId": "txn-123",
              "amount": "100.00",
              "result": { "code": "000.000.000", "description": "Success" }
            }
            """
        );
        var provider = CreateProvider(handler);

        // Act
        var result = await provider.ProcessResponseAsync(context);

        // Assert - the authoritative server-side lookup wins and a POST body cannot settle a payment.
        Assert.False(result.Success);
        Assert.Equal("txn-123", result.TransactionId);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("/v1/payments/pay-123", request.Uri?.AbsolutePath);
        Assert.Contains("authentication.entityId=entity", request.Uri?.Query);
        Assert.Contains("authentication.userId=user", request.Uri?.Query);
        Assert.Contains("authentication.password=pass", request.Uri?.Query);
    }

    [Fact]
    public async Task ProcessResponseAsync_AuthoritativeSuccess_ReturnsAmountCurrencyAndTransaction()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ => """
            {
              "id": "pay-123",
              "merchantTransactionId": "txn-123",
              "amount": "100.00",
              "currency": "ZAR",
              "paymentType": "DB",
              "paymentBrand": "PEACHEFT",
              "result": { "code": "000.000.000", "description": "Transaction succeeded" }
            }
            """
        );
        var context = CreateContext("POST", """{ "id": "pay-123" }""");
        var provider = CreateProvider(handler);

        // Act
        var result = await provider.ProcessResponseAsync(context);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("txn-123", result.TransactionId);
        Assert.Equal(100m, result.Amount);
        Assert.Equal("ZAR", result.Currency);
        Assert.Equal("pay-123", result.Metadata?["providerReference"]);
    }

    [Fact]
    public async Task ProcessResponseAsync_PostWithoutPaymentId_RejectsWithoutCallingPeach()
    {
        // Arrange - no Peach payment id means there is nothing trustworthy to verify against.
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("Peach should not be called."));
        var context = CreateContext(
            "POST",
            """
            {
              "merchantTransactionId": "txn-123",
              "result": { "code": "000.000.000", "description": "Success" }
            }
            """
        );
        var provider = CreateProvider(handler);

        // Act
        var result = await provider.ProcessResponseAsync(context);

        // Assert
        Assert.False(result.Success);
        Assert.Empty(handler.Requests);
        Assert.Equal("Peach callback did not include a payment id.", result.Metadata?["error"]);
    }

    [Fact]
    public async Task ProcessResponseAsync_AuthoritativeSuccessWithoutAmount_Fails()
    {
        // Arrange - settlement requires an amount to compare with the stored payment.
        var handler = new StubHttpMessageHandler(_ => """
            {
              "id": "pay-123",
              "merchantTransactionId": "txn-123",
              "currency": "ZAR",
              "result": { "code": "000.000.000", "description": "Transaction succeeded" }
            }
            """
        );
        var context = CreateContext("POST", """{ "id": "pay-123" }""");
        var provider = CreateProvider(handler);

        // Act
        var result = await provider.ProcessResponseAsync(context);

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Peach payment status was missing the payment amount.", result.Metadata?["error"]);
    }

    [Fact]
    public async Task ProcessResponseAsync_RedirectWithUnexpectedResourcePath_RejectsWithoutCallingPeach()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ => throw new InvalidOperationException("Peach should not be called."));
        var context = CreateContext("GET");
        context.Request.QueryString = new QueryString("?resourcePath=/accounts/123");
        var provider = CreateProvider(handler);

        // Act
        var result = await provider.ProcessResponseAsync(context);

        // Assert
        Assert.False(result.Success);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ProcessResponseAsync_RedirectWithId_QueriesCanonicalPaymentPath()
    {
        // Arrange - ignore a conflicting resourcePath when the provider-supplied id is present.
        var handler = new StubHttpMessageHandler(_ => """
            {
              "id": "pay-123",
              "merchantTransactionId": "txn-123",
              "amount": "100.00",
              "currency": "ZAR",
              "result": { "code": "000.000.000", "description": "Transaction succeeded" }
            }
            """
        );
        var context = CreateContext("GET");
        context.Request.QueryString = new QueryString("?id=pay-123&resourcePath=/v1/payments/other");
        var provider = CreateProvider(handler);

        // Act
        var result = await provider.ProcessResponseAsync(context);

        // Assert
        Assert.True(result.Success);
        Assert.Equal("/v1/payments/pay-123", Assert.Single(handler.Requests).Uri?.AbsolutePath);
    }

    [Fact]
    public async Task ProcessPaymentAsync_UsesConfiguredPublicCallbackUrl()
    {
        // Arrange
        var handler = new StubHttpMessageHandler(_ => """
            {
              "id": "peach-checkout",
              "result": { "code": "000.200.000", "description": "successfully created checkout" },
              "redirect": { "url": "https://peach.test/checkout/peach-checkout", "method": "GET" }
            }
            """
        );
        var context = CreateContext("POST");
        var provider = CreateProvider(handler, publicBaseUrl: "https://club.example.com");

        // Act
        var response = await provider.ProcessPaymentAsync(
            new PaymentRequest
            {
                Amount = 100m,
                Currency = "ZAR",
                TransactionId = "txn-123",
                Description = "Booking #1",
            },
            TestContext.Current.CancellationToken
        );

        // Assert
        Assert.True(response.Success);
        Assert.Equal("https://peach.test/checkout/peach-checkout", response.RedirectUrl);
        var sent = Assert.Single(handler.Requests).Body;
        using var document = JsonDocument.Parse(sent!);
        Assert.Equal("https://club.example.com/payment/result/peach", document.RootElement.GetProperty("shopperResultUrl").GetString());
    }

    private static PeachProvider CreateProvider(StubHttpMessageHandler handler, string publicBaseUrl = "http://localhost:5000")
    {
        return new PeachProvider(
            new FakeOptionsAccessor(TestOptions),
            new HttpClient(handler),
            Options.Create(new PaymentConfig { PublicBaseUrl = publicBaseUrl })
        );
    }

    private static DefaultHttpContext CreateContext(string method, string? body = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        if (body is not null)
            context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        return context;
    }

    private sealed class FakeOptionsAccessor(PeachOptions options) : IPaymentOptionsAccessor<PeachOptions>
    {
        public Task<PeachOptions?> GetAsync(CancellationToken ct) => Task.FromResult<PeachOptions?>(options);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, string> respond) : HttpMessageHandler
    {
        public List<(HttpMethod Method, Uri? Uri, string? Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.Method, request.RequestUri, body));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(respond(request), Encoding.UTF8, "application/json") };
        }
    }
}
