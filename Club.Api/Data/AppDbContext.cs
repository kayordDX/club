using System.Reflection;
using Club.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Club.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options, IHttpContextAccessor httpContextAccessor)
    : IdentityDbContext<User, Role, Guid, IdentityUserClaim<Guid>, UserRole, IdentityUserLogin<Guid>, IdentityRoleClaim<Guid>, IdentityUserToken<Guid>>(options)
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }

    public DbSet<Booking> Booking => Set<Booking>();
    public DbSet<BookingAction> BookingAction => Set<BookingAction>();
    public DbSet<BookingItem> BookingItem => Set<BookingItem>();
    public DbSet<BookingStatus> BookingStatus => Set<BookingStatus>();
    public DbSet<Business> Business => Set<Business>();
    public DbSet<Contract> Contract => Set<Contract>();
    public DbSet<ContractFacility> ContractFacility => Set<ContractFacility>();
    public DbSet<ContractRate> ContractRate => Set<ContractRate>();
    public DbSet<ContractRateRule> ContractRateRule => Set<ContractRateRule>();
    public DbSet<ContractVoucher> ContractVoucher => Set<ContractVoucher>();
    public DbSet<EmailLog> EmailLog => Set<EmailLog>();
    public DbSet<Event> Event => Set<Event>();
    public DbSet<Extra> Extra => Set<Extra>();
    public DbSet<ExtraBooking> ExtraBooking => Set<ExtraBooking>();
    public DbSet<Facility> Facility => Set<Facility>();
    public DbSet<Outlet> Outlet => Set<Outlet>();
    public DbSet<OutletType> OutletType => Set<OutletType>();
    public DbSet<Payment> Payment => Set<Payment>();
    public DbSet<PaymentBooking> PaymentBooking => Set<PaymentBooking>();
    public DbSet<PaymentLog> PaymentLog => Set<PaymentLog>();
    public DbSet<PaymentProviderConfig> PaymentProviderConfig => Set<PaymentProviderConfig>();
    public DbSet<PaymentStatus> PaymentStatus => Set<PaymentStatus>();
    public DbSet<PaymentType> PaymentType => Set<PaymentType>();
    public DbSet<PaymentVoucher> PaymentVoucher => Set<PaymentVoucher>();
    public DbSet<Resource> Resource => Set<Resource>();
    public DbSet<Slot> Slot => Set<Slot>();
    public DbSet<SlotContract> SlotContract => Set<SlotContract>();
    public DbSet<SlotContractBooking> SlotContractBooking => Set<SlotContractBooking>();
    public DbSet<SlotConfig> SlotConfig => Set<SlotConfig>();
    public DbSet<SlotConfigType> SlotConfigType => Set<SlotConfigType>();
    public DbSet<UserContract> UserContract => Set<UserContract>();
    public DbSet<Validation> Validation => Set<Validation>();
    public DbSet<Voucher> Voucher => Set<Voucher>();
    public DbSet<VoucherFacility> VoucherFacility => Set<VoucherFacility>();
    public DbSet<Wallet> Wallet => Set<Wallet>();
    public DbSet<WalletBalance> WalletBalance => Set<WalletBalance>();
    public DbSet<WalletTransaction> WalletTransaction => Set<WalletTransaction>();
    public DbSet<WalletTransactionStatus> WalletTransactionStatus => Set<WalletTransactionStatus>();
    public DbSet<WalletTransactionType> WalletTransactionType => Set<WalletTransactionType>();
    public DbSet<WalletVoucherGrant> WalletVoucherGrant => Set<WalletVoucherGrant>();
    public DbSet<WalletVoucherGrantAudit> WalletVoucherGrantAudit => Set<WalletVoucherGrantAudit>();

    private void ValidateGrantAudits()
    {
        if (ChangeTracker.Entries<WalletVoucherGrantAudit>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Voucher grant audits are append-only.");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateGrantAudits();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = new CancellationToken())
    {
        ValidateGrantAudits();
        var userId = _httpContextAccessor.HttpContext?.User?.GetUserId();
        foreach (Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry<AuditableEntity> entry in ChangeTracker.Entries<AuditableEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.Created = DateTime.UtcNow;
                    entry.Entity.CreatedBy = userId;
                    break;

                case EntityState.Modified:
                    entry.Entity.LastModified = DateTime.UtcNow;
                    entry.Entity.LastModifiedBy = userId;
                    break;
            }
        }
        int returnValue = await base.SaveChangesAsync(ct);
        return returnValue;
    }
}
