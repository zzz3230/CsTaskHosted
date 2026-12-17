using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CsTaskHosted;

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