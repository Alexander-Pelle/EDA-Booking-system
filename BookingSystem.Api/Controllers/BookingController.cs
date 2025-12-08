using BookingSystem.Api.Contracts;
using BookingSystem.Api.Idempotency;
using BookingSystem.Api.Services;
using BookingSystem.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookingSystem.Api.Controllers;

/// <summary>
/// API controller for managing bookings.
/// Implements idempotency for safe retries and publishes events via the Outbox pattern.
/// </summary>
[ApiController]
[Route("bookings")]
public class BookingsController : ControllerBase
{
    private readonly BookingService _service;      // Business logic for booking operations
    private readonly IdempotencyService _idem;     // Prevents duplicate operations from retries
    private readonly AppDbContext _db;             // Direct database access for queries

    public BookingsController(BookingService service, IdempotencyService idem, AppDbContext db)
    {
        _service = service;
        _idem = idem;
        _db = db;
    }

    /// <summary>
    /// Creates a new booking. This operation is idempotent - the same idempotency key
    /// will always return the same result without creating duplicate bookings.
    /// </summary>
    /// <param name="req">Booking details (resource, customer, dates)</param>
    /// <param name="idempotencyKey">Unique key to prevent duplicate bookings on retries</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>201 Created with booking details, or cached response if duplicate request</returns>
    [HttpPost]
    public async Task<ActionResult<BookingResponse>> Create(
        [FromBody] BookingCreateRequest req,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var route = "POST /bookings";

        // IDEMPOTENCY CHECK: If this exact request was already processed, return the cached response
        // This prevents duplicate bookings when clients retry failed requests
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            try
            {
                var cached = await _idem.TryGetCachedResponseAsync(idempotencyKey, route, req, ct);
                if (cached is not null)
                    return StatusCode(cached.Value.statusCode, System.Text.Json.JsonSerializer.Deserialize<BookingResponse>(cached.Value.bodyJson));
            }
            catch (ArgumentException)
            {
                // Same key used with different request body - client error
                return Conflict("Idempotency key reused with different request body");
            }
            catch (InvalidOperationException)
            {
                // Same key used for different endpoint - client error
                return Conflict("Idempotency key used for different route");
            }
        }

        // Process the booking creation
        try
        {
            // Validates dates, creates booking, stores event in outbox
            var booking = await _service.CreateBooking(req, ct);

            // Maps domain entity to API response DTO
            var response = new BookingResponse(
                booking.Id, booking.ResourceId, booking.CustomerName, booking.CustomerEmail,
                booking.StartAt, booking.EndAt, booking.Status.ToString(), booking.CreatedAt
            );

            // Caches the response for future duplicate requests
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
                await _idem.CacheResponseForIdempotencyKeyAsync(idempotencyKey, 201, response, ct);

            // Return 201 Created with Location header pointing to the timeline endpoint
            return CreatedAtAction(nameof(GetTimeline), new { bookingId = booking.Id }, response);
        }
        // PostgreSQL exclusion constraint violation (time slot overlap for same resource)
        // This can happen with concurrent requests for the same time slot
        catch (DbUpdateException exception) when ( 
            (exception.InnerException is PostgresException postgresException 
            && postgresException.SqlState == "23P01")
        ){
            
            return Conflict("Time slot already booked");
        }
        // Business rule violation (e.g., EndAt before StartAt)
        catch (ArgumentException exception)
        {
            
            return UnprocessableEntity(exception.Message);
        }
    }

    /// <summary>
    /// Cancels an existing booking. This operation is idempotent - cancelling an already
    /// cancelled booking will return success without error.
    /// </summary>
    /// <param name="bookingId">The unique identifier of the booking to cancel</param>
    /// <param name="reason">Optional reason for cancellation (for audit trail)</param>
    /// <param name="idempotencyKey">Unique key to prevent duplicate cancellations</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>200 OK with updated booking details, or 404 if booking doesn't exist</returns>
    [HttpPost("{bookingId:guid}/cancel")]
    public async Task<ActionResult<BookingResponse>> Cancel(
        Guid bookingId,
        [FromQuery] string? reason,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken ct)
    {
        var route = "POST /bookings/:id/cancel";
        var body = new { bookingId, reason };

        // IDEMPOTENCY CHECK: Return cached response if this cancellation was already processed
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            try
            {
                var cached = await _idem.TryGetCachedResponseAsync(idempotencyKey, route, body, ct);
                if (cached is not null)
                    return StatusCode(cached.Value.statusCode, System.Text.Json.JsonSerializer.Deserialize<BookingResponse>(cached.Value.bodyJson));
            }
            catch (ArgumentException)
            {
                return Conflict("Idempotency key reused with different request body");
            }
            catch (InvalidOperationException)
            {
                return Conflict("Idempotency key used for different route");
            }
        }

        // NEW CANCELLATION: Process the booking cancellation
        try
        {
            // updates booking status, stores cancellation event in outbox
            // Note: Cancelling an already-cancelled booking returns the booking without error
            var booking = await _service.CancelBooking(bookingId, reason, ct);

            // Maps domain entity to API response DTO
            var response = new BookingResponse(
                booking.Id, booking.ResourceId, booking.CustomerName, booking.CustomerEmail,
                booking.StartAt, booking.EndAt, booking.Status.ToString(), booking.CreatedAt
            );

            // Cache the response for future duplicate requests
            if (!string.IsNullOrWhiteSpace(idempotencyKey))
                await _idem.CacheResponseForIdempotencyKeyAsync(idempotencyKey, 200, response, ct);

            return Ok(response);
        }
        catch (KeyNotFoundException)
        {
            // Booking with this ID doesn't exist in the database
            return NotFound("Booking not found");
        }
    }

    /// <summary>
    /// Retrieves the complete event timeline for a booking, showing all state changes.
    /// This implements the event sourcing pattern - every state change is recorded as an event.
    /// </summary>
    /// <param name="bookingId">The unique identifier of the booking</param>
    /// <param name="cancelToken">Cancellation token</param>
    /// <returns>200 OK with ordered list of events, or 404 if booking doesn't exist</returns>
    [HttpGet("{bookingId:guid}/timeline")]
    public async Task<ActionResult<List<BookingEventResponse>>> GetTimeline(Guid bookingId, CancellationToken cancelToken)
    {
        // Check if booking exists first to provide better error message
        // Return 404 instead of 200 with empty array if booking does not exist
        var bookingExists = await _db.Bookings.AnyAsync(b => b.Id == bookingId, cancelToken);
        if (!bookingExists) 
            return NotFound("Booking not found");

        // Retrieve all events for this booking, ordered chronologically
        // Events include: BookingCreated, BookingCancelled, etc.
        var bookingEvents = await _db.BookingEvents
            .Where(bookingEvent => bookingEvent.BookingId == bookingId)
            .OrderBy(bookingEvent => bookingEvent.CreatedAt)
            .Select(bookingEvent => new BookingEventResponse(bookingEvent.Id, bookingEvent.Type, bookingEvent.PayloadJson, bookingEvent.CreatedAt))
            .ToListAsync(cancelToken);

        // Note: Every booking should have at least one event (BookingCreated)
        // If events are empty here, it indicates a data integrity issue

        return Ok(bookingEvents);
    }
}
