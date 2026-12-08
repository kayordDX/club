namespace Club.Entities;

public class Event : AuditableEntity
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public Facility Facility { get; set; } = default!;
    public required string Name { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public ICollection<Slot> Slots { get; set; } = [];
}
