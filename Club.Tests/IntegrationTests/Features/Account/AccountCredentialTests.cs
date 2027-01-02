using System.Net;
using System.Text.Json;
using Club.Features.Account.Credential;
using IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests.Features.Account;

[Collection("AppFixture collection")]
public class AccountCredentialTests(AppFixture app)
{
    private CancellationToken Ct => app.Context.CancellationToken;

    [Fact]
    public async Task Get_ReturnsCredentialSummaryFromKeycloakService()
    {
        var userId = Guid.NewGuid();
        await using var scope = app.Server.Services.CreateAsyncScope();
        var keycloak = scope.ServiceProvider.GetRequiredService<FakeCustomKeycloakService>();
        keycloak.SetCredentialSummary(userId, hasCredential: true, isTwoFactorEnabled: true);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/account/credential");
        request.Headers.Add("X-Test-User-Id", userId.ToString());
        var response = await app.Client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync(Ct);
        var summary = JsonSerializer.Deserialize<AccountCredentialResponse>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        summary.ShouldNotBeNull();
        summary.HasCredential.ShouldBeTrue();
        summary.IsTwoFactorEnabled.ShouldBeTrue();
    }

    [Fact]
    public async Task Get_Anonymous_ReturnsUnauthorized()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/account/credential");
        request.Headers.Add("X-Test-Anonymous", "true");
        var response = await app.Client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
