using CsTaskHosted;
using CsTaskHosted.DbIntegration;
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
        
        var connectionString = context.Configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
        services.AddNpgsqlDataSource(connectionString);
        services.AddHostedService<DatabaseSchemaInitializer>();

        services
            .AddScoped<ITeacherRule, TeacherRuleWithProbability>()
            .AddScoped<ITeacherRule, TeacherRuleDependsA>()
            .AddScoped<ITeacherRule, TeacherRuleDependsAAndB>();

        services.AddScoped<IHistory, StudentHistory>();
        
        services.AddSingleton<IRandomSource, RandomSource>();
        
        services.AddScoped<TeacherAssigner>();
        services.AddScoped<ISemesterStore, DbSemesterStore>();

        foreach (Subject subject in Enum.GetValues<Subject>())
        {
            services.AddTransient<ITeacher>(sp =>
                new Teacher(
                    sp.GetRequiredService<ISemesterStore>().Current.Teachers.Single(t => t.Subject == subject),
                    sp.GetRequiredService<IEnumerable<ITeacherRule>>()
                    )
            );
        }

        services.AddSingleton<ISkipStrategy, MyStrategy1>();
        
        services.AddScoped<ISemesterRunner, SemesterRunner>();
        services.AddHostedService<StrategyRunnerService>();
        services.AddHostedService<KeyListenerService>();

    })
    .RunConsoleAsync();
    