using Club.Common.Models;

namespace Club.Features.Booking.GetUser;

public class BookingGetUserRequest : QueryModel
{
    /// <summary>
    /// Optional booking hub tab filter: "upcoming" for active future bookings,
    /// "past" for past, cancelled, or expired bookings.
    /// </summary>
    public string? Scope { get; set; }
}
