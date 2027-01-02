using Club.Common.Config;
using Keycloak.AuthServices.Sdk.Kiota.Admin;
using Keycloak.AuthServices.Sdk.Kiota.Admin.Models;
using Microsoft.Extensions.Options;

namespace Club.Services;

public sealed record KeycloakOfflineSession(string? Id, string? IpAddress, long? LastAccess, long? Start, string? Username);

public interface IKeycloakSessionService
{
    // Returns null when the configured public client cannot be found (callers map this to 404).
    Task<List<KeycloakOfflineSession>?> GetOfflineSessionsAsync(Guid userId, CancellationToken ct);

    Task<bool> RevokeOfflineSessionAsync(Guid userId, string sessionId, CancellationToken ct);

    Task<bool> RevokeAllAsync(Guid userId, CancellationToken ct);
}

public class KeycloakSessionService(KeycloakAdminApiClient keycloakAdminClient, IOptions<KeycloakConfig> keycloakConfig) : IKeycloakSessionService
{
    private readonly KeycloakAdminApiClient _keycloakAdminClient = keycloakAdminClient;
    private readonly KeycloakConfig _config = keycloakConfig.Value;

    public async Task<List<KeycloakOfflineSession>?> GetOfflineSessionsAsync(Guid userId, CancellationToken ct)
    {
        var client = await GetPublicClientAsync(ct);
        if (client?.Id is null)
        {
            return null;
        }

        var sessions = await _keycloakAdminClient
            .Admin.Realms[_config.Realm]
            .Users[userId.ToString()]
            .OfflineSessions[client.Id.ToString()]
            .GetAsync(cancellationToken: ct);

        return (sessions ?? [])
            .Where(session => session?.Id is not null)
            .Select(session => new KeycloakOfflineSession(session.Id, session.IpAddress, session.LastAccess, session.Start, session.Username))
            .ToList();
    }

    public async Task<bool> RevokeOfflineSessionAsync(Guid userId, string sessionId, CancellationToken ct)
    {
        var sessions = await GetOfflineSessionsAsync(userId, ct);
        if (sessions is null || !sessions.Any(session => string.Equals(session.Id, sessionId, StringComparison.Ordinal)))
        {
            return false;
        }

        await _keycloakAdminClient.Admin.Realms[_config.Realm].Sessions[sessionId].DeleteAsync(o => o.QueryParameters.IsOffline = true, cancellationToken: ct);

        return true;
    }

    public async Task<bool> RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        var sessions = await GetOfflineSessionsAsync(userId, ct);
        if (sessions is null)
        {
            return false;
        }

        foreach (var session in sessions)
        {
            if (string.IsNullOrEmpty(session.Id))
            {
                continue;
            }

            await _keycloakAdminClient
                .Admin.Realms[_config.Realm]
                .Sessions[session.Id]
                .DeleteAsync(o => o.QueryParameters.IsOffline = true, cancellationToken: ct);
        }

        await _keycloakAdminClient.Admin.Realms[_config.Realm].Users[userId.ToString()].Logout.PostAsync(cancellationToken: ct);

        return true;
    }

    private async Task<ClientRepresentation?> GetPublicClientAsync(CancellationToken ct)
    {
        var clients = await _keycloakAdminClient
            .Admin.Realms[_config.Realm]
            .Clients.GetAsync(
                config =>
                {
                    config.QueryParameters.ClientId = _config.PublicClientId;
                },
                cancellationToken: ct
            );

        return clients?.FirstOrDefault();
    }
}
