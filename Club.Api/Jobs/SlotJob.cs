using Club.Data;

namespace Club.Jobs;

public class SlotJob(AppDbContext dbContext)
{
    private readonly AppDbContext _dbContext = dbContext;

    public async Task CreateSlotsForWeek(CancellationToken ct)
    {
        await SeedDbContext.EnsureSlotCoverage(_dbContext, ct);
    }
}
