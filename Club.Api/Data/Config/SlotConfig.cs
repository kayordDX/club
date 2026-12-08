using Club.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Club.Data.Config;

public class SlotConfig : IEntityTypeConfiguration<Slot>
{
    public void Configure(EntityTypeBuilder<Slot> builder)
    {
        builder.Property(x => x.FacilityId).IsRequired();
        builder.Property(x => x.ResourceId).IsRequired();
        builder.HasOne(x => x.Facility).WithMany(x => x.Slots).HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne(x => x.Resource)
            .WithMany(x => x.Slots)
            .HasForeignKey(x => new { x.ResourceId, x.FacilityId })
            .HasPrincipalKey(x => new { x.Id, x.FacilityId })
            .OnDelete(DeleteBehavior.Restrict);
        builder
            .HasOne(x => x.Event)
            .WithMany(x => x.Slots)
            .HasForeignKey(x => new { x.EventId, x.FacilityId })
            .HasPrincipalKey(x => new { x.Id, x.FacilityId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
