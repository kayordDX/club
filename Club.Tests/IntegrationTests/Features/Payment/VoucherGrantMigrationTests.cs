using Club.Common.Enums;
using Club.Data;
using Club.Entities;
using IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;

namespace IntegrationTests.Features.Payment;

[Collection("AppFixture collection")]
public class VoucherGrantMigrationTests(AppFixture app)
{
    [Fact]
    public async Task Migration_BackfillsKnownProvenance_WithoutChangingGrantBalancesOrDates()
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
        await migrator.MigrateAsync("20260929200113_AddPaymentVoucherLedger", ct);
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = "legacy",
            FirstName = "Legacy",
            LastName = "Owner",
            LastSync = DateTime.UtcNow,
        };
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "user" (id, user_name, first_name, last_name, last_sync, access_failed_count, email_confirmed,
                lockout_enabled, phone_number_confirmed, two_factor_enabled)
            VALUES ({user.Id}, {user.UserName}, {user.FirstName}, {user.LastName}, {user.LastSync}, {0}, {false}, {false}, {false}, {false})
            """,
            ct
        );
        db.Users.Attach(user);
        var wallet = new Wallet { Id = Guid.NewGuid(), User = user };
        var voucher = new Voucher { Name = "Legacy credit", RedemptionKind = VoucherRedemptionKind.Credit };
        var membership = new UserContract
        {
            Contract = new Contract { Name = "Legacy contract" },
            User = user,
            StartDate = DateTime.UtcNow.AddMonths(-1),
            IsActive = false,
            EndDate = DateTime.UtcNow.AddDays(-1),
        };
        db.Wallet.Add(wallet);
        db.Voucher.Add(voucher);
        db.UserContract.Add(membership);
        await db.SaveChangesAsync(ct);
        var id = Guid.NewGuid();
        var grantedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var expiry = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO wallet_voucher_grant (id, wallet_id, voucher_id, user_contract_id, amount_granted, amount_remaining, granted_at, expiry_date)
            VALUES ({id}, {wallet.Id}, {voucher.Id}, {membership.Id}, {500m}, {123.45m}, {grantedAt}, {expiry})
            """,
            ct
        );
        var payment = new Club.Entities.Payment
        {
            PaymentStatus = new PaymentStatus { Name = "Legacy settled" },
            PaymentType = await db.Set<PaymentType>().SingleAsync(x => x.Id == (int)PaymentTypeEnum.Voucher, ct),
            PaymentStatusDate = grantedAt,
            Amount = 376.55m,
            TransactionId = "legacy-voucher-payment",
            ProviderName = "voucher",
            ProviderReference = id.ToString(),
        };
        var bookingStatus = new BookingStatus { Name = "Legacy pending" };
        db.BookingStatus.Add(bookingStatus);
        await db.SaveChangesAsync(ct);
        const int bookingId = 12345;
        // Seed the old schema directly: the current Booking model includes facility_id.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO booking (id, user_id, booking_status_id, booking_status_date, amount_paid, amount_outstanding, expires_at, is_paid, created)
            VALUES ({bookingId}, {user.Id}, {bookingStatus.Id}, {grantedAt}, {376.55m}, {23.45m}, {expiry}, false, {grantedAt})
            """,
            ct
        );
        db.PaymentBooking.Add(new PaymentBooking { BookingId = bookingId, Payment = payment });
        await db.SaveChangesAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO payment_voucher (payment_id, wallet_voucher_grant_id, units)
            VALUES ({payment.Id}, {id}, {376.55m})
            """,
            ct
        );
        await migrator.MigrateAsync(cancellationToken: ct);
        var grant = await db.WalletVoucherGrant.AsNoTracking().SingleAsync(ct);
        grant.Id.ShouldBe(id);
        grant.AmountGranted.ShouldBe(500m);
        grant.AmountRemaining.ShouldBe(123.45m);
        grant.GrantedAt.ShouldBe(grantedAt);
        grant.ExpiryDate.ShouldBe(expiry);
        var audit = await db.WalletVoucherGrantAudit.AsNoTracking().SingleAsync(ct);
        audit.WalletVoucherGrantId.ShouldBe(id);
        audit.SourceType.ShouldBe(WalletVoucherGrantSource.Contract);
        audit.SourceUserContractId.ShouldBe(membership.Id);
        audit.Action.ShouldBe(WalletVoucherGrantAction.Issued);
        audit.Timestamp.ShouldBe(grantedAt);
        audit.AssigningUserId.ShouldBeNull();
        audit.Reason.ShouldBeNull();
        audit.Reference.ShouldBeNull();
        var redemption = await db.PaymentVoucher.AsNoTracking().Include(x => x.Payment).SingleAsync(ct);
        redemption.WalletVoucherGrantId.ShouldBe(id);
        redemption.Units.ShouldBe(376.55m);
        redemption.Payment.Amount.ShouldBe(376.55m);
        redemption.Payment.TransactionId.ShouldBe("legacy-voucher-payment");
        (await db.PaymentBooking.AsNoTracking().SingleAsync(ct)).BookingId.ShouldBe(bookingId);
        var preservedBooking = await db.Booking.AsNoTracking().SingleAsync(ct);
        preservedBooking.AmountPaid.ShouldBe(376.55m);
        preservedBooking.AmountOutstanding.ShouldBe(23.45m);
        db.UserContract.Remove(membership);
        await db.SaveChangesAsync(ct);
        (await db.WalletVoucherGrantAudit.AsNoTracking().SingleAsync(ct)).SourceUserContractId.ShouldBe(membership.Id);
        (
            await db
                .Database.SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'wallet_voucher_grant' AND column_name = 'user_contract_id'"
                )
                .SingleAsync(ct)
        ).ShouldBe(0);
    }
}
