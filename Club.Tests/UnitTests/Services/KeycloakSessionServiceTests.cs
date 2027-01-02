using System.Reflection;
using Club.Common.Config;
using Club.Services;
using Keycloak.AuthServices.Sdk.Kiota.Admin;
using Keycloak.AuthServices.Sdk.Kiota.Admin.Models;
using Microsoft.Extensions.Options;
using Microsoft.Kiota.Abstractions;

namespace UnitTests.Services;

public class KeycloakSessionServiceTests
{
    private const string Realm = "custom-realm";
    private const string PublicClientId = "public-client";
    private const string PublicClientInternalId = "client-internal-id";

    [Fact]
    public async Task GetOfflineSessions_UsesConfiguredRealmAndPublicClient_AndMapsCurrentUsersSessions()
    {
        var (service, fake) = CreateService();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        fake.AddSession(userId, "owned-1", "127.0.0.1", 200, 100, "user");
        fake.AddSession(userId, "owned-2", "127.0.0.2", 250, 100, "user");
        fake.AddSession(otherUserId, "foreign", "127.0.0.3", 300, 150, "other");
        var ct = TestContext.Current.CancellationToken;

        var sessions = await service.GetOfflineSessionsAsync(userId, ct);

        Assert.NotNull(sessions);
        Assert.Equal(["owned-1", "owned-2"], sessions!.Select(s => s.Id));
        Assert.Equal("127.0.0.1", sessions[0].IpAddress);
        Assert.Equal(200, sessions[0].LastAccess);
        Assert.Equal(100, sessions[0].Start);
        Assert.Equal("user", sessions[0].Username);

        var clientRequest = Assert.Single(fake.CollectionRequests, request => request.UrlTemplate!.Contains("/clients"));
        Assert.Equal("GET", clientRequest.Method);
        Assert.Equal(Realm, clientRequest.PathParameters["realm"]);
        Assert.Equal(PublicClientId, clientRequest.QueryParameters["clientId"]);

        var sessionRequest = Assert.Single(fake.CollectionRequests, request => request.UrlTemplate!.Contains("/offline-sessions/"));
        Assert.Equal("GET", sessionRequest.Method);
        Assert.Equal(Realm, sessionRequest.PathParameters["realm"]);
        Assert.Equal(PublicClientInternalId, sessionRequest.PathParameters["clientUuid"]);
        Assert.Contains(userId.ToString(), sessionRequest.PathParameters.Values.Select(value => value?.ToString()));
        Assert.DoesNotContain(otherUserId.ToString(), sessionRequest.PathParameters.Values.Select(value => value?.ToString()));
        Assert.All(fake.AllRequests, request => Assert.Equal(ct, request.CancellationToken));
    }

    [Fact]
    public async Task RevokeOfflineSession_OwnedSession_DeletesSessionWithOfflineQuery()
    {
        var (service, fake) = CreateService();
        var userId = Guid.NewGuid();
        fake.AddSession(userId, "owned-1");
        var ct = TestContext.Current.CancellationToken;

        var revoked = await service.RevokeOfflineSessionAsync(userId, "owned-1", ct);

        Assert.True(revoked);
        var delete = Assert.Single(fake.NoContentRequests, request => request.Method == "DELETE");
        Assert.Equal(Realm, delete.PathParameters["realm"]);
        Assert.Equal("owned-1", delete.PathParameters["session"]);
        Assert.Equal("true", delete.QueryParameters["isOffline"]?.ToString(), ignoreCase: true);
        Assert.Equal(ct, delete.CancellationToken);
    }

    [Fact]
    public async Task RevokeOfflineSession_ForeignSession_ReturnsFalseAndDoesNotDelete()
    {
        var (service, fake) = CreateService();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        fake.AddSession(userId, "owned-1");
        fake.AddSession(otherUserId, "foreign");

        var revoked = await service.RevokeOfflineSessionAsync(userId, "foreign", TestContext.Current.CancellationToken);

        Assert.False(revoked);
        Assert.Empty(fake.NoContentRequests);
    }

    [Fact]
    public async Task RevokeOfflineSession_UnknownSession_ReturnsFalseAndDoesNotDelete()
    {
        var (service, fake) = CreateService();
        var userId = Guid.NewGuid();
        fake.AddSession(userId, "owned-1");

        var revoked = await service.RevokeOfflineSessionAsync(userId, "unknown", TestContext.Current.CancellationToken);

        Assert.False(revoked);
        Assert.Empty(fake.NoContentRequests);
    }

    [Fact]
    public async Task MissingPublicClient_ReturnsNotFoundSentinelWithoutDeleting()
    {
        var (service, fake) = CreateService();
        fake.PublicClientExists = false;
        var userId = Guid.NewGuid();
        fake.AddSession(userId, "owned-1");

        var sessions = await service.GetOfflineSessionsAsync(userId, TestContext.Current.CancellationToken);
        var revoked = await service.RevokeOfflineSessionAsync(userId, "owned-1", TestContext.Current.CancellationToken);
        var revokedAll = await service.RevokeAllAsync(userId, TestContext.Current.CancellationToken);

        Assert.Null(sessions);
        Assert.False(revoked);
        Assert.False(revokedAll);
        Assert.DoesNotContain(fake.CollectionRequests, request => request.UrlTemplate!.Contains("/offline-sessions/"));
        Assert.Empty(fake.NoContentRequests);
    }

    [Fact]
    public async Task RevokeAll_DeletesOnlyRequestedUsersOfflineSessionsAndLogsOut()
    {
        var (service, fake) = CreateService();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        fake.AddSession(userId, "owned-1");
        fake.AddSession(userId, "owned-2");
        fake.AddSession(otherUserId, "foreign");
        var ct = TestContext.Current.CancellationToken;

        var revokedAll = await service.RevokeAllAsync(userId, ct);

        Assert.True(revokedAll);
        var deletes = fake.NoContentRequests.Where(request => request.Method == "DELETE").ToList();
        Assert.Equal(["owned-1", "owned-2"], deletes.Select(request => request.PathParameters["session"]?.ToString()).OrderBy(id => id));
        Assert.All(deletes, request =>
        {
            Assert.Equal(Realm, request.PathParameters["realm"]);
            Assert.Equal("true", request.QueryParameters["isOffline"]?.ToString(), ignoreCase: true);
            Assert.Equal(ct, request.CancellationToken);
        });
        var logout = Assert.Single(fake.NoContentRequests, request => request.Method == "POST");
        Assert.Equal(Realm, logout.PathParameters["realm"]);
        Assert.Contains(userId.ToString(), logout.PathParameters.Values.Select(value => value?.ToString()));
        Assert.DoesNotContain(otherUserId.ToString(), logout.PathParameters.Values.Select(value => value?.ToString()));
        Assert.Equal(ct, logout.CancellationToken);
    }

    [Fact]
    public async Task Cancellation_IsForwardedToKeycloakRequests()
    {
        var (service, _) = CreateService();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.GetOfflineSessionsAsync(Guid.NewGuid(), cts.Token));
    }

    private static (KeycloakSessionService Service, FakeKeycloakAdminAdapter Fake) CreateService()
    {
        var adapter = DispatchProxy.Create<IRequestAdapter, FakeKeycloakAdminAdapter>();
        var fake = (FakeKeycloakAdminAdapter)(object)adapter;
        var client = new KeycloakAdminApiClient(adapter);
        var service = new KeycloakSessionService(client, Options.Create(new KeycloakConfig { Realm = Realm, PublicClientId = PublicClientId }));
        return (service, fake);
    }
}

public sealed record RecordedKeycloakRequest(
    string Method,
    string? UrlTemplate,
    IReadOnlyDictionary<string, object?> PathParameters,
    IReadOnlyDictionary<string, object?> QueryParameters,
    CancellationToken CancellationToken
);

public class FakeKeycloakAdminAdapter : DispatchProxy
{
    private const string Realm = "custom-realm";
    private const string PublicClientId = "public-client";
    private const string PublicClientInternalId = "client-internal-id";
    private readonly Dictionary<Guid, List<UserSessionRepresentation>> _sessions = new();

    public bool PublicClientExists { get; set; } = true;
    public List<RecordedKeycloakRequest> CollectionRequests { get; } = [];
    public List<RecordedKeycloakRequest> NoContentRequests { get; } = [];
    public IEnumerable<RecordedKeycloakRequest> AllRequests => CollectionRequests.Concat(NoContentRequests);

    public void AddSession(Guid userId, string sessionId, string ipAddress = "127.0.0.1", long lastAccess = 200, long start = 100, string username = "user")
    {
        if (!_sessions.TryGetValue(userId, out var sessions))
        {
            sessions = [];
            _sessions[userId] = sessions;
        }

        sessions.Add(
            new UserSessionRepresentation
            {
                Id = sessionId,
                IpAddress = ipAddress,
                LastAccess = lastAccess,
                Start = start,
                Username = username,
            }
        );
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        switch (targetMethod?.Name)
        {
            case "get_BaseUrl":
                return "https://keycloak.test";
            case "set_BaseUrl":
            case "EnableBackingStore":
                return null;
            case nameof(IRequestAdapter.SendCollectionAsync):
            {
                var request = (RequestInformation)args![0]!;
                var ct = (CancellationToken)args[^1]!;
                ct.ThrowIfCancellationRequested();
                CollectionRequests.Add(Record(request, ct));

                var modelType = targetMethod.GetGenericArguments()[0];
                if (modelType == typeof(ClientRepresentation))
                {
                    var list = new List<ClientRepresentation>();
                    var requestedClientId = request.QueryParameters.TryGetValue("clientId", out var clientId) ? clientId?.ToString() : null;
                    if (PublicClientExists && string.Equals(requestedClientId, PublicClientId, StringComparison.Ordinal))
                    {
                        list.Add(new ClientRepresentation { Id = PublicClientInternalId, ClientId = PublicClientId });
                    }

                    return Task.FromResult<IEnumerable<ClientRepresentation>>(list);
                }

                if (modelType == typeof(UserSessionRepresentation))
                {
                    var realm = request.PathParameters.TryGetValue("realm", out var realmValue) ? realmValue?.ToString() : null;
                    var clientUuid = request.PathParameters.TryGetValue("clientUuid", out var clientValue) ? clientValue?.ToString() : null;
                    var userId = request.PathParameters.Values.Select(value => value?.ToString()).FirstOrDefault(value => Guid.TryParse(value, out _));
                    var sessions =
                        string.Equals(realm, Realm, StringComparison.Ordinal)
                        && string.Equals(clientUuid, PublicClientInternalId, StringComparison.Ordinal)
                        && Guid.TryParse(userId, out var parsedUserId)
                        && _sessions.TryGetValue(parsedUserId, out var stored)
                            ? stored.ToList()
                            : [];
                    return Task.FromResult<IEnumerable<UserSessionRepresentation>>(sessions);
                }

                throw new NotSupportedException($"Unsupported collection type {modelType.FullName}.");
            }
            case nameof(IRequestAdapter.SendNoContentAsync):
            {
                var request = (RequestInformation)args![0]!;
                var ct = (CancellationToken)args[^1]!;
                ct.ThrowIfCancellationRequested();
                NoContentRequests.Add(Record(request, ct));
                return Task.CompletedTask;
            }
            default:
                throw new NotSupportedException(targetMethod?.Name);
        }
    }

    private static RecordedKeycloakRequest Record(RequestInformation request, CancellationToken ct) =>
        new(
            request.HttpMethod.ToString(),
            request.UrlTemplate,
            request.PathParameters.ToDictionary(pair => pair.Key, pair => (object?)pair.Value),
            request.QueryParameters.ToDictionary(pair => pair.Key, pair => (object?)pair.Value),
            ct
        );
}
