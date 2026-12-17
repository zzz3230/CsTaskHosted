using CsTask.Contracts;
using CsTask.Student;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

await Host
    .CreateDefaultBuilder()
    .UseConsoleLifetime()
    .ConfigureServices((context, services) =>
    {
        services.AddOptions<RunnerSettings>()
            .BindConfiguration(RunnerSettings.Position)
            .Validate(s => s.DaysDelay > 0, $"{RunnerSettings.Position}.DaysDelay must be greater than 0")
            .Validate(s => s.SemesterDays > 0, $"{RunnerSettings.Position}.SemesterDays must be greater than 0")
            .ValidateOnStart();

        services.AddScoped<IHistory, StudentHistory>();   // своя на каждый семестр
        services.AddSingleton<ISemesterStore, InMemorySemesterStore>();

        // Teachers:Calculus = http://teacher-calculus:8080
        foreach (Subject subject in Enum.GetValues<Subject>())
        {
            string url = context.Configuration[$"Teachers:{subject}"]
                ?? throw new InvalidOperationException($"Teachers:{subject} is not configured.");
            string clientName = $"teacher-{subject}";

            services.AddHttpClient(clientName, client => client.BaseAddress = new Uri(url));
            services.AddTransient<ITeacher>(sp => new HttpTeacher(
                subject,
                sp.GetRequiredService<IHttpClientFactory>().CreateClient(clientName),
                sp.GetRequiredService<ILogger<HttpTeacher>>()));
        }

        services.AddScoped<ISkipStrategy, SkipStrategy>();

        services.AddScoped<ISemesterRunner, SemesterRunner>();
        services.AddHostedService<StrategyRunnerService>();
        services.AddHostedService<KeyListenerService>();
    })
    .RunConsoleAsync();
