using BookingSystem.Api.Data;
using BookingSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace BookingSystem.Api.Outbox;

public interface IEventPublisher
{
    Task PublishAsync(string eventType, string payloadJson, CancellationToken ct);
}

// Simple starter publisher
public class ConsolePublisher : IEventPublisher
{
    public Task PublishAsync(string eventType, string payloadJson, CancellationToken ct)
    {
        Console.WriteLine($"[EVENT] {eventType} {payloadJson}");
        return Task.CompletedTask;
    }
}

public class OutboxDispatcher : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventPublisher _publisher;

    public OutboxDispatcher(IServiceScopeFactory scopeFactory, IEventPublisher publisher)
    {
        _scopeFactory = scopeFactory;
        _publisher = publisher;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait a bit for database to be ready on startup
        await Task.Delay(2000, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var batch = await db.Outbox
                    .Where(x => x.Status == OutboxStatus.PENDING)
                    .OrderBy(x => x.CreatedAt)
                    .Take(50)
                    .ToListAsync(stoppingToken);

                foreach (var msg in batch)
                {
                    try
                    {
                        await _publisher.PublishAsync(msg.EventType, msg.PayloadJson, stoppingToken);
                        msg.Status = OutboxStatus.SENT;
                        msg.Attempts += 1;
                        msg.UpdatedAt = DateTimeOffset.UtcNow;
                    }
                    catch (Exception ex)
                    {
                        msg.Status = OutboxStatus.FAILED;
                        msg.Attempts += 1;
                        msg.LastError = ex.Message;
                        msg.UpdatedAt = DateTimeOffset.UtcNow;
                    }
                }

                if (batch.Count > 0)
                    await db.SaveChangesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                // Log and continue - don't crash the background service
                Console.WriteLine($"[OutboxDispatcher] Error: {ex.Message}");
            }

            await Task.Delay(1000, stoppingToken);
        }
    }
}
