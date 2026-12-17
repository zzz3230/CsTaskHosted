using Npgsql;

namespace CsTask.History;

public sealed class HistorySchemaInitializer(NpgsqlDataSource dataSource) : IHostedService
{
    private const string Sql = """
        CREATE TABLE IF NOT EXISTS lesson_outcomes (
            semester_id uuid        NOT NULL,
            subject     text        NOT NULL,
            day         integer     NOT NULL,
            asked       boolean     NOT NULL,
            recorded_at timestamptz NOT NULL DEFAULT now(),
            PRIMARY KEY (semester_id, subject, day)
        );
        """;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(Sql);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
