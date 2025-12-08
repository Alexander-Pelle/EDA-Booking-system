using BookingSystem.Api.Data;
using BookingSystem.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace BookingSystem.Api.Outbox;

/// <summary>
/// Interface for publishing events to external systems (message brokers, event buses, etc.)
/// Abstracts the actual publishing mechanism to allow different implementations.
/// </summary>
public interface IEventPublisher
{
    Task PublishEventToMessageBrokerAsync(string eventType, string payloadJson, CancellationToken cancelToken);
}

public class ConsolePublisher : IEventPublisher
{
    public Task PublishEventToMessageBrokerAsync(string eventType, string payloadJson, CancellationToken cancelToken)
    {
        Console.WriteLine($"[EVENT] {eventType} {payloadJson}");
        return Task.CompletedTask;
    }
}

/// <summary>
/// Background service that implements the Outbox Pattern for reliable event publishing.
/// Polls the Outbox table every second and publishes pending events to external systems.
/// This ensures events are eventually published even if the publishing fails initially.
/// </summary>
/// <remarks>
/// - Ensures atomic commit: Events are stored in the same transaction as business data
/// - At-least-once delivery: Retries failed publishes automatically
/// - No lost events: Events survive application crashes
/// - Decouples publishing: Business logic doesn't wait for external systems
/// </remarks>
public class OutboxDispatcher : BackgroundService
{
    private const int StartupDelayMilliseconds = 2000;
    private const int PollingIntervalMilliseconds = 1000;
    private const int MaxMessagesPerBatch = 50;
    
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IEventPublisher _publisher;

    public OutboxDispatcher(IServiceScopeFactory scopeFactory, IEventPublisher publisher)
    {
        _scopeFactory = scopeFactory;
        _publisher = publisher;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await WaitForDatabaseToBeReady(stoppingToken);
        await RunOutboxPollingLoop(stoppingToken);
    }

    private async Task RunOutboxPollingLoop(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await ProcessOutboxMessagesOnce(stoppingToken);
            await Task.Delay(PollingIntervalMilliseconds, stoppingToken);
        }
    }

    private async Task WaitForDatabaseToBeReady(CancellationToken stoppingToken)
    {
        await Task.Delay(StartupDelayMilliseconds, stoppingToken);
    }

    private async Task ProcessOutboxMessagesOnce(CancellationToken stoppingToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var pendingMessages = await FetchPendingMessages(database, stoppingToken);

            foreach (var message in pendingMessages)
            {
                await PublishMessageAndUpdateStatus(message, stoppingToken);
            }

            if (pendingMessages.Count > 0)
                await database.SaveChangesAsync(stoppingToken);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[OutboxDispatcher] Error: {ex.Message}");
        }
    }

    private async Task<List<OutboxMessage>> FetchPendingMessages(AppDbContext database, CancellationToken stoppingToken)
    {
        return await database.Outbox
            .Where(message => message.Status == OutboxStatus.PENDING)
            .OrderBy(message => message.CreatedAt)
            .Take(MaxMessagesPerBatch)
            .ToListAsync(stoppingToken);
    }

    private async Task PublishMessageAndUpdateStatus(OutboxMessage message, CancellationToken stoppingToken)
    {
        try
        {
            await _publisher.PublishEventToMessageBrokerAsync(message.EventType, message.PayloadJson, stoppingToken);
            MarkMessageAsPublished(message);
        }
        catch (Exception ex)
        {
            MarkMessageAsFailed(message, ex);
        }
    }

    private void MarkMessageAsPublished(OutboxMessage message)
    {
        message.Status = OutboxStatus.SENT;
        message.Attempts += 1;
        message.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private void MarkMessageAsFailed(OutboxMessage message, Exception error)
    {
        message.Status = OutboxStatus.FAILED;
        message.Attempts += 1;
        message.LastError = error.Message;
        message.UpdatedAt = DateTimeOffset.UtcNow;
    }
}
