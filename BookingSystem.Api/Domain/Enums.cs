namespace BookingSystem.Api.Domain;


public enum BookingStatus {
    PENDING = 0,
    CONFIRMED = 1,
    CANCELLED = 2,
}

public enum OutboxStatus {
    PENDING = 0,
    SENT = 1,
    FAILED = 2
}