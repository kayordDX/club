using Club.Common.Enums;
using Club.Data;
using Microsoft.EntityFrameworkCore;

namespace Club.Jobs;

public class FunctionJob(AppDbContext dbContext)
{
    private readonly AppDbContext _dbContext = dbContext;

    public async Task RawSql(string sql, CancellationToken ct)
    {
        _dbContext.Database.SetCommandTimeout(TimeSpan.FromMinutes(2));
        await _dbContext.Database.ExecuteSqlRawAsync(sql, ct);
    }

    public async Task ClearExpiredBookings(CancellationToken ct)
    {
        // Expiry releases capacity through ReservationRules.ActiveReservations, not by deleting players.
        // Keep slot/contract links: booking dates, player details and restoration depend on them (#94).
        await _dbContext.Database.ExecuteSqlAsync(
            $"""
                WITH expired AS (
                  SELECT id
                  FROM booking
                  WHERE booking_status_id = {(int)BookingStatusEnum.Pending}
                    AND expires_at <= now()
                  ORDER BY id
                  FOR UPDATE
                )
                UPDATE booking
                SET booking_status_id = {(int)BookingStatusEnum.Expired}, booking_status_date = now()
                WHERE id IN (SELECT id FROM expired);
            """,
            ct
        );
    }
}
