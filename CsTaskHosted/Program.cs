using CsTaskHosted;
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
            .ValidateOnStart();
        
        services
            .AddSingleton<ITeacherRule, TeacherRuleWithProbability>()
            .AddSingleton<ITeacherRule, TeacherRuleDependsA>()
            .AddSingleton<ITeacherRule, TeacherRuleDependsAAndB>();
        
        services.AddSingleton<IHistory, StudentHistory>();
        
        services.AddSingleton<IRandomSource, RandomSource>();
        
        Subject[] subjects = Enum.GetValues<Subject>();

        foreach (Subject subject in subjects)
        {
            services.AddTransient<ITeacher>(sp => 
                new Teacher(
                    subject,
                    subjects,
                    sp.GetRequiredService<IEnumerable<ITeacherRule>>(),
                    sp.GetRequiredService<IRandomSource>()
                    )
            );
        }

        services.AddSingleton<ISkipStrategy, MyStrategy1>();
        
        services.AddScoped<ISemesterRunner, SemesterRunner>();
        services.AddHostedService<StrategyRunnerService>();
        services.AddHostedService<KeyListenerService>();

    })
    .RunConsoleAsync();
    