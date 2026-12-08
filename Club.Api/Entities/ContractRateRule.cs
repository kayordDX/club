namespace Club.Entities;

public class ContractRateRule : AuditableEntity
{
    public int Id { get; set; }
    public int ContractRateId { get; set; }
    public ContractRate ContractRate { get; set; } = default!;
    public int Priority { get; set; }
    public decimal Price { get; set; }
    public DayOfWeek? Weekday { get; set; }
    public TimeOnly? StartTimeFrom { get; set; }
    public TimeOnly? StartTimeBefore { get; set; }
}
