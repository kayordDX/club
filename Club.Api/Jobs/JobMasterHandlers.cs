using JobMaster.Abstractions;
using JobMaster.Abstractions.Models;
using JobMaster.Abstractions.Models.Attributes;
using JobMaster.Abstractions.StaticRecurringSchedules;

namespace Club.Jobs;

[JobMasterDefinitionId("email")]
public sealed class EmailJobHandler(EmailJob job) : IJobMasterHandler
{
    public Task HandleAsync(JobContext context) => job.SendEmails(context.CancellationToken);
}

[JobMasterDefinitionId("clear-expired-bookings")]
[TimeSpanIntervalSchedule("00:01:00")]
public sealed class ClearExpiredBookingsHandler(FunctionJob job) : IJobMasterHandler
{
    public Task HandleAsync(JobContext context) => job.ClearExpiredBookings(context.CancellationToken);
}

[JobMasterDefinitionId("sql")]
public sealed class RawSqlHandler(FunctionJob job) : IJobMasterHandler
{
    public Task HandleAsync(JobContext context) => job.RawSql(context.MsgData.GetStringValue("sql"), context.CancellationToken);
}

[JobMasterDefinitionId("create-slots")]
public sealed class CreateSlotsHandler(SlotJob job) : IJobMasterHandler
{
    public Task HandleAsync(JobContext context) => job.CreateSlotsForWeek(context.CancellationToken);
}

[JobMasterDefinitionId("sync-keycloak-users")]
public sealed class SyncKeycloakUsersHandler(UserJob job) : IJobMasterHandler
{
    public Task HandleAsync(JobContext context) => job.SyncKeycloakUsers(context.CancellationToken);
}
