using System.Text.Json;
using BookingSystem.Api.Contracts;
using BookingSystem.Api.Data;
using BookingSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace BookingSystem.Api.Services;

function CreateBookingEntity(BookingCreateRequest req, ){
    return new Booking
    {
        ResourceId = req.ResourceId,
        CustomerName = req.CustomerName,
        CustomerEmail = req.CustomerEmail,
        StartAt = req.StartAt,
        EndAt = req.EndAt,
        Status = BookingStatus.CONFIRMED,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow
    };
}

function CreateBookingPayload(Booking booking){
    return new
    {
        resourceId = booking.ResourceId,
        startAt = booking.StartAt,
        endAt = booking.EndAt,
        customerName = booking.CustomerName
    };
}

function CreateBookingCancelledPayload(Guid bookingId, string? reason){
    return new
    {
        bookingId = bookingId,
        reason = reason
    };
}

/// <summary>
/// Core business logic service for booking operations.
/// Implements the Outbox pattern to ensure reliable event publishing
/// and maintains event sourcing by recording all state changes.
/// </summary>
public class BookingService
{
    private readonly AppDbContext _db;

    public BookingService(AppDbContext db) => _db = db;

    /// <summary>
    /// Creates a new booking with validation and event publishing.
    /// Uses two-phase commit: first saves booking (to get ID), then saves events/outbox.
    /// </summary>
    /// <param name="req">Booking request with resource, customer, and time details</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>The created booking entity</returns>
    /// <exception cref="ArgumentException">Thrown when EndAt is not after StartAt</exception>
    /// <exception cref="DbUpdateException">Thrown when time slot is already booked (exclusion constraint)</exception>
    public async Task<Booking> CreateBooking(BookingCreateRequest req, CancellationToken cancelToken)
    {
        // Ensure the booking time range is valid
        if (req.EndAt <= req.StartAt)
            throw new ArgumentException("endAt must be after startAt");

        // Create the booking entity with CONFIRMED status
        // Note: Status starts as CONFIRMED (not PENDING) - this is a business decision
        var newBooking = CreateBookingEntity(req);

        // FIRST SAVE: Persist the booking to get the generated ID
        // This will throw DbUpdateException if PostgreSQL exclusion constraint is violated
        // (i.e., same resource is already booked for overlapping time)
        _db.Bookings.Add(newBooking);
        await _db.SaveChangesAsync(cancelToken);

        // Prepare event payload with relevant booking information
        // This will be published to external systems via the Outbox pattern
        var payload = CreateBookingPayload(newBooking);

        // Create BookingEvent (for audit trail) and OutboxMessage (for publishing)
        AppendEventAndOutbox(newBooking.Id, "BookingCreated", payload);

        // SECOND SAVE: Persist the event and outbox message
        // This ensures events are stored atomically with the booking
        await _db.SaveChangesAsync(cancelToken);
        return newBooking;
    }

    /// <summary>
    /// Cancels an existing booking. This operation is idempotent - cancelling
    /// an already-cancelled booking returns success without throwing an error.
    /// </summary>
    /// <param name="bookingId">The unique identifier of the booking to cancel</param>
    /// <param name="reason">Optional reason for cancellation (stored in event for audit)</param>
    /// <param name="ct">Cancellation token</param>
    /// <returns>The updated booking entity with CANCELLED status</returns>
    /// <exception cref="KeyNotFoundException">Thrown when booking doesn't exist</exception>
    public async Task<Booking> CancelBooking(Guid bookingId, string? reason, CancellationToken cancelToken)
    {
        // Retrieve the booking from database
        var booking = await _db.Bookings.SingleOrDefaultAsync(x => x.Id == bookingId, cancelToken);
        if (booking is null) throw new KeyNotFoundException("Booking not found");

        // IDEMPOTENT BEHAVIOR: If already cancelled, return existing booking without error
        // This makes the operation safe to retry
        if (booking.Status == BookingStatus.CANCELLED)
            return booking;

        // Update the booking status to CANCELLED
        booking.Status = BookingStatus.CANCELLED;
        booking.UpdatedAt = DateTimeOffset.UtcNow;

        // Prepare cancellation event payload
        // The reason is included for audit trail purposes
        var payload = CreateBookingCancelledPayload(bookingId, reason);

        // Create BookingEvent and OutboxMessage for the cancellation
        AppendEventAndOutbox(booking.Id, "BookingCancelled", payload);

        // ATOMIC COMMIT: Save booking update, event, and outbox message together
        // If this fails, nothing is saved (transactional guarantee)
        await _db.SaveChangesAsync(cancelToken);
        return booking;
    }

    /// <summary>
    /// Implements the Outbox Pattern: stores events in the database within the same
    /// transaction as business data changes. A background service will later poll
    /// and publish these events to external systems.
    /// </summary>
    /// <param name="bookingId">The booking aggregate ID</param>
    /// <param name="eventType">Type of event (e.g., "BookingCreated", "BookingCancelled")</param>
    /// <param name="payload">Event data to be serialized and published</param>
    /// <remarks>
    /// This method adds TWO records:
    /// 1. BookingEvent - For event sourcing/audit trail (immutable history)
    /// 2. OutboxMessage - For reliable event publishing (will be processed by OutboxDispatcher)
    /// 
    /// Why separate tables?
    /// - BookingEvents: Permanent audit log, never deleted
    /// - Outbox: Temporary queue, can be archived/deleted after publishing
    /// </remarks>
    private void AppendEventAndOutbox(Guid bookingId, string eventType, object payload)
    {
        // Serialize the payload once for both event and outbox
        var payloadJson = JsonSerializer.Serialize(payload);

        // EVENT SOURCING: Store the event for complete audit trail
        // This creates an immutable record of what happened and when
        _db.BookingEvents.Add(new BookingEvent
        {
            BookingId = bookingId,
            Type = eventType,
            PayloadJson = payloadJson,
            CreatedAt = DateTimeOffset.UtcNow
        });

        // OUTBOX PATTERN: Store message for reliable publishing
        // The OutboxDispatcher will poll this table and publish to external systems
        _db.Outbox.Add(new OutboxMessage
        {
            AggregateType = "booking",          // Domain entity type
            AggregateId = bookingId,             // Which booking this event relates to
            EventType = eventType,               // Event classification
            PayloadJson = payloadJson,                  // Event data
            Status = OutboxStatus.PENDING,       // Will be processed by background service
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        });
    }
}
