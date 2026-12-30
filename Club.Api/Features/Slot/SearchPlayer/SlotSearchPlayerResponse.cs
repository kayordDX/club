using Club.Features.Slot.GetContracts;

namespace Club.Features.Slot.SearchPlayer;

public class SlotSearchPlayerResponse
{
    public required Guid UserId { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public List<SlotGetContractsResponse> Contracts { get; set; } = [];
}
