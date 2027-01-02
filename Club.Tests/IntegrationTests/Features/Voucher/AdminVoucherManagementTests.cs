using System.Net;
using Club.Common.Enums;
using Club.Data;
using Club.DTO;
using Club.Entities;
using Club.Features.Admin.Voucher.Delete;
using Club.Features.Admin.Voucher.GetAll;
using Club.Features.Admin.Voucher.Update;
using IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using DeleteEndpoint = Club.Features.Admin.Voucher.Delete.Endpoint;
using GetAllEndpoint = Club.Features.Admin.Voucher.GetAll.Endpoint;
using UpdateEndpoint = Club.Features.Admin.Voucher.Update.Endpoint;

namespace IntegrationTests.Features.Vouchers;

[Collection("AppFixture collection")]
public class AdminVoucherManagementTests(AppFixture app)
{
    [Fact]
    public async Task Update_UnusedVoucherChangesAllFields_AndInUseVoucherAllowsOnlyMetadata()
    {
        var ct = app.Context.CancellationToken;
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var facility = await TestData.CreateFacilityAsync(db, ct, name: "Voucher facility");
        var facilityId = facility.Id;
        await TestData.AssignManagerRoleAsync(db, facilityId, ct);
        var voucher = await TestData.CreateVoucherAsync(
            db,
            facility,
            ct,
            name: $"Voucher {Guid.NewGuid()}",
            redemptionKind: VoucherRedemptionKind.Discount,
            discountMode: VoucherDiscountMode.Percentage,
            discountValue: 25
        );
        var response = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(facilityId, voucher.Id, "Updated", true));
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var saved = await db.Voucher.SingleAsync(x => x.Id == voucher.Id, ct);
        await db.Entry(saved).ReloadAsync(ct);
        saved.Name.ShouldBe("Updated");
        saved.IsExtra.ShouldBeTrue();
        saved.DiscountValue.ShouldBe(25m);

        var user = await db.Users.SingleAsync(x => x.Id == TestClaims.UserIdGuid, ct);
        var wallet = await TestData.GetOrCreateWalletAsync(db, user, ct);
        db.WalletVoucherGrant.Add(
            TestData.WalletGrant(
                wallet,
                saved,
                amountGranted: 1,
                amountRemaining: 0,
                grantedAt: DateTime.UtcNow.AddDays(-10),
                expiryDate: DateTime.UtcNow.AddDays(-1)
            )
        );
        await db.SaveChangesAsync(ct);
        var metadata = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(facilityId, voucher.Id, "Metadata", true));
        metadata.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await db.Voucher.AsNoTracking().SingleAsync(x => x.Id == voucher.Id, ct)).Name.ShouldBe("Metadata");
        var conflicting = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(facilityId, voucher.Id, "Must not persist", false, 30));
        conflicting.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await db.Voucher.AsNoTracking().SingleAsync(x => x.Id == voucher.Id, ct)).DiscountValue.ShouldBe(25m);
        (await db.Voucher.AsNoTracking().SingleAsync(x => x.Id == voucher.Id, ct)).Name.ShouldBe("Metadata");
    }

    [Fact]
    public async Task Delete_UnusedVoucherRemovesLink_ButIssuedAndContractLinkedVouchersConflict()
    {
        var ct = app.Context.CancellationToken;
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var facility = await TestData.CreateFacilityAsync(db, ct, name: "Voucher facility");
        var facilityId = facility.Id;
        await TestData.AssignManagerRoleAsync(db, facilityId, ct);
        var removable = await TestData.CreateVoucherAsync(
            db,
            facility,
            ct,
            name: $"Voucher {Guid.NewGuid()}",
            redemptionKind: VoucherRedemptionKind.Discount,
            discountMode: VoucherDiscountMode.Percentage,
            discountValue: 25
        );
        var delete = await app.Client.DELETEAsync<DeleteEndpoint, AdminVoucherDeleteRequest>(new() { FacilityId = facilityId, Id = removable.Id });
        delete.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await db.Voucher.AnyAsync(x => x.Id == removable.Id, ct)).ShouldBeFalse();
        (await db.VoucherFacility.AnyAsync(x => x.VoucherId == removable.Id, ct)).ShouldBeFalse();

        var issued = await TestData.CreateVoucherAsync(
            db,
            facility,
            ct,
            name: $"Voucher {Guid.NewGuid()}",
            redemptionKind: VoucherRedemptionKind.Discount,
            discountMode: VoucherDiscountMode.Percentage,
            discountValue: 25
        );
        var user = await db.Users.SingleAsync(x => x.Id == TestClaims.UserIdGuid, ct);
        db.WalletVoucherGrant.Add(
            TestData.WalletGrant(
                await TestData.GetOrCreateWalletAsync(db, user, ct),
                issued,
                amountGranted: 1,
                amountRemaining: 0,
                grantedAt: DateTime.UtcNow.AddDays(-10),
                expiryDate: DateTime.UtcNow.AddDays(-1)
            )
        );
        await db.SaveChangesAsync(ct);
        var issuedDelete = await app.Client.DELETEAsync<DeleteEndpoint, AdminVoucherDeleteRequest>(new() { FacilityId = facilityId, Id = issued.Id });
        issuedDelete.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await db.Voucher.AnyAsync(x => x.Id == issued.Id, ct)).ShouldBeTrue();

        var contracted = await TestData.CreateVoucherAsync(
            db,
            facility,
            ct,
            name: $"Voucher {Guid.NewGuid()}",
            redemptionKind: VoucherRedemptionKind.Discount,
            discountMode: VoucherDiscountMode.Percentage,
            discountValue: 25
        );
        var contract = TestData.Contract(name: $"Voucher contract {Guid.NewGuid()}", price: 1, startDate: DateTime.UtcNow, endDate: DateTime.UtcNow.AddDays(1));
        db.ContractVoucher.Add(
            new ContractVoucher
            {
                Contract = contract,
                Voucher = contracted,
                Amount = 1,
            }
        );
        await db.SaveChangesAsync(ct);
        var contractDelete = await app.Client.DELETEAsync<DeleteEndpoint, AdminVoucherDeleteRequest>(new() { FacilityId = facilityId, Id = contracted.Id });
        contractDelete.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await db.Voucher.AnyAsync(x => x.Id == contracted.Id, ct)).ShouldBeTrue();
        (await db.ContractVoucher.AnyAsync(x => x.VoucherId == contracted.Id, ct)).ShouldBeTrue();

        var metadata = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(facilityId, contracted.Id, "Contract metadata"));
        metadata.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var benefitChange = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(facilityId, contracted.Id, "Not saved", discount: 50));
        benefitChange.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await db.Voucher.AsNoTracking().SingleAsync(x => x.Id == contracted.Id, ct)).Name.ShouldBe("Contract metadata");

        var (_, listed) = await app.Client.GETAsync<GetAllEndpoint, AdminVoucherGetAllRequest, List<AdminVoucherDTO>>(new() { FacilityId = facilityId });
        listed.ShouldNotBeNull();
        listed.Single(x => x.Id == issued.Id).IsInUse.ShouldBeTrue();
        listed.Single(x => x.Id == contracted.Id).IsInUse.ShouldBeTrue();
    }

    [Fact]
    public async Task Management_IsFacilityScopedAndRejectsSharedVouchersAndInvalidDefinitions()
    {
        var ct = app.Context.CancellationToken;
        await using var scope = app.Server.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var facility = await TestData.CreateFacilityAsync(db, ct, name: "Voucher facility");
        var other = await TestData.CreateFacilityAsync(db, ct, name: "Voucher facility");
        var facilityId = facility.Id;
        var otherId = other.Id;
        await TestData.AssignManagerRoleAsync(db, facilityId, ct);
        var voucher = await TestData.CreateVoucherAsync(
            db,
            facility,
            ct,
            name: $"Voucher {Guid.NewGuid()}",
            redemptionKind: VoucherRedemptionKind.Discount,
            discountMode: VoucherDiscountMode.Percentage,
            discountValue: 25
        );
        var unauthorized = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(otherId, voucher.Id, "Denied"));
        unauthorized.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var unauthorizedDelete = await app.Client.DELETEAsync<DeleteEndpoint, AdminVoucherDeleteRequest>(new() { FacilityId = otherId, Id = voucher.Id });
        unauthorizedDelete.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await TestData.AssignManagerRoleAsync(db, otherId, ct);
        var wrongScopeUpdate = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(otherId, voucher.Id, "Wrong scope"));
        wrongScopeUpdate.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var wrongScopeDelete = await app.Client.DELETEAsync<DeleteEndpoint, AdminVoucherDeleteRequest>(new() { FacilityId = otherId, Id = voucher.Id });
        wrongScopeDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var notFound = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(facilityId, int.MaxValue, "Missing"));
        notFound.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var shared = await TestData.CreateVoucherAsync(
            db,
            facility,
            ct,
            name: $"Voucher {Guid.NewGuid()}",
            redemptionKind: VoucherRedemptionKind.Discount,
            discountMode: VoucherDiscountMode.Percentage,
            discountValue: 25
        );
        db.VoucherFacility.Add(TestData.VoucherFacility(shared, other));
        await db.SaveChangesAsync(ct);
        var sharedUpdate = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(Request(facilityId, shared.Id, "Nope"));
        sharedUpdate.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var sharedDelete = await app.Client.DELETEAsync<DeleteEndpoint, AdminVoucherDeleteRequest>(new() { FacilityId = facilityId, Id = shared.Id });
        sharedDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await db.Voucher.AnyAsync(x => x.Id == shared.Id, ct)).ShouldBeTrue();

        var invalid = Request(facilityId, voucher.Id, "Invalid");
        invalid.DiscountValue = 101;
        var invalidResponse = await app.Client.PUTAsync<UpdateEndpoint, AdminVoucherUpdateRequest>(invalid);
        invalidResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await db.Voucher.AsNoTracking().SingleAsync(x => x.Id == voucher.Id, ct)).Name.ShouldBe(voucher.Name);
    }

    private static AdminVoucherUpdateRequest Request(int facilityId, int id, string name, bool isExtra = false, decimal discount = 25) =>
        new()
        {
            FacilityId = facilityId,
            Id = id,
            Name = name,
            Description = "Changed",
            IsExtra = isExtra,
            RedemptionKind = VoucherRedemptionKind.Discount,
            DiscountMode = VoucherDiscountMode.Percentage,
            DiscountValue = discount,
        };
}
