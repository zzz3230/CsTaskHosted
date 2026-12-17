using Microsoft.Extensions.Hosting;
using Npgsql;

namespace CsTaskHosted.DbIntegration;

public static class DatabaseSchema
{
    private const string Sql = """
        CREATE TABLE IF NOT EXISTS semesters (
            id             uuid PRIMARY KEY,
            number         integer NOT NULL,
            started_at     timestamptz NOT NULL DEFAULT now(),
            finished_at    timestamptz,
            last_day       integer,
            final_pleasure integer,
            failed         boolean
        );

        CREATE TABLE IF NOT EXISTS teacher_assignments (
            semester_id uuid NOT NULL REFERENCES semesters (id) ON DELETE CASCADE,
            subject     text NOT NULL,
            rule_key    text NOT NULL,
            subject_a   text NOT NULL,
            subject_b   text NOT NULL,
            PRIMARY KEY (semester_id, subject)
        );

        CREATE TABLE IF NOT EXISTS semester_days (
            semester_id uuid    NOT NULL REFERENCES semesters (id) ON DELETE CASCADE,
            day         integer NOT NULL,
            pleasure    integer NOT NULL,
            PRIMARY KEY (semester_id, day)
        );

        CREATE TABLE IF NOT EXISTS attendance (
            semester_id uuid    NOT NULL,
            day         integer NOT NULL,
            subject     text    NOT NULL,
            attended    boolean NOT NULL,
            asked       boolean NOT NULL,
            PRIMARY KEY (semester_id, day, subject),
            FOREIGN KEY (semester_id, day) REFERENCES semester_days (semester_id, day) ON DELETE CASCADE
        );

        ALTER TABLE semesters ADD COLUMN IF NOT EXISTS number integer;

        UPDATE semesters AS s
        SET number = numbered.number
        FROM (SELECT id, row_number() OVER (ORDER BY started_at, id) AS number FROM semesters) AS numbered
        WHERE s.id = numbered.id AND s.number IS NULL;

        ALTER TABLE semesters ALTER COLUMN number SET NOT NULL;

        -- Продолжить можно только последний брошенный семестр.
        UPDATE semesters
        SET finished_at = now()
        WHERE finished_at IS NULL
          AND number <> (SELECT max(number) FROM semesters WHERE finished_at IS NULL);

        CREATE UNIQUE INDEX IF NOT EXISTS semesters_number ON semesters (number);
        CREATE UNIQUE INDEX IF NOT EXISTS one_active_semester ON semesters ((true)) WHERE finished_at IS NULL;
        """;

    public static async Task ApplyAsync(NpgsqlDataSource dataSource, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(Sql);
        await command.ExecuteNonQueryAsync(ct);
    }
}

public sealed class DatabaseSchemaInitializer(NpgsqlDataSource dataSource) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) =>
        DatabaseSchema.ApplyAsync(dataSource, cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
