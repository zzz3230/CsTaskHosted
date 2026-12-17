using CsTask.Contracts;
using CsTask.History;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddHostedService<HistorySchemaInitializer>();

builder.Services.AddSingleton<OutcomeSignal>();
builder.Services.AddSingleton<HistoryRepository>();

var rabbitSection = builder.Configuration.GetSection(RabbitMqSettings.Position);
if (rabbitSection.Exists())
{
    builder.Services.Configure<RabbitMqSettings>(rabbitSection);
    builder.Services.AddHostedService<OutcomeQueueConsumer>();
}

var app = builder.Build();

// sync writing
app.MapPost("/history", async (LessonOutcome outcome, HistoryRepository repository, CancellationToken ct) =>
{
    await repository.SaveAsync(outcome, ct);
    return Results.NoContent();
});

app.MapGet("/history/{semesterId:guid}/{subject}/{day:int}", async (
    Guid semesterId, Subject subject, int day, int? waitMs,
    HistoryRepository repository, CancellationToken ct) =>
{
    var wait = TimeSpan.FromMilliseconds(Math.Clamp(waitMs ?? 0, 0, 30_000));
    bool? asked = await repository.WaitForAsync(semesterId, subject, day, wait, ct);

    return asked is { } value
        ? Results.Ok(new WasAskedResponse(value))
        : Results.NotFound();
});

app.MapGet("/health", () => Results.Ok());

app.Run();
