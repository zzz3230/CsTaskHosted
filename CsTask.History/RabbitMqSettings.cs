using RabbitMQ.Client;

namespace CsTask.History;

public sealed class RabbitMqSettings
{
    public const string Position = "RabbitMq";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string User { get; set; } = "guest";
    public string Password { get; set; } = "guest";

    public async Task<IConnection> ConnectAsync(ILogger logger, CancellationToken ct)
    {
        var factory = new ConnectionFactory { HostName = Host, Port = Port, UserName = User, Password = Password };

        while (true)
        {
            try
            {
                return await factory.CreateConnectionAsync(ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning("RabbitMQ {Host}:{Port} is unavailable ({Error}), retrying...", Host, Port, e.Message);
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }
    }
}
