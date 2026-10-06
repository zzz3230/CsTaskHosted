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
        int semester = 1;
        while (!cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation($"=== Semester {semester} ===");
            using (var scope = scopeFactory.CreateScope())
            {
                var semesterRunner = scope.ServiceProvider.GetRequiredService<ISemesterRunner>();
                await semesterRunner.RunSemester(cancellationToken);   
            }
            semester++;
            
            if(runnerSettings.Value.StopOnFail)
                break;
        }
        lifetime.StopApplication();
    }
}