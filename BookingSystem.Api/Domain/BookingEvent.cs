namespace BookingSystem.Api.Domain;

public class BookingEvent {

    public Guid Id {get; set; } = Guid.NewGuid();

    public Guid BookingId {get; set; }
    public Booking Booking {get; set; } = null!;

    public string Type {get; set; } = string.Empty;

    public string PayloadJson {get; set; } = "{}";

    public DateTimeOffset CreatedAt {get; set; } = DateTimeOffset.UtcNow;
}