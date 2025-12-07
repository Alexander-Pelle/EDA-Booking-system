namespace BookingSystem.Api.Contracts;

public record BookingCreateRequest(
    Guid ResourceId,
    string CustomerName,
    string? CustomerEmail,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt
);

public record BookingResponse(
    Guid Id,
    Guid ResourceId,
    string CustomerName,
    string? CustomerEmail,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    string Status,
    DateTimeOffset CreatedAt
);

public record BookingEventResponse(
    Guid Id,
    string Type,
    string PayloadJson,
    DateTimeOffset CreatedAt
);
