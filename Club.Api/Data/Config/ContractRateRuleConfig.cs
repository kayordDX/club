using Club.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Club.Data.Config;

public class ContractRateRuleConfig : IEntityTypeConfiguration<ContractRateRule>
{
    public void Configure(EntityTypeBuilder<ContractRateRule> builder)
    {
        builder.HasOne(x => x.ContractRate).WithMany(x => x.Rules).HasForeignKey(x => x.ContractRateId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.ContractRateId, x.Priority }).IsUnique();
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_contract_rate_rule_price", "price >= 0");
            t.HasCheckConstraint("ck_contract_rate_rule_weekday", "weekday IS NULL OR weekday BETWEEN 0 AND 6");
            t.HasCheckConstraint("ck_contract_rate_rule_conditions", "weekday IS NOT NULL OR start_time_from IS NOT NULL");
            t.HasCheckConstraint(
                "ck_contract_rate_rule_time",
                "(start_time_from IS NULL AND start_time_before IS NULL) OR (start_time_from IS NOT NULL AND start_time_before IS NOT NULL AND start_time_from < start_time_before)"
            );
        });
    }
}
