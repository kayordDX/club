using Club.Data;
using Club.Entities;
using IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;

namespace IntegrationTests.Features.Slot;

[Collection("AppFixture collection")]
public class ContractRateEventMigrationTests(AppFixture app)
{
    [Fact]
    public async Task Schema_EnforcesRatesAndEventFacility_AndAllowsRemovingEvent()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var postgres = new PostgreSqlBuilder("postgres:18").Build();
        await postgres.StartAsync(ct);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseApplicationServiceProvider(app.Server.Services)
            .UseNpgsql(postgres.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new HttpContextAccessor());
        await db.Database.MigrateAsync(ct);
        await SeedDbContext.SeedData(db, ct);
        var slot = await db.Slot.FirstAsync(ct);
        var facilityId = slot.FacilityId;
        var contractFacility = await db.ContractFacility.FirstAsync(x => x.FacilityId == facilityId, ct);
        var rate = new ContractRate
        {
            ContractFacility = contractFacility,
            Description = "Test",
            DefaultPrice = 100,
            IsActive = true,
        };
        db.ContractRate.Add(rate);
        var clubEvent = new Event
        {
            FacilityId = facilityId,
            Name = "Test event",
            IsActive = true,
        };
        db.Event.Add(clubEvent);
        await db.SaveChangesAsync(ct);
        slot.EventId = clubEvent.Id;
        await db.SaveChangesAsync(ct);
        slot.EventId = null;
        await db.SaveChangesAsync(ct);
        (await db.Slot.AsNoTracking().SingleAsync(x => x.Id == slot.Id, ct)).EventId.ShouldBeNull();

        var otherFacilityId = await db.Facility.Where(x => x.Id != facilityId).Select(x => x.Id).FirstAsync(ct);
        var otherEvent = new Event { FacilityId = otherFacilityId, Name = "Other facility" };
        db.Event.Add(otherEvent);
        await db.SaveChangesAsync(ct);
        var mismatch = await Should.ThrowAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"UPDATE slot SET event_id = {otherEvent.Id} WHERE id = {slot.Id}", ct)
        );
        mismatch.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);

        var invalidRule = await Should.ThrowAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO contract_rate_rule (contract_rate_id, priority, price, created) VALUES ({rate.Id}, {1}, {20m}, {DateTime.UtcNow})",
                ct
            )
        );
        invalidRule.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        db.ContractRateRule.Add(
            new ContractRateRule
            {
                ContractRateId = rate.Id,
                Priority = 1,
                Price = 20,
                Weekday = DayOfWeek.Saturday,
            }
        );
        await db.SaveChangesAsync(ct);
        var duplicatePriority = await Should.ThrowAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO contract_rate_rule (contract_rate_id, priority, price, weekday, created) VALUES ({rate.Id}, {1}, {20m}, {1}, {DateTime.UtcNow})",
                ct
            )
        );
        duplicatePriority.SqlState.ShouldBe(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Migration_RejectsIncompleteSlots_AndCreatesRequiredConstraints()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var postgres = new PostgreSqlBuilder("postgres:18").Build();
        await postgres.StartAsync(ct);
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseApplicationServiceProvider(app.Server.Services)
            .UseNpgsql(postgres.GetConnectionString())
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = new AppDbContext(options, new HttpContextAccessor());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261020193506_WalletVoucherTransfer", ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO slot (id, start_datetime, max_bookings, created) VALUES ({id}, {now}, {1}, {now})", ct);

        var error = await Should.ThrowAsync<PostgresException>(() => migrator.MigrateAsync(cancellationToken: ct));
        error.MessageText.ShouldContain("resolve null or mismatched slot relationships");
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM slot WHERE id = {id}", ct);
        await migrator.MigrateAsync(cancellationToken: ct);

        var columns = await db
            .Database.SqlQueryRaw<int>(
                """
                SELECT count(*)::int AS "Value" FROM information_schema.columns
                WHERE table_name = 'slot' AND column_name IN ('facility_id', 'resource_id') AND is_nullable = 'NO'
                """
            )
            .SingleAsync(ct);
        columns.ShouldBe(2);
        var constraints = await db
            .Database.SqlQueryRaw<int>(
                """
                SELECT count(*)::int AS "Value" FROM pg_constraint
                WHERE conname IN ('fk_slot_resource_resource_id_facility_id', 'fk_slot_event_event_id_facility_id',
                    'fk_contract_rate_contract_facility_contract_id_facility_id', 'ck_contract_rate_rule_time')
                """
            )
            .SingleAsync(ct);
        constraints.ShouldBe(4);
    }
}
