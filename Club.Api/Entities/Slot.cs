namespace Club.Entities;

public class Slot : AuditableEntity
{
    public Guid Id { get; set; }
    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = default!;
    public int FacilityId { get; set; }
    public Facility Facility { get; set; } = default!;
    public int? EventId { get; set; }
    public Event? Event { get; set; }
    public required DateTime StartDatetime { get; set; }
    public DateTime? EndDatetime { get; set; }
    public int MaxBookings { get; set; } = 1;
    public ICollection<SlotContract> SlotContracts { get; set; } = [];
    public ICollection<ExtraBooking> ExtraBookings { get; set; } = [];
}
