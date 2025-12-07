using BookingSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace BookingSystem.Api.Data;

public class AppDbContext : DbContext
{
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingEvent> BookingEvents => Set<BookingEvent>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<IdempotencyRecord> IdempotencyKeys => Set<IdempotencyRecord>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) {}

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Booking>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.ResourceId);
            b.Property(x => x.Status).HasConversion<int>();

            b.HasMany(x => x.Events)
             .WithOne(e => e.Booking)
             .HasForeignKey(e => e.BookingId);
        });

        modelBuilder.Entity<BookingEvent>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.BookingId);
            e.Property(x => x.Type).HasMaxLength(100);
        });

        modelBuilder.Entity<OutboxMessage>(o =>
        {
            o.HasKey(x => x.Id);
            o.Property(x => x.Status).HasConversion<int>();
            o.HasIndex(x => new { x.Status, x.CreatedAt });
        });

        modelBuilder.Entity<IdempotencyRecord>(i =>
        {
            i.HasKey(x => x.Key);
            i.HasIndex(x => new { x.Route, x.Key });
            i.Property(x => x.Key).HasMaxLength(200);
        });
    }
}
