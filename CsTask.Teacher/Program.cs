using CsTask.Contracts;
using CsTask.Teacher;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

services.AddOptions<TeacherSettings>()
    .BindConfiguration(TeacherSettings.Position)
    .Validate(s => !string.IsNullOrEmpty(s.RuleKey), $"{TeacherSettings.Position}:RuleKey is required")
    .ValidateOnStart();
services.AddOptions<HistorySettings>().BindConfiguration(HistorySettings.Position);
services.AddOptions<RabbitMqSettings>().BindConfiguration(RabbitMqSettings.Position);

services.AddSingleton<IRandomSource, RandomSource>();
services.AddTransient<ITeacherRule, TeacherRuleWithProbability>();
services.AddTransient<ITeacherRule, TeacherRuleDependsA>();
services.AddTransient<ITeacherRule, TeacherRuleDependsAAndB>();

static void UseHistoryUrl(IServiceProvider sp, HttpClient client) =>
    client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<HistorySettings>>().Value.BaseUrl);

services.AddHttpClient<IHistoryReader, HistoryClient>(UseHistoryUrl);

var writeMode = builder.Configuration.GetValue(
    $"{HistorySettings.Position}:{nameof(HistorySettings.WriteMode)}", HistoryWriteMode.Queue);
if (writeMode == HistoryWriteMode.Queue)
    services.AddSingleton<IOutcomePublisher, QueueOutcomePublisher>();
else
    services.AddHttpClient<IOutcomePublisher, HttpOutcomePublisher>(UseHistoryUrl);

services.AddSingleton<AnswerCache>();
services.AddScoped<LessonHandler>();

var app = builder.Build();

app.MapPost("/lesson", async (LessonRequest request, LessonHandler handler, CancellationToken ct) =>
    Results.Ok(await handler.HandleAsync(request, ct)));

app.MapGet("/health", (IOptions<TeacherSettings> settings) => Results.Ok(new { settings.Value.Subject, writeMode }));

app.Logger.LogInformation("Teacher of {Subject}, history write mode: {Mode}",
    app.Services.GetRequiredService<IOptions<TeacherSettings>>().Value.Subject, writeMode);

app.Run();
