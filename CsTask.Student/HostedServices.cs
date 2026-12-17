using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CsTask.Student;

public class RunnerSettings
{
    public const string Position = "RunnerSettings";

    public int DaysDelay { get; set; } = -1;
    public bool StopOnFail { get; set; } = false;
    public int SemesterDays { get; set; } = 100;
}

public class StrategyRunnerService(
    ILogger<StrategyRunnerService> logger,
    IServiceScopeFactory scopeFactory,
    IOptions<RunnerSettings> runnerSettings,
    IHostApplicationLifetime lifetime
    ) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            SemesterResult result;
            using (var scope = scopeFactory.CreateScope())
            {
                var store = scope.ServiceProvider.GetRequiredService<ISemesterStore>();
                await store.BeginAsync(cancellationToken);
                logger.LogInformation($"=== Semester {store.Current.Number}, day {store.Current.NextDay} ===");

                var semesterRunner = scope.ServiceProvider.GetRequiredService<ISemesterRunner>();
                result = await semesterRunner.RunSemester(cancellationToken);
            }

            if (runnerSettings.Value.StopOnFail && result.Failed)
                break;
        }
        lifetime.StopApplication();
    }
}

public class KeyListenerService(
    ILogger<KeyListenerService> logger,
    IHostApplicationLifetime lifetime) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // В контейнере без интерактивной консоли клавиши не прочитать — выходим по Ctrl+C / docker stop.
        if (Console.IsInputRedirected)
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Q)
            {
                logger.LogInformation("Exiting...");
                lifetime.StopApplication();
                break;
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
