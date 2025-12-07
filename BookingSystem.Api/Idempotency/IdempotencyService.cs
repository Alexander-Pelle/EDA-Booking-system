using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookingSystem.Api.Data;
using BookingSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace BookingSystem.Api.Idempotency;

public class IdempotencyService
{
    private readonly AppDbContext _db;

    public IdempotencyService(AppDbContext db) => _db = db;

    public static string HashBody(object body)
    {
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions { WriteIndented = false });
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public async Task<(int statusCode, string bodyJson)?> TryGetCachedResponseAsync(
        string key, string route, object body, CancellationToken ct)
    {
        var reqHash = HashBody(body);
        var record = await _db.IdempotencyKeys.SingleOrDefaultAsync(x => x.Key == key, ct);

        if (record is null)
        {
            _db.IdempotencyKeys.Add(new IdempotencyRecord
            {
                Key = key,
                Route = route,
                RequestHash = reqHash
            });
            await _db.SaveChangesAsync(ct);
            return null;
        }

        if (!string.Equals(record.Route, route, StringComparison.Ordinal))
            throw new InvalidOperationException("Idempotency key used for different route");

        if (!string.Equals(record.RequestHash, reqHash, StringComparison.Ordinal))
            throw new ArgumentException("Idempotency key reused with different request body");

        if (record.ResponseStatusCode.HasValue && record.ResponseBodyJson is not null)
            return (record.ResponseStatusCode.Value, record.ResponseBodyJson);

        return null;
    }

    public async Task StoreResponseAsync(string key, int statusCode, object response, CancellationToken ct)
    {
        var record = await _db.IdempotencyKeys.SingleOrDefaultAsync(x => x.Key == key, ct);
        if (record is null) return;

        record.ResponseStatusCode = statusCode;
        record.ResponseBodyJson = JsonSerializer.Serialize(response);
        await _db.SaveChangesAsync(ct);
    }
}
