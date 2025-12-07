namespace BookingSystem.Api.Domain;

public class OutboxMessage {

    public Guid Id {get; set; } = Guid.NewGuid();

    public string AggregateType {get; set; } = "booking";

    public Guid AggregateId {get; set; }

    public string PayloadJson {get; set; } = "{}";
    public string EventType {get; set; } = string.Empty;

    public OutboxStatus Status {get; set; } = OutboxStatus.PENDING;

    public int RetryCount {get; set; } = 0;
    public int Attempts {get; set; } = 0;
    public string? LastError {get; set; }

    public DateTimeOffset CreatedAt {get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt {get; set; } = DateTimeOffset.UtcNow;
}