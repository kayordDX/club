using Club.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Club.Data.Config;

public class ContractRateConfig : IEntityTypeConfiguration<ContractRate>
{
    public void Configure(EntityTypeBuilder<ContractRate> builder)
    {
        builder.Property(x => x.Description).HasMaxLength(250).IsRequired();
        builder.ToTable(t => t.HasCheckConstraint("ck_contract_rate_default_price", "default_price >= 0"));
        builder.HasOne(x => x.ContractFacility).WithMany().HasForeignKey(x => new { x.ContractId, x.FacilityId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Validation).WithMany().HasForeignKey(x => x.ValidationId).OnDelete(DeleteBehavior.Restrict);
    }
}
