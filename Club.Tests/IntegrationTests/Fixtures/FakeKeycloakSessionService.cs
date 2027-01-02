using Club.Services;

namespace IntegrationTests.Fixtures;

public sealed class FakeKeycloakSessionService : IKeycloakSessionService
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, List<KeycloakOfflineSession>> _sessions = new();
    private readonly List<string> _deletedSessionIds = [];

    public bool PublicClientExists { get; set; } = true;

    public IReadOnlyCollection<string> DeletedSessionIds
    {
        get
        {
            lock (_gate)
            {
                return [.. _deletedSessionIds];
            }
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _sessions.Clear();
            _deletedSessionIds.Clear();
            PublicClientExists = true;
        }
    }

    public void AddSession(Guid userId, KeycloakOfflineSession session)
    {
        lock (_gate)
        {
            if (!_sessions.TryGetValue(userId, out var sessions))
            {
                sessions = [];
                _sessions[userId] = sessions;
            }

            sessions.Add(session);
        }
    }

    public bool HasSession(Guid userId, string sessionId)
    {
        lock (_gate)
        {
            return _sessions.TryGetValue(userId, out var sessions) && sessions.Any(s => s.Id == sessionId);
        }
    }

    public Task<List<KeycloakOfflineSession>?> GetOfflineSessionsAsync(Guid userId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!PublicClientExists)
            {
                return Task.FromResult<List<KeycloakOfflineSession>?>(null);
            }

            return Task.FromResult<List<KeycloakOfflineSession>?>(_sessions.TryGetValue(userId, out var sessions) ? [.. sessions] : []);
        }
    }

    public Task<bool> RevokeOfflineSessionAsync(Guid userId, string sessionId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!PublicClientExists || !_sessions.TryGetValue(userId, out var sessions))
            {
                return Task.FromResult(false);
            }

            var removed = sessions.RemoveAll(session => string.Equals(session.Id, sessionId, StringComparison.Ordinal)) > 0;
            if (removed)
            {
                _deletedSessionIds.Add(sessionId);
            }

            return Task.FromResult(removed);
        }
    }

    public Task<bool> RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (!PublicClientExists)
            {
                return Task.FromResult(false);
            }

            if (_sessions.TryGetValue(userId, out var sessions))
            {
                foreach (var session in sessions)
                {
                    if (!string.IsNullOrEmpty(session.Id))
                    {
                        _deletedSessionIds.Add(session.Id);
                    }
                }

                _sessions[userId] = [];
            }

            return Task.FromResult(true);
        }
    }
}
