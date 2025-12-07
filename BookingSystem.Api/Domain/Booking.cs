using System.ComponentModel.DataAnnotations;

namespace BookingSystem.Api.Domain;

public class Booking {
    public Guid Id {get; set; } = Guid.NewGuid();
    
    [Required]
    public Guid ResourceId {get; set;}


    [Required, MaxLength(200)]
    public string CustomerName {get; set;} = string.Empty;
    [MaxLength(100)]
    public string? CustomerEmail {get; set;}

    public DateTimeOffset StartAt {get; set;}

    public DateTimeOffset EndAt {get; set;}

    public BookingStatus Status {get; set;} = BookingStatus.PENDING;

    public DateTimeOffset CreatedAt {get; set;} = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt {get; set;} = DateTimeOffset.UtcNow;

    public List<BookingEvent> Events {get; set;} = new List<BookingEvent>();
}