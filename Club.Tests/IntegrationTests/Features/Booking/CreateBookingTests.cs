using Club.Data;
using Club.DTO;
using Club.Entities;
using Club.Features.Booking.Create;
using Club.Features.Booking.Get;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using BookingCreateEndpoint = Club.Features.Booking.Create.Endpoint;
using BookingGetEndpoint = Club.Features.Booking.Get.Endpoint;

namespace IntegrationTests.Features.Booking;

[Collection("AppFixture collection")]
public class CreateBookingTests(AppFixture app)
{
    [Fact]
    public async Task CreateBooking_WithOnlineExtras_AddsExtrasToOutstandingAmountAndPaymentSummary()
    {
        // Arrange
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var outlet = await CreateOutlet(db);
        var facilityTypeId = await CreateFacilityType(db);

        var facility = new Facility
        {
            Name = "Booking Facility",
            Outlet = outlet,
            OutletId = outlet.Id,
            FacilityTypeId = facilityTypeId,
            IsActive = true,
        };
        db.Facility.Add(facility);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var slot = new Club.Entities.Slot
        {
            Id = Guid.NewGuid(),
            FacilityId = facility.Id,
            StartDatetime = DateTime.UtcNow.AddDays(1),
            EndDatetime = DateTime.UtcNow.AddDays(1).AddHours(1),
            MaxBookings = 4,
        };
        slot.Resource = new Resource
        {
            Name = "Test resource",
            Facility = facility,
            IsActive = true,
        };
        db.Slot.Add(slot);

        var contract = new Contract { Name = $"Contract_{Guid.NewGuid()}", IsPublic = true };
        db.Contract.Add(contract);
        db.ContractFacility.Add(new ContractFacility { Contract = contract, Facility = facility });
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var slotContract = new SlotContract
        {
            SlotId = slot.Id,
            Slot = slot,
            ContractId = contract.Id,
            Contract = contract,
            Price = 100m,
            CanPayLater = false,
            Description = "Guest 18 Holes",
        };
        db.SlotContract.Add(slotContract);

        var extra = new Extra
        {
            FacilityId = facility.Id,
            Facility = facility,
            OutletId = outlet.Id,
            Name = "Golf Cart",
            Code = $"EXTRA_{Guid.NewGuid():N}",
            Price = 300m,
            IsAvailable = true,
            IsOnline = true,
        };
        db.Extra.Add(extra);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var request = new BookingCreateRequest
        {
            Bookings =
            [
                new BookingRequest
                {
                    SlotId = slot.Id,
                    SlotContractId = slotContract.Id,
                    Name = "Jaco Taute",
                    Email = "jaco@example.com",
                    Cellphone = "0842502311",
                },
            ],
            Extras = [new BookingExtraRequest { ExtraId = extra.Id, Amount = 2 }],
        };

        // Act
        var (createResponse, createdBooking) = await app.Client.POSTAsync<BookingCreateEndpoint, BookingCreateRequest, BookingCreateResponse>(request);

        // Assert
        createResponse.IsSuccessStatusCode.ShouldBeTrue();
        createdBooking.Id.ShouldBeGreaterThan(0);

        var persistedBooking = await db
            .Booking.Include(booking => booking.ExtraBookings)
            .FirstAsync(booking => booking.Id == createdBooking.Id, app.Context.CancellationToken);

        persistedBooking.AmountOutstanding.ShouldBe(700m);
        persistedBooking.UserId.ShouldBe(TestClaims.UserIdGuid);
        persistedBooking.ExtraBookings.ShouldHaveSingleItem();
        persistedBooking.ExtraBookings.Single().Amount.ShouldBe(2);

        var (getResponse, bookingDto) = await app.Client.GETAsync<BookingGetEndpoint, BookingGetRequest, BookingDTO>(
            new BookingGetRequest { Id = createdBooking.Id }
        );

        getResponse.IsSuccessStatusCode.ShouldBeTrue();
        bookingDto.AmountOutstanding.ShouldBe(700m);
        bookingDto.ExtraBookings.ShouldHaveSingleItem();
        bookingDto.ExtraBookings.Single().ExtraId.ShouldBe(extra.Id);
        bookingDto.ExtraBookings.Single().Amount.ShouldBe(2);
    }

    [Fact]
    public async Task CreateBooking_WithRestrictedContractAndNoUserContract_IsRejected()
    {
        // Arrange
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var (slot, slotContract, _) = await CreateSlotWithContract(db, isPublic: false);

        var request = new BookingCreateRequest { Bookings = [CreateBookingRequest(slot.Id, slotContract.Id)], Extras = [] };

        // Act
        var (createResponse, _) = await app.Client.POSTAsync<BookingCreateEndpoint, BookingCreateRequest, BookingCreateResponse>(request);

        // Assert
        createResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreateBooking_WhenManager_WithRestrictedContract_Succeeds()
    {
        // Arrange
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var (slot, slotContract, facilityId) = await CreateSlotWithContract(db, isPublic: false);
        await MakeUserManager(db, facilityId);

        var request = new BookingCreateRequest { Bookings = [CreateBookingRequest(slot.Id, slotContract.Id)], Extras = [] };

        // Act
        var (createResponse, createdBooking) = await app.Client.POSTAsync<BookingCreateEndpoint, BookingCreateRequest, BookingCreateResponse>(request);

        // Assert
        createResponse.IsSuccessStatusCode.ShouldBeTrue();
        createdBooking.Id.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task CreateBooking_WithRestrictedContractAndValidUserContract_Succeeds()
    {
        // Arrange
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var (slot, slotContract, _) = await CreateSlotWithContract(db, isPublic: false);
        await CreateUserContract(db, slotContract.ContractId, startOffsetDays: 0, endOffsetDays: 7);

        var request = new BookingCreateRequest { Bookings = [CreateBookingRequest(slot.Id, slotContract.Id)], Extras = [] };

        // Act
        var (createResponse, createdBooking) = await app.Client.POSTAsync<BookingCreateEndpoint, BookingCreateRequest, BookingCreateResponse>(request);

        // Assert
        createResponse.IsSuccessStatusCode.ShouldBeTrue();
        createdBooking.Id.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task CreateBooking_WithRestrictedContractAndUserContractNotCoveringSlotDate_IsRejected()
    {
        // Arrange — the UserContract has already ended by the slot's date
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var (slot, slotContract, _) = await CreateSlotWithContract(db, isPublic: false);
        await CreateUserContract(db, slotContract.ContractId, startOffsetDays: -7, endOffsetDays: -1);

        var request = new BookingCreateRequest { Bookings = [CreateBookingRequest(slot.Id, slotContract.Id)], Extras = [] };

        // Act
        var (createResponse, _) = await app.Client.POSTAsync<BookingCreateEndpoint, BookingCreateRequest, BookingCreateResponse>(request);

        // Assert
        createResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreateBooking_DuplicateRegisteredPlayer_IsRejected()
    {
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ct = app.Context.CancellationToken;
        var (slot, slotContract, _) = await CreateSlotWithContract(db, isPublic: true);

        var request = new BookingCreateRequest
        {
            Bookings =
            [
                new BookingRequest
                {
                    SlotId = slot.Id,
                    SlotContractId = slotContract.Id,
                    UserId = TestClaims.UserIdGuid,
                    Name = "Player One",
                    Email = "one@example.com",
                    Cellphone = "0821234567",
                },
                new BookingRequest
                {
                    SlotId = slot.Id,
                    SlotContractId = slotContract.Id,
                    UserId = TestClaims.UserIdGuid,
                    Name = "Player Two",
                    Email = "two@example.com",
                    Cellphone = "0831234567",
                },
            ],
            Extras = [],
        };

        var (response, _) = await app.Client.POSTAsync<BookingCreateEndpoint, BookingCreateRequest, BookingCreateResponse>(request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await db.Booking.AnyAsync(x => x.UserId == TestClaims.UserIdGuid && x.FacilityId == slot.FacilityId, ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task CreateBooking_MultiplePlayers_UsesEachPlayersOwnMembership()
    {
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ct = app.Context.CancellationToken;

        var (slot, memberSlotContract, _) = await CreateSlotWithContract(db, isPublic: false);
        var publicContract = new Contract { Name = $"Public_{Guid.NewGuid()}", IsPublic = true };
        db.Contract.Add(publicContract);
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
        db.SlotContract.Add(publicSlotContract);

        var member = new User
        {
            Id = Guid.NewGuid(),
            UserName = $"member-{Guid.NewGuid()}",
            Email = $"member-{Guid.NewGuid()}@example.com",
            FirstName = "Morgan",
            LastName = "Member",
        };
        db.Users.Add(member);
        await db.SaveChangesAsync(ct);
        db.UserContract.Add(
            new UserContract
            {
                ContractId = memberSlotContract.ContractId,
                Contract = memberSlotContract.Contract,
                UserId = member.Id,
                User = member,
                StartDate = slot.StartDatetime.AddDays(-1),
                EndDate = slot.StartDatetime.AddDays(7),
                Price = 80m,
                IsActive = true,
            }
        );
        await db.SaveChangesAsync(ct);

        var request = new BookingCreateRequest
        {
            Bookings =
            [
                new BookingRequest
                {
                    SlotId = slot.Id,
                    SlotContractId = publicSlotContract.Id,
                    UserId = TestClaims.UserIdGuid,
                    Name = "Casey Customer",
                    Email = "casey@example.com",
                    Cellphone = "0821234567",
                },
                new BookingRequest
                {
                    SlotId = slot.Id,
                    SlotContractId = memberSlotContract.Id,
                    UserId = member.Id,
                    Name = "Morgan Member",
                    Email = member.Email,
                    Cellphone = "0831234567",
                },
            ],
            Extras = [],
        };

        var (response, created) = await app.Client.POSTAsync<BookingCreateEndpoint, BookingCreateRequest, BookingCreateResponse>(request);

        response.IsSuccessStatusCode.ShouldBeTrue();
        var persisted = await db.Booking.AsNoTracking().Include(x => x.SlotContractBookings).SingleAsync(x => x.Id == created.Id, ct);
        persisted.AmountOutstanding.ShouldBe(250m);
        persisted.SlotContractBookings.Count.ShouldBe(2);
        persisted.SlotContractBookings.Single(x => x.UserId == member.Id).SlotContractId.ShouldBe(memberSlotContract.Id);
        persisted.SlotContractBookings.Single(x => x.UserId == TestClaims.UserIdGuid).SlotContractId.ShouldBe(publicSlotContract.Id);
    }

    [Fact]
    public async Task CreateBooking_PlayerWithoutMembership_CannotUseRestrictedContractEvenWhenOwnerIsMember()
    {
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ct = app.Context.CancellationToken;

        var (slot, memberSlotContract, _) = await CreateSlotWithContract(db, isPublic: false);
        await CreateUserContract(db, memberSlotContract.ContractId, startOffsetDays: 0, endOffsetDays: 7);
        var otherPlayer = new User
        {
            Id = Guid.NewGuid(),
            UserName = $"other-{Guid.NewGuid()}",
            Email = $"other-{Guid.NewGuid()}@example.com",
            FirstName = "Other",
            LastName = "Player",
        };
        db.Users.Add(otherPlayer);
        await db.SaveChangesAsync(ct);

        var request = new BookingCreateRequest
        {
            Bookings =
            [
                new BookingRequest
                {
                    SlotId = slot.Id,
                    SlotContractId = memberSlotContract.Id,
                    UserId = otherPlayer.Id,
                    Name = "Other Player",
                    Email = otherPlayer.Email,
                    Cellphone = "0831234567",
                },
            ],
            Extras = [],
        };

        var (response, _) = await app.Client.POSTAsync<BookingCreateEndpoint, BookingCreateRequest, BookingCreateResponse>(request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await db.Booking.AnyAsync(x => x.UserId == TestClaims.UserIdGuid && x.FacilityId == slot.FacilityId, ct)).ShouldBeFalse();
    }

    private async Task MakeUserManager(AppDbContext db, int facilityId)
    {
        var role = await db.Roles.SingleAsync(r => r.NormalizedName == Club.Constants.Policy.Manager.ToUpperInvariant(), app.Context.CancellationToken);
        db.UserRoles.Add(
            new UserRole
            {
                UserId = TestClaims.UserIdGuid,
                RoleId = role.Id,
                FacilityId = facilityId,
            }
        );
        await db.SaveChangesAsync(app.Context.CancellationToken);
    }

    private static BookingRequest CreateBookingRequest(Guid slotId, int slotContractId) =>
        new()
        {
            SlotId = slotId,
            SlotContractId = slotContractId,
            Name = "Jaco Taute",
            Email = "jaco@example.com",
            Cellphone = "0842502311",
        };

    private async Task<(Club.Entities.Slot Slot, SlotContract SlotContract, int FacilityId)> CreateSlotWithContract(AppDbContext db, bool isPublic)
    {
        var outlet = await CreateOutlet(db);
        var facilityTypeId = await CreateFacilityType(db);

        var facility = new Facility
        {
            Name = $"Contract Facility_{Guid.NewGuid()}",
            Outlet = outlet,
            OutletId = outlet.Id,
            FacilityTypeId = facilityTypeId,
            IsActive = true,
        };
        db.Facility.Add(facility);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var slot = new Club.Entities.Slot
        {
            Id = Guid.NewGuid(),
            FacilityId = facility.Id,
            StartDatetime = DateTime.UtcNow.AddDays(1),
            EndDatetime = DateTime.UtcNow.AddDays(1).AddHours(1),
            MaxBookings = 4,
        };
        slot.Resource = new Resource
        {
            Name = "Test resource",
            Facility = facility,
            IsActive = true,
        };
        db.Slot.Add(slot);

        var contract = new Contract { Name = $"Contract_{Guid.NewGuid()}", IsPublic = isPublic };
        db.Contract.Add(contract);
        db.ContractFacility.Add(new ContractFacility { Contract = contract, Facility = facility });
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var slotContract = new SlotContract
        {
            SlotId = slot.Id,
            Slot = slot,
            ContractId = contract.Id,
            Contract = contract,
            Price = 100m,
            CanPayLater = false,
            Description = "Member 18 Holes",
        };
        db.SlotContract.Add(slotContract);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        return (slot, slotContract, facility.Id);
    }

    private async Task<UserContract> CreateUserContract(AppDbContext db, int contractId, int startOffsetDays, int endOffsetDays)
    {
        var user = await db.Users.FirstAsync(u => u.Id == TestClaims.UserIdGuid, app.Context.CancellationToken);

        var userContract = new UserContract
        {
            ContractId = contractId,
            Contract = db.Contract.First(c => c.Id == contractId),
            StartDate = DateTime.UtcNow.AddDays(startOffsetDays),
            EndDate = DateTime.UtcNow.AddDays(endOffsetDays),
            Price = 80m,
            IsActive = true,
            UserId = TestClaims.UserIdGuid,
            User = user,
        };
        db.UserContract.Add(userContract);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        return userContract;
    }

    private async Task<int> CreateFacilityType(AppDbContext db)
    {
        await db.Database.ExecuteSqlRawAsync("INSERT INTO facility_type (name) VALUES ({0}) ON CONFLICT DO NOTHING", $"FacilityType_{Guid.NewGuid()}");

        var facilityType = await db.Database.SqlQueryRaw<FacilityType>("SELECT id, name FROM facility_type ORDER BY id DESC LIMIT 1").FirstOrDefaultAsync();

        return facilityType?.Id ?? 1;
    }

    private async Task<Outlet> CreateOutlet(AppDbContext db)
    {
        var business = new Business { Name = $"Business_{Guid.NewGuid()}" };
        db.Business.Add(business);
        await db.SaveChangesAsync(app.Context.CancellationToken);

        var outletType = new OutletType { Name = $"OutletType_{Guid.NewGuid()}" };
        db.OutletType.Add(outletType);
        await db.SaveChangesAsync(app.Context.CancellationToken);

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
        await db.SaveChangesAsync(app.Context.CancellationToken);

        return outlet;
    }
}
