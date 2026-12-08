using JobMaster.Abstractions;
using JobMaster.Abstractions.Models;

namespace Club.Jobs;

public interface IJobScheduler
{
    Task<JobScheduleReceipt> CreateSlotsAsync(CancellationToken ct);
    Task<JobScheduleReceipt> SyncKeycloakUsersAsync(CancellationToken ct);
    Task<JobScheduleReceipt> RunSqlAsync(string sql, CancellationToken ct);
}

public sealed class JobScheduler(IJobMasterScheduler scheduler) : IJobScheduler
{
    public Task<JobScheduleReceipt> CreateSlotsAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return scheduler.OnceNowAsync<CreateSlotsHandler>();
    }

    public Task<JobScheduleReceipt> SyncKeycloakUsersAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return scheduler.OnceNowAsync<SyncKeycloakUsersHandler>();
    }

    public Task<JobScheduleReceipt> RunSqlAsync(string sql, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ct.ThrowIfCancellationRequested();
        return scheduler.OnceNowAsync<RawSqlHandler>(WriteableMessageData.New().SetStringValue("sql", sql));
    }
}
