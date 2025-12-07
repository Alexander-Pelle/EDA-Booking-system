namespace BookingSystem.Api.Domain;

public class IdempotencyRecord
{
    public string Key { get; set; } = string.Empty;

    public string Route { get; set; } = string.Empty;

    public string RequestHash { get; set; } = string.Empty;

    public int? ResponseStatusCode { get; set; }
    public string? ResponseBodyJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
