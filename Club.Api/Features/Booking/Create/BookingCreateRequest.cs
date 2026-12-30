namespace Club.Features.Booking.Create;

public class BookingCreateRequest
{
    public List<BookingRequest> Bookings { get; set; } = [];
    public List<BookingExtraRequest> Extras { get; set; } = [];
}

public class BookingRequest
{
    public Guid SlotId { get; set; }
    public int SlotContractId { get; set; }
    public Guid? UserId { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Cellphone { get; set; }
}

public class BookingExtraRequest
{
    public int ExtraId { get; set; }
    public int Amount { get; set; } = 1;
}
