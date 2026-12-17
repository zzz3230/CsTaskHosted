using System.Text.Json;
using CsTask.Contracts;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace CsTask.Teacher;

public interface IOutcomePublisher
{
    Task PublishAsync(LessonOutcome outcome, CancellationToken ct);
}

// direct outcome
public sealed class HttpOutcomePublisher(HttpClient http) : IOutcomePublisher
{
    public async Task PublishAsync(LessonOutcome outcome, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync(HistoryApi.RecordPath, outcome, ct);
        response.EnsureSuccessStatusCode();
    }
}

// queue outcome
public sealed class QueueOutcomePublisher(
    IOptions<RabbitMqSettings> settings,
    ILogger<QueueOutcomePublisher> logger
    ) : IOutcomePublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(LessonOutcome outcome, CancellationToken ct)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(outcome, JsonSerializerOptions.Web);
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await _lock.WaitAsync(ct);
        try
        {
            var channel = await GetChannelAsync(ct);
            await channel.BasicPublishAsync(
                exchange: "", routingKey: HistoryQueue.Name, mandatory: true,
                basicProperties: properties, body: body, cancellationToken: ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<IChannel> GetChannelAsync(CancellationToken ct)
    {
        if (_channel is { IsOpen: true })
            return _channel;

        var s = settings.Value;
        if (_connection is not { IsOpen: true })
        {
            var factory = new ConnectionFactory { HostName = s.Host, Port = s.Port, UserName = s.User, Password = s.Password };
            _connection = await factory.CreateConnectionAsync(ct);
            logger.LogInformation("Connected to RabbitMQ {Host}:{Port}", s.Host, s.Port);
        }

        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            ct);
        await _channel.QueueDeclareAsync(
            HistoryQueue.Name, durable: true, exclusive: false, autoDelete: false, cancellationToken: ct);

        return _channel;
    }

    public async ValueTask DisposeAsync()
    {
        if (_channel is not null)
            await _channel.DisposeAsync();
        if (_connection is not null)
            await _connection.DisposeAsync();
        _lock.Dispose();
    }
}
