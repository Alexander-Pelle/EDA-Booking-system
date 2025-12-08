using BookingSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace BookingSystem.Api.Data;

/// <summary>
/// Entity Framework Core database context for the booking system.
/// Configures entity mappings, relationships, indexes, and constraints.
/// </summary>
public class AppDbContext : DbContext
{
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingEvent> BookingEvents => Set<BookingEvent>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<IdempotencyRecord> IdempotencyKeys => Set<IdempotencyRecord>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) {}

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureBookingEntity(modelBuilder);
        ConfigureBookingEventEntity(modelBuilder);
        ConfigureOutboxMessageEntity(modelBuilder);
        ConfigureIdempotencyRecordEntity(modelBuilder);
    }

    private void ConfigureBookingEntity(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Booking>(booking =>
        {
            booking.HasKey(x => x.Id);
            
            booking.HasIndex(x => x.ResourceId);
            
            booking.Property(x => x.Status).HasConversion<int>();

            booking.HasMany(x => x.Events)
                .WithOne(bookingEvent => bookingEvent.Booking)
                .HasForeignKey(bookingEvent => bookingEvent.BookingId);
        });
    }

    private void ConfigureBookingEventEntity(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookingEvent>(bookingEvent =>
        {
            bookingEvent.HasKey(x => x.Id);
            
            bookingEvent.HasIndex(x => x.BookingId);
            
            bookingEvent.Property(x => x.Type).HasMaxLength(100);
        });
    }

    private void ConfigureOutboxMessageEntity(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(outboxMessage =>
        {
            outboxMessage.HasKey(x => x.Id);
            
            outboxMessage.Property(x => x.Status).HasConversion<int>();
            
            outboxMessage.HasIndex(x => new { x.Status, x.CreatedAt });
        });
    }

    private void ConfigureIdempotencyRecordEntity(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IdempotencyRecord>(idempotencyRecord =>
        {
            idempotencyRecord.HasKey(x => x.Key);
            
            idempotencyRecord.HasIndex(x => new { x.Route, x.Key });
            
            idempotencyRecord.Property(x => x.Key).HasMaxLength(200);
        });
    }
}
