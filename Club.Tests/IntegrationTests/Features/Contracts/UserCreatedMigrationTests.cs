using Club.Data;
using Club.Entities;
using IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;

namespace IntegrationTests.Features.Contracts;

[Collection("AppFixture collection")]
public class UserCreatedMigrationTests(AppFixture app)
{
    [Fact]
    public async Task Migration_PreservesUnknownCreationDates_AndSetsUtcDateForNewUsers()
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
        await migrator.MigrateAsync("20261208200351_ContractRatesAndEvents", ct);
        var legacyId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var firstName = "Legacy";
        var lastName = "User";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "user" (id, first_name, last_name, last_sync, access_failed_count, email_confirmed,
                lockout_enabled, phone_number_confirmed, two_factor_enabled)
            VALUES ({legacyId}, {firstName}, {lastName}, {now}, {0}, {false}, {false}, {false}, {false})
            """,
            ct
        );
        await migrator.MigrateAsync(cancellationToken: ct);
        var legacy = await db.Users.SingleAsync(x => x.Id == legacyId, ct);
        legacy.Created.ShouldBeNull();

        var before = DateTime.UtcNow;
        var user = new User
        {
            Id = Guid.NewGuid(),
            FirstName = "New",
            LastName = "User",
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        var after = DateTime.UtcNow;
        user.Created.ShouldNotBeNull();
        user.Created.Value.Kind.ShouldBe(DateTimeKind.Utc);
        user.Created.Value.ShouldBeInRange(before.AddSeconds(-1), after.AddSeconds(1));
        var created = user.Created;
        user.FirstName = "Updated";
        await db.SaveChangesAsync(ct);
        (await db.Users.AsNoTracking().SingleAsync(x => x.Id == user.Id, ct)).Created.ShouldBe(created);
        (await db.Users.AsNoTracking().SingleAsync(x => x.Id == legacyId, ct)).Created.ShouldBeNull();
    }
}
