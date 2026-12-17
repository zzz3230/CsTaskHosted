using System.Text.Json;
using CsTask.Contracts;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace CsTask.History;

public sealed class OutcomeQueueConsumer(
    IOptions<RabbitMqSettings> settings,
    HistoryRepository repository,
    ILogger<OutcomeQueueConsumer> logger
    ) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await settings.Value.ConnectAsync(logger, stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            HistoryQueue.Name, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 32, global: false, stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            LessonOutcome? outcome = Deserialize(delivery.Body);
            if (outcome is null)
            {
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false);
                return;
            }

            try
            {
                await repository.SaveAsync(outcome, stoppingToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false);
                logger.LogInformation("Saved {Outcome}", outcome);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Failed to save {Outcome}, requeueing", outcome);
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true);
            }
        };

        await channel.BasicConsumeAsync(HistoryQueue.Name, autoAck: false, consumer, stoppingToken);
        logger.LogInformation("Consuming queue {Queue}", HistoryQueue.Name);

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private LessonOutcome? Deserialize(ReadOnlyMemory<byte> body)
    {
        try
        {
            return JsonSerializer.Deserialize<LessonOutcome>(body.Span, JsonSerializerOptions.Web);
        }
        catch (JsonException e)
        {
            logger.LogError(e, "Malformed message dropped");
            return null;
        }
    }
}
