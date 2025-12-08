using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BookingSystem.Api.Data;
using BookingSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace BookingSystem.Api.Idempotency;

/// <summary>
/// Prevents duplicate operations by caching responses for idempotency keys.
/// When clients retry requests (due to network failures, timeouts, etc.), 
/// this service ensures the same result is returned without re-executing the operation.
/// </summary>
public class IdempotencyService
{
    private readonly AppDbContext _database;

    public IdempotencyService(AppDbContext database) => _database = database;

    /// <summary>
    /// Creates a SHA256 hash of the request body to detect if the same idempotency key
    /// is being reused with different data (which is an error).
    /// </summary>
    public static string ComputeRequestBodyHash(object requestBody)
    {
        var jsonString = JsonSerializer.Serialize(requestBody, new JsonSerializerOptions { WriteIndented = false });
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(jsonString));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    /// <summary>
    /// Checks if this idempotency key was already processed and returns the cached response.
    /// If it's a new key, registers it in the database and returns null (meaning: process the request).
    /// Throws exceptions if the key is being misused (different route or different request body).
    /// </summary>
    public async Task<(int statusCode, string bodyJson)?> TryGetCachedResponseAsync(
        string idempotencyKey, string route, object requestBody, CancellationToken cancelToken)
    {
        var requestHash = ComputeRequestBodyHash(requestBody);
        var existingRecord = await _database.IdempotencyKeys
            .SingleOrDefaultAsync(record => record.Key == idempotencyKey, cancelToken);

        if (existingRecord is null)
        {
            await RegisterNewIdempotencyKey(idempotencyKey, route, requestHash, cancelToken);
            return null;
        }

        ValidateIdempotencyKeyIsUsedCorrectly(existingRecord, route, requestHash);

        return GetCachedResponseIfAvailable(existingRecord);
    }

    private async Task RegisterNewIdempotencyKey(string key, string route, string requestHash, CancellationToken cancelToken)
    {
        _database.IdempotencyKeys.Add(new IdempotencyRecord
        {
            Key = key,
            Route = route,
            RequestHash = requestHash
        });
        await _database.SaveChangesAsync(cancelToken);
    }

    private void ValidateIdempotencyKeyIsUsedCorrectly(IdempotencyRecord record, string route, string requestHash)
    {
        if (!string.Equals(record.Route, route, StringComparison.Ordinal))
            throw new InvalidOperationException("Idempotency key used for different route");

        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
            throw new ArgumentException("Idempotency key reused with different request body");
    }

    private (int statusCode, string bodyJson)? GetCachedResponseIfAvailable(IdempotencyRecord record)
    {
        if (record.ResponseStatusCode.HasValue && record.ResponseBodyJson is not null)
            return (record.ResponseStatusCode.Value, record.ResponseBodyJson);

        return null;
    }

    /// <summary>
    /// Caches the HTTP response for this idempotency key so future duplicate requests
    /// can return the same response without re-executing the operation.
    /// </summary>
    public async Task CacheResponseForIdempotencyKeyAsync(string idempotencyKey, int statusCode, object responseBody, CancellationToken cancelToken)
    {
        var existingRecord = await _database.IdempotencyKeys
            .SingleOrDefaultAsync(record => record.Key == idempotencyKey, cancelToken);
        
        if (existingRecord is null) return;

        existingRecord.ResponseStatusCode = statusCode;
        existingRecord.ResponseBodyJson = JsonSerializer.Serialize(responseBody);
        await _database.SaveChangesAsync(cancelToken);
    }
}
