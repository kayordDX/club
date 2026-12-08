using Club.Services;

namespace Club.Jobs;

public class UserJob(UserSyncService userSyncService)
{
    public async Task SyncKeycloakUsers(CancellationToken ct)
    {
        await userSyncService.SyncAllAsync(ct);
    }
}
