using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CsTaskHosted;

public class KeyListenerService(
    ILogger<KeyListenerService> logger,
    IHostApplicationLifetime lifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (Console.KeyAvailable)
            {
                ConsoleKeyInfo keyInfo = Console.ReadKey(true);
                if (keyInfo.Key == ConsoleKey.Q)
                {
                    logger.LogInformation("Exiting...");
                    lifetime.StopApplication();
                    break;
                }
            }

            try
            {
                await Task.Delay(1000, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}