using System.Text.Json;
using Club.Common.Enums;
using Club.Common.Models;
using Club.Data;
using Club.DTO;
using Club.Entities;
using Club.Features.Booking.GetUser;
using IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationTests.Features.Booking;

[Collection("AppFixture collection")]
public class BookingGetUserTests(AppFixture app)
{
    [Fact]
    public async Task GetUserBookings_ScopesUpcomingAndPastAndIncludesHubCardDetails()
    {
        // Arrange
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ct = app.Context.CancellationToken;
        var now = DateTime.UtcNow;

        var business = new Business { Name = $"Business_{Guid.NewGuid()}" };
        var outletType = new OutletType { Name = $"OutletType_{Guid.NewGuid()}" };
        db.Business.Add(business);
        db.OutletType.Add(outletType);
        await db.SaveChangesAsync(ct);

        var outlet = new Outlet
        {
            Name = $"Riverside Padel {Guid.NewGuid():N}",
            Slug = $"riverside-{Guid.NewGuid():N}",
            Business = business,
            BusinessId = business.Id,
            VatNumber = "00000000",
            DisplayName = "Riverside Padel",
            OutletType = outletType,
            OutletTypeId = outletType.Id,
            IsActive = true,
        };
        db.Outlet.Add(outlet);
        await db.SaveChangesAsync(ct);

        await db.Database.ExecuteSqlRawAsync("INSERT INTO facility_type (name) VALUES ({0}) ON CONFLICT DO NOTHING", [$"FacilityType_{Guid.NewGuid()}"], ct);
        var facilityTypeId = (await db.Database.SqlQueryRaw<FacilityType>("SELECT id, name FROM facility_type ORDER BY id DESC LIMIT 1").FirstAsync(ct)).Id;

        var facility = new Facility
        {
            Name = "Centre Court",
            Outlet = outlet,
            OutletId = outlet.Id,
            FacilityTypeId = facilityTypeId,
            IsActive = true,
        };
        db.Facility.Add(facility);
        await db.SaveChangesAsync(ct);

        var resource = new Resource
        {
            Name = "Court 3",
            Facility = facility,
            FacilityId = facility.Id,
            IsActive = true,
        };
        db.Resource.Add(resource);
        await db.SaveChangesAsync(ct);

        var contract = new Contract
        {
            Name = $"Public {Guid.NewGuid():N}",
            IsPublic = true,
            IsActive = true,
        };
        db.Contract.Add(contract);
        await db.SaveChangesAsync(ct);

        Club.Entities.Slot CreateSlot(DateTime start) =>
            new()
            {
                Id = Guid.NewGuid(),
                FacilityId = facility.Id,
                ResourceId = resource.Id,
                Resource = resource,
                StartDatetime = start,
                EndDatetime = start.AddHours(1),
                MaxBookings = 4,
            };

        var futureSlot = CreateSlot(now.AddDays(2));
        var pastSlot = CreateSlot(now.AddDays(-2));
        var cancelledSlot = CreateSlot(now.AddDays(3));
        var expiredSlot = CreateSlot(now.AddDays(4));
        db.Slot.AddRange(futureSlot, pastSlot, cancelledSlot, expiredSlot);
        await db.SaveChangesAsync(ct);

        Club.Entities.SlotContract CreateSlotContract(Club.Entities.Slot slot) =>
            new()
            {
                SlotId = slot.Id,
                Slot = slot,
                ContractId = contract.Id,
                Contract = contract,
                Price = 200m,
                CanPayLater = false,
            };

        var futureContract = CreateSlotContract(futureSlot);
        var pastContract = CreateSlotContract(pastSlot);
        var cancelledContract = CreateSlotContract(cancelledSlot);
        var expiredContract = CreateSlotContract(expiredSlot);
        db.SlotContract.AddRange(futureContract, pastContract, cancelledContract, expiredContract);
        await db.SaveChangesAsync(ct);

        Club.Entities.Booking CreateBooking(Club.Entities.SlotContract slotContract, BookingStatusEnum status, DateTime expiresAt, params string[] players)
        {
            var booking = new Club.Entities.Booking
            {
                FacilityId = facility.Id,
                UserId = TestClaims.UserIdGuid,
                BookingStatusId = (int)status,
                BookingStatusDate = now,
                ExpiresAt = expiresAt,
                AmountOutstanding = 150m,
                AmountPaid = 50m,
                IsPaid = false,
            };
            booking.SlotContractBookings = players
                .Select(
                    (name, index) =>
                        new SlotContractBooking
                        {
                            SlotContract = slotContract,
                            SlotContractId = slotContract.Id,
                            Booking = booking,
                            Name = name,
                            Email = $"player{index}@example.com",
                            Cellphone = "0820000000",
                        }
                )
                .ToList();
            return booking;
        }

        var futureBooking = CreateBooking(futureContract, BookingStatusEnum.Confirmed, now.AddHours(1), "Jane Smith", "John Doe");
        var pastBooking = CreateBooking(pastContract, BookingStatusEnum.Confirmed, now.AddHours(1), "Past Player");
        var cancelledBooking = CreateBooking(cancelledContract, BookingStatusEnum.Cancelled, now.AddHours(1), "Cancelled Player");
        var expiredBooking = CreateBooking(expiredContract, BookingStatusEnum.Pending, now.AddMinutes(-5), "Expired Player");
        db.Booking.AddRange(futureBooking, pastBooking, cancelledBooking, expiredBooking);
        await db.SaveChangesAsync(ct);

        async Task<(int[] Ids, JsonElement? Card)> FetchBookingsAsync(string scope, int? targetId)
        {
            var ids = new List<int>();
            JsonElement? card = null;
            for (var page = 1; ; page++)
            {
                var (response, _) = await app.Client.GETAsync<Endpoint, BookingGetUserRequest, PaginatedList<BookingSummaryDTO>>(
                    new BookingGetUserRequest
                    {
                        Scope = scope,
                        Page = page,
                        PageSize = 100,
                    }
                );
                response.IsSuccessStatusCode.ShouldBeTrue();
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                foreach (var item in document.RootElement.GetProperty("items").EnumerateArray())
                {
                    var id = item.GetProperty("id").GetInt32();
                    ids.Add(id);
                    if (id == targetId)
                        card = item.Clone();
                }
                if (!document.RootElement.GetProperty("hasNextPage").GetBoolean())
                    return (ids.ToArray(), card);
            }
        }

        // Act
        var (upcomingIds, upcomingCard) = await FetchBookingsAsync("upcoming", futureBooking.Id);
        var (pastIds, _) = await FetchBookingsAsync("past", null);

        // Assert - parse the JSON directly because PaginatedList<T> has no parameterless constructor.
        upcomingIds.ShouldContain(futureBooking.Id);
        upcomingIds.ShouldNotContain(pastBooking.Id);
        upcomingIds.ShouldNotContain(cancelledBooking.Id);
        upcomingIds.ShouldNotContain(expiredBooking.Id);
        upcomingCard.ShouldNotBeNull();
        upcomingCard.Value.GetProperty("outletName").GetString().ShouldBe(outlet.Name);
        upcomingCard.Value.GetProperty("outletSlug").GetString().ShouldBe(outlet.Slug);
        upcomingCard.Value.GetProperty("facilityId").GetInt32().ShouldBe(facility.Id);
        upcomingCard.Value.GetProperty("facilityName").GetString().ShouldBe(facility.Name);
        upcomingCard.Value.GetProperty("resourceName").GetString().ShouldBe(resource.Name);
        upcomingCard.Value.GetProperty("slotId").GetString().ShouldBe(futureSlot.Id.ToString());
        upcomingCard.Value.GetProperty("playerNames").EnumerateArray().Select(name => name.GetString()).ShouldBe(["Jane Smith", "John Doe"]);

        pastIds.ShouldContain(pastBooking.Id);
        pastIds.ShouldContain(cancelledBooking.Id);
        pastIds.ShouldContain(expiredBooking.Id);
        pastIds.ShouldNotContain(futureBooking.Id);
    }
}
