using Club.Data;
using IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Testcontainers.PostgreSql;

namespace IntegrationTests.Data;

[Collection("AppFixture collection")]
public class DevSeedDataTests(AppFixture app)
{
    [Fact]
    public async Task SeedDevelopmentUsers_CreatesAccountsRolesWalletAndContract_Idempotently()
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
        await SeedDbContext.SeedDevelopmentUsers(db, ct);
        await SeedDbContext.SeedDevelopmentUsers(db, ct);

        var seededUserIds = DevSeedData.Users.Select(user => user.Id).ToList();
        (await db.Users.CountAsync(user => seededUserIds.Contains(user.Id), ct)).ShouldBe(DevSeedData.Users.Count);
        (await db.Users.CountAsync(user => user.EmailConfirmed && user.NormalizedUserName != null, ct)).ShouldBe(DevSeedData.Users.Count);

        var managerRole = await db.Roles.SingleAsync(role => role.NormalizedName == "MANAGER", ct);
        var facilityCount = await db.Facility.CountAsync(ct);
        facilityCount.ShouldBeGreaterThan(0);
        (await db.UserRoles.CountAsync(userRole => userRole.RoleId == managerRole.Id, ct)).ShouldBe(2 * facilityCount);

        var memberWallet = await db.Wallet.Include(wallet => wallet.Balance).SingleAsync(wallet => wallet.UserId == DevSeedData.Member.Id, ct);
        memberWallet.Balance.ShouldNotBeNull();
        memberWallet.Balance.Balance.ShouldBe(DevSeedData.MemberWalletBalance);

        (await db.UserContract.CountAsync(contract => contract.UserId == DevSeedData.Member.Id && contract.IsActive, ct)).ShouldBe(1);
    }
}
