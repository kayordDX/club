using Club.Common.Enums;
using Club.Data;
using Club.Entities;
using Microsoft.EntityFrameworkCore;

namespace IntegrationTests.Fixtures;

/// <summary>
/// Small factories for valid integration-test entity graphs. Defaults use unique names, slugs, and ids
/// so tests sharing the fixture database do not collide. Pass a CancellationToken to async helpers.
/// </summary>
internal static class TestData
{
    private static string Token() => Guid.NewGuid().ToString("N");

    public static User User(
        string? firstName = null,
        string? lastName = null,
        string? email = null,
        string? userName = null,
        Guid? id = null,
        string? phoneNumber = null
    )
    {
        var token = Token();
        var resolvedEmail = email ?? $"user-{token}@example.test";
        return new User
        {
            Id = id ?? Guid.NewGuid(),
            UserName = userName ?? resolvedEmail,
            Email = resolvedEmail,
            PhoneNumber = phoneNumber,
            FirstName = firstName ?? "Test",
            LastName = lastName ?? "User",
            LastSync = DateTime.UtcNow,
        };
    }

    public static Club.Entities.Wallet Wallet(User user, bool isActive = true, string currency = "ZAR") =>
        new()
        {
            Id = Guid.NewGuid(),
            User = user,
            IsActive = isActive,
            Currency = currency,
        };

    public static Business Business(string? name = null) => new() { Name = name ?? $"Business {Token()}" };

    public static OutletType OutletType(string? name = null) => new() { Name = name ?? $"OutletType {Token()}" };

    public static FacilityType FacilityType(string? name = null) => new() { Name = name ?? $"FacilityType {Token()}" };

    public static Outlet Outlet(
        string? name = null,
        string? slug = null,
        string? displayName = null,
        Business? business = null,
        OutletType? outletType = null,
        string? vatNumber = null,
        bool isActive = true
    )
    {
        var resolvedName = name ?? $"Outlet {Token()}";
        return new Outlet
        {
            Name = resolvedName,
            Slug = slug ?? $"outlet-{Token()}",
            DisplayName = displayName ?? resolvedName,
            VatNumber = vatNumber ?? "00000000",
            Business = business ?? Business(),
            OutletType = outletType ?? OutletType(),
            IsActive = isActive,
        };
    }

    public static Facility Facility(Outlet? outlet = null, FacilityType? facilityType = null, string? name = null, bool isActive = true) =>
        new()
        {
            Name = name ?? $"Facility {Token()}",
            Outlet = outlet ?? Outlet(),
            FacilityType = facilityType ?? FacilityType(),
            IsActive = isActive,
        };

    public static Resource Resource(Facility facility, string? name = null, bool isActive = true) =>
        new()
        {
            Name = name ?? $"Resource {Token()}",
            Facility = facility,
            IsActive = isActive,
        };

    public static Slot Slot(Facility facility, Resource? resource = null, DateTime? startDatetime = null, TimeSpan? duration = null, int maxBookings = 1)
    {
        var start = startDatetime ?? DateTime.UtcNow.AddDays(1);
        return new Slot
        {
            Id = Guid.NewGuid(),
            Facility = facility,
            Resource = resource ?? Resource(facility),
            StartDatetime = start,
            EndDatetime = start.Add(duration ?? TimeSpan.FromHours(1)),
            MaxBookings = maxBookings,
        };
    }

    public static Contract Contract(
        string? name = null,
        decimal price = 0,
        bool isPublic = false,
        bool isActive = true,
        int frequency = 12,
        DateTime? startDate = null,
        DateTime? endDate = null
    )
    {
        var start = startDate ?? DateTime.UtcNow.Date;
        return new Contract
        {
            Name = name ?? $"Contract {Token()}",
            Price = price,
            Frequency = frequency,
            StartDate = start,
            EndDate = endDate ?? start.AddYears(1),
            IsActive = isActive,
            IsPublic = isPublic,
        };
    }

    public static SlotContract SlotContract(Slot slot, Contract contract, decimal price = 100m, bool canPayLater = false, string? description = null) =>
        new()
        {
            Slot = slot,
            Contract = contract,
            Price = price,
            CanPayLater = canPayLater,
            Description = description,
        };

    public static Extra Extra(
        Facility facility,
        string? name = null,
        decimal price = 0,
        bool isAvailable = true,
        bool isOnline = true,
        int? outletId = null,
        string? code = null
    ) =>
        new()
        {
            Facility = facility,
            OutletId = outletId ?? (facility.OutletId != 0 ? facility.OutletId : facility.Outlet?.Id ?? 0),
            Name = name ?? $"Extra {Token()}",
            Code = code ?? $"EXTRA_{Token()[..8].ToUpperInvariant()}",
            Price = price,
            IsAvailable = isAvailable,
            IsOnline = isOnline,
        };

    public static Voucher Voucher(
        string? name = null,
        VoucherRedemptionKind redemptionKind = VoucherRedemptionKind.Entitlement,
        string? description = null,
        bool isExtra = false,
        VoucherDiscountMode? discountMode = null,
        decimal? discountValue = null,
        decimal? maxDiscountAmount = null
    ) =>
        new()
        {
            Name = name ?? $"Voucher {Token()}",
            Description = description ?? string.Empty,
            IsExtra = isExtra,
            RedemptionKind = redemptionKind,
            DiscountMode = discountMode,
            DiscountValue = discountValue,
            MaxDiscountAmount = maxDiscountAmount,
        };

    public static VoucherFacility VoucherFacility(Voucher voucher, Facility facility) => new() { Voucher = voucher, Facility = facility };

    public static WalletVoucherGrant WalletGrant(
        Club.Entities.Wallet wallet,
        Voucher voucher,
        decimal amountGranted = 1,
        decimal? amountRemaining = null,
        DateTime? grantedAt = null,
        DateTime? expiryDate = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Wallet = wallet,
            Voucher = voucher,
            AmountGranted = amountGranted,
            AmountRemaining = amountRemaining ?? amountGranted,
            GrantedAt = grantedAt ?? DateTime.UtcNow.AddDays(-1),
            ExpiryDate = expiryDate ?? DateTime.UtcNow.AddMonths(1),
        };

    public static async Task<Facility> CreateFacilityAsync(AppDbContext db, CancellationToken ct, string? name = null, string? outletName = null)
    {
        var facility = Facility(outlet: Outlet(name: outletName), name: name);
        db.Facility.Add(facility);
        await db.SaveChangesAsync(ct);
        return facility;
    }

    public static async Task<Voucher> CreateVoucherAsync(
        AppDbContext db,
        Facility facility,
        CancellationToken ct,
        string? name = null,
        VoucherRedemptionKind redemptionKind = VoucherRedemptionKind.Entitlement,
        bool isExtra = false,
        VoucherDiscountMode? discountMode = null,
        decimal? discountValue = null,
        decimal? maxDiscountAmount = null
    )
    {
        var voucher = Voucher(
            name,
            redemptionKind,
            isExtra: isExtra,
            discountMode: discountMode,
            discountValue: discountValue,
            maxDiscountAmount: maxDiscountAmount
        );
        db.Voucher.Add(voucher);
        db.VoucherFacility.Add(VoucherFacility(voucher, facility));
        await db.SaveChangesAsync(ct);
        return voucher;
    }

    public static async Task<Club.Entities.Wallet> GetOrCreateWalletAsync(AppDbContext db, User user, CancellationToken ct)
    {
        var wallet = await db.Wallet.SingleOrDefaultAsync(x => x.UserId == user.Id, ct);
        if (wallet is not null)
            return wallet;

        wallet = Wallet(user);
        db.Wallet.Add(wallet);
        await db.SaveChangesAsync(ct);
        return wallet;
    }

    public static async Task AssignManagerRoleAsync(AppDbContext db, int facilityId, CancellationToken ct, Guid? userId = null)
    {
        const string normalizedName = "MANAGER";
        var role = await db.Roles.FirstOrDefaultAsync(x => x.NormalizedName == normalizedName, ct);
        if (role is null)
        {
            role = new Role { Name = Club.Constants.Policy.Manager, NormalizedName = normalizedName };
            db.Roles.Add(role);
            await db.SaveChangesAsync(ct);
        }

        var resolvedUserId = userId ?? TestClaims.UserIdGuid;
        if (!await db.UserRoles.AnyAsync(x => x.UserId == resolvedUserId && x.RoleId == role.Id && x.FacilityId == facilityId, ct))
        {
            db.UserRoles.Add(
                new UserRole
                {
                    UserId = resolvedUserId,
                    RoleId = role.Id,
                    FacilityId = facilityId,
                }
            );
            await db.SaveChangesAsync(ct);
        }
    }
}
