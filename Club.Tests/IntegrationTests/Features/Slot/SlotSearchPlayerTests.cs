using System.Net;
using System.Text.Json;
using Club.Data;
using Club.Entities;
using Club.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests.Features.Slot;

[Collection("AppFixture collection")]
public class SlotSearchPlayerTests(AppFixture app)
{
    [Fact]
    public async Task Search_ReturnsRegisteredPlayerAndTheirEligibleContractsByEmailOrPhone()
    {
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (slot, publicContractId, memberContractId, memberContractEntityId) = await SeedSlotAsync(db);
        var player = await CreateUserAsync(db, "Morgan", "Member", "morgan@example.com", "0821234567");
        db.UserContract.Add(
            new UserContract
            {
                ContractId = memberContractEntityId,
                Contract = await db.Contract.SingleAsync(x => x.Id == memberContractEntityId, app.Context.CancellationToken),
                UserId = player.Id,
                User = player,
                StartDate = slot.StartDatetime.AddDays(-1),
                EndDate = slot.StartDatetime.AddDays(7),
                Price = 100m,
                IsActive = true,
            }
        );
        await db.SaveChangesAsync(app.Context.CancellationToken);

        foreach (var query in new[] { player.Email!, player.PhoneNumber! })
        {
            var response = await app.Client.GetAsync($"/slot/{slot.Id}/player/search?query={Uri.EscapeDataString(query)}", app.Context.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(app.Context.CancellationToken));
            var result = document.RootElement;
            result.GetProperty("userId").GetGuid().ShouldBe(player.Id);
            result.GetProperty("firstName").GetString().ShouldBe("Morgan");
            result.GetProperty("lastName").GetString().ShouldBe("Member");
            result.GetProperty("email").GetString().ShouldBe("morgan@example.com");
            var contractIds = result.GetProperty("contracts").EnumerateArray().Select(x => x.GetProperty("id").GetInt32()).ToArray();
            contractIds.ShouldContain(publicContractId);
            contractIds.ShouldContain(memberContractId);
        }

        var unknown = await app.Client.GetAsync(
            $"/slot/{slot.Id}/player/search?query={Uri.EscapeDataString($"missing-{Guid.NewGuid()}@example.com")}",
            app.Context.CancellationToken
        );
        unknown.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await unknown.Content.ReadAsStringAsync(app.Context.CancellationToken);
        (string.IsNullOrWhiteSpace(body) || body == "null").ShouldBeTrue();
    }

    [Fact]
    public async Task Search_RejectsUnknownSlotInvalidTrimmedQueryAndAnonymousRequests()
    {
        var invalidQuery = await app.Client.GetAsync(
            $"/slot/{Guid.NewGuid()}/player/search?query={Uri.EscapeDataString("  a")}",
            app.Context.CancellationToken
        );
        invalidQuery.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var missingSlot = await app.Client.GetAsync($"/slot/{Guid.NewGuid()}/player/search?query=abc", app.Context.CancellationToken);
        missingSlot.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        using var anonymousRequest = new HttpRequestMessage(HttpMethod.Get, $"/slot/{Guid.NewGuid()}/player/search?query=abc");
        anonymousRequest.Headers.Add("X-Test-Anonymous", "true");
        var anonymous = await app.Client.SendAsync(anonymousRequest, app.Context.CancellationToken);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Search_WithExpiredMembership_ReturnsOnlyPublicContracts()
    {
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (slot, publicContractId, memberContractId, memberContractEntityId) = await SeedSlotAsync(db);
        var player = await CreateUserAsync(db, "Expired", "Member", "expired@example.com", "0827654321");
        db.UserContract.Add(
            new UserContract
            {
                ContractId = memberContractEntityId,
                Contract = await db.Contract.SingleAsync(x => x.Id == memberContractEntityId, app.Context.CancellationToken),
                UserId = player.Id,
                User = player,
                StartDate = slot.StartDatetime.AddDays(-7),
                EndDate = slot.StartDatetime.AddDays(-1),
                Price = 100m,
                IsActive = true,
            }
        );
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var response = await app.Client.GetAsync($"/slot/{slot.Id}/player/search?query={Uri.EscapeDataString(player.Email!)}", app.Context.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(app.Context.CancellationToken));
        var contractIds = document.RootElement.GetProperty("contracts").EnumerateArray().Select(x => x.GetProperty("id").GetInt32()).ToArray();
        contractIds.ShouldContain(publicContractId);
        contractIds.ShouldNotContain(memberContractId);
    }

    [Fact]
    public async Task Search_WithKeycloakOnlyUser_ReturnsProfileAndPublicContractsWithoutCreatingLocalUser()
    {
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (slot, publicContractId, _, _) = await SeedSlotAsync(db);
        var keycloak = scope.ServiceProvider.GetRequiredService<FakeCustomKeycloakService>();
        var userId = Guid.NewGuid();
        keycloak.AddUser(new KeycloakUserResult(userId, "Keycloak", "Player", "kc-player@example.com", "0820000111"));

        var response = await app.Client.GetAsync(
            $"/slot/{slot.Id}/player/search?query={Uri.EscapeDataString("kc-player@example.com")}",
            app.Context.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(app.Context.CancellationToken));
        document.RootElement.GetProperty("userId").GetGuid().ShouldBe(userId);
        document.RootElement.GetProperty("firstName").GetString().ShouldBe("Keycloak");
        document.RootElement.GetProperty("contracts").EnumerateArray().Select(x => x.GetProperty("id").GetInt32()).ShouldContain(publicContractId);
        (await db.Users.AnyAsync(x => x.Id == userId, app.Context.CancellationToken)).ShouldBeFalse();
    }

    private static async Task<User> CreateUserAsync(AppDbContext db, string firstName, string lastName, string email, string phone)
    {
        var ct = TestContext.Current.CancellationToken;
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            PhoneNumber = phone,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return user;
    }

    private static async Task<(Club.Entities.Slot Slot, int PublicSlotContractId, int MemberSlotContractId, int MemberContractId)> SeedSlotAsync(
        AppDbContext db
    )
    {
        var ct = TestContext.Current.CancellationToken;
        var outlet = await CreateOutletAsync(db, ct);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO facility_type (name) VALUES ({0}) ON CONFLICT DO NOTHING", $"FacilityType_{Guid.NewGuid()}");
        var facilityType = await db.Database.SqlQueryRaw<FacilityType>("SELECT id, name FROM facility_type ORDER BY id DESC LIMIT 1").FirstAsync(ct);
        var facility = new Facility
        {
            Name = $"Search Facility_{Guid.NewGuid()}",
            Outlet = outlet,
            OutletId = outlet.Id,
            FacilityTypeId = facilityType.Id,
            IsActive = true,
        };
        db.Facility.Add(facility);
        await db.SaveChangesAsync(ct);

        var slot = new Club.Entities.Slot
        {
            Id = Guid.NewGuid(),
            FacilityId = facility.Id,
            Resource = new Resource
            {
                Name = "Search resource",
                Facility = facility,
                IsActive = true,
            },
            StartDatetime = DateTime.UtcNow.AddDays(1),
            EndDatetime = DateTime.UtcNow.AddDays(1).AddHours(1),
            MaxBookings = 4,
        };
        db.Slot.Add(slot);

        var publicContract = new Contract { Name = $"Public_{Guid.NewGuid()}", IsPublic = true };
        var memberContract = new Contract { Name = $"Member_{Guid.NewGuid()}", IsPublic = false };
        db.Contract.AddRange(publicContract, memberContract);
        await db.SaveChangesAsync(ct);

        var publicSlotContract = new SlotContract
        {
            SlotId = slot.Id,
            Slot = slot,
            ContractId = publicContract.Id,
            Contract = publicContract,
            Price = 150m,
            Description = "Public 18 Holes",
        };
        var memberSlotContract = new SlotContract
        {
            SlotId = slot.Id,
            Slot = slot,
            ContractId = memberContract.Id,
            Contract = memberContract,
            Price = 100m,
            Description = "Member 18 Holes",
        };
        db.SlotContract.AddRange(publicSlotContract, memberSlotContract);
        await db.SaveChangesAsync(ct);
        return (slot, publicSlotContract.Id, memberSlotContract.Id, memberContract.Id);
    }

    private static async Task<Outlet> CreateOutletAsync(AppDbContext db, CancellationToken ct)
    {
        var business = new Business { Name = $"Business_{Guid.NewGuid()}" };
        db.Business.Add(business);
        await db.SaveChangesAsync(ct);
        var outletType = new OutletType { Name = $"OutletType_{Guid.NewGuid()}" };
        db.OutletType.Add(outletType);
        await db.SaveChangesAsync(ct);
        var outlet = new Outlet
        {
            Name = $"Outlet_{Guid.NewGuid()}",
            Slug = $"outlet-{Guid.NewGuid()}",
            Business = business,
            BusinessId = business.Id,
            VatNumber = "00000000",
            DisplayName = "Test Outlet",
            OutletType = outletType,
            OutletTypeId = outletType.Id,
            IsActive = true,
        };
        db.Outlet.Add(outlet);
        await db.SaveChangesAsync(ct);
        return outlet;
    }
}
