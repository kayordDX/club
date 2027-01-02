using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Club.Features.Account.Session.Revoke;
using Club.Services;
using IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests.Features.Account;

[Collection("AppFixture collection")]
public class AccountSessionTests(AppFixture app)
{
    private CancellationToken Ct => app.Context.CancellationToken;

    private static HttpRequestMessage Request(HttpMethod method, string path, Guid? userId = null, bool anonymous = false, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (anonymous)
        {
            request.Headers.Add("X-Test-Anonymous", "true");
        }
        else if (userId.HasValue)
        {
            request.Headers.Add("X-Test-User-Id", userId.Value.ToString());
        }

        return request;
    }

    private async Task<FakeKeycloakSessionService> GetFakeAsync()
    {
        await using var scope = app.Server.Services.CreateAsyncScope();
        var fake = scope.ServiceProvider.GetRequiredService<FakeKeycloakSessionService>();
        fake.Reset();
        return fake;
    }

    [Fact]
    public async Task List_ReturnsOnlyCurrentUsersOfflineSessions()
    {
        var fake = await GetFakeAsync();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var sessionId = Guid.NewGuid().ToString();
        var otherSessionId = Guid.NewGuid().ToString();
        fake.AddSession(userId, new KeycloakOfflineSession(sessionId, "127.0.0.1", 200, 100, "user"));
        fake.AddSession(otherUserId, new KeycloakOfflineSession(otherSessionId, "127.0.0.2", 300, 150, "other"));

        using var request = Request(HttpMethod.Get, "/account/session", userId);
        var response = await app.Client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var ids = document.RootElement.EnumerateArray().Select(item => item.GetProperty("id").GetString()).ToArray();
        ids.ShouldBe([sessionId]);
    }

    [Fact]
    public async Task Revoke_OwnedSession_DeletesSessionAndReturnsNoContent()
    {
        var fake = await GetFakeAsync();
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid().ToString();
        fake.AddSession(userId, new KeycloakOfflineSession(sessionId, "127.0.0.1", 200, 100, "user"));

        using var request = Request(HttpMethod.Post, "/account/session/revoke", userId, body: new AccountSessionRevokeRequest { Id = sessionId });
        var response = await app.Client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        fake.HasSession(userId, sessionId).ShouldBeFalse();
        fake.DeletedSessionIds.ShouldContain(sessionId);
    }

    [Fact]
    public async Task Revoke_ForeignOrUnknownSession_ReturnsNotFoundAndDeletesNothing()
    {
        var fake = await GetFakeAsync();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var ownedSessionId = Guid.NewGuid().ToString();
        var foreignSessionId = Guid.NewGuid().ToString();
        fake.AddSession(userId, new KeycloakOfflineSession(ownedSessionId, "127.0.0.1", 200, 100, "user"));
        fake.AddSession(otherUserId, new KeycloakOfflineSession(foreignSessionId, "127.0.0.2", 300, 150, "other"));

        using var foreignRequest = Request(HttpMethod.Post, "/account/session/revoke", userId, body: new AccountSessionRevokeRequest { Id = foreignSessionId });
        var foreignResponse = await app.Client.SendAsync(foreignRequest, Ct);
        foreignResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        fake.HasSession(otherUserId, foreignSessionId).ShouldBeTrue();
        fake.HasSession(userId, ownedSessionId).ShouldBeTrue();
        fake.DeletedSessionIds.ShouldBeEmpty();

        using var unknownRequest = Request(
            HttpMethod.Post,
            "/account/session/revoke",
            userId,
            body: new AccountSessionRevokeRequest { Id = Guid.NewGuid().ToString() }
        );
        var unknownResponse = await app.Client.SendAsync(unknownRequest, Ct);
        unknownResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        fake.HasSession(otherUserId, foreignSessionId).ShouldBeTrue();
        fake.DeletedSessionIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Revoke_AnonymousRequest_ReturnsUnauthorizedAndDeletesNothing()
    {
        var fake = await GetFakeAsync();
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid().ToString();
        fake.AddSession(userId, new KeycloakOfflineSession(sessionId, "127.0.0.1", 200, 100, "user"));

        using var request = Request(HttpMethod.Post, "/account/session/revoke", anonymous: true, body: new AccountSessionRevokeRequest { Id = sessionId });
        var response = await app.Client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        fake.HasSession(userId, sessionId).ShouldBeTrue();
        fake.DeletedSessionIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task RevokeAll_DeletesOnlyCurrentUsersSessions()
    {
        var fake = await GetFakeAsync();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var firstSessionId = Guid.NewGuid().ToString();
        var secondSessionId = Guid.NewGuid().ToString();
        var otherSessionId = Guid.NewGuid().ToString();
        fake.AddSession(userId, new KeycloakOfflineSession(firstSessionId, "127.0.0.1", 200, 100, "user"));
        fake.AddSession(userId, new KeycloakOfflineSession(secondSessionId, "127.0.0.1", 250, 100, "user"));
        fake.AddSession(otherUserId, new KeycloakOfflineSession(otherSessionId, "127.0.0.2", 300, 150, "other"));

        using var request = Request(HttpMethod.Post, "/account/session/revokeAll", userId);
        var response = await app.Client.SendAsync(request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        fake.HasSession(userId, firstSessionId).ShouldBeFalse();
        fake.HasSession(userId, secondSessionId).ShouldBeFalse();
        fake.HasSession(otherUserId, otherSessionId).ShouldBeTrue();
    }
}
