namespace Club.Entities;

public class ContractRate : AuditableEntity
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public int ContractId { get; set; }
    public ContractFacility ContractFacility { get; set; } = default!;
    public required string Description { get; set; }
    public decimal DefaultPrice { get; set; }
    public int? ValidationId { get; set; }
    public Validation? Validation { get; set; }
    public bool CanPayLater { get; set; }
    public bool IsActive { get; set; }
    public ICollection<ContractRateRule> Rules { get; set; } = [];
}
