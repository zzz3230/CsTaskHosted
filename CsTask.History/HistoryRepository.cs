using CsTask.Contracts;
using Npgsql;

namespace CsTask.History;

public sealed class HistoryRepository(NpgsqlDataSource dataSource, OutcomeSignal signal)
{
    public async Task SaveAsync(LessonOutcome outcome, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(
            """
            INSERT INTO lesson_outcomes (semester_id, subject, day, asked)
            VALUES ($1, $2, $3, $4)
            ON CONFLICT (semester_id, subject, day) DO NOTHING
            """);
        command.Parameters.Add(new NpgsqlParameter { Value = outcome.SemesterId });
        command.Parameters.Add(new NpgsqlParameter { Value = outcome.Subject.ToString() });
        command.Parameters.Add(new NpgsqlParameter { Value = outcome.Day });
        command.Parameters.Add(new NpgsqlParameter { Value = outcome.Asked });

        await command.ExecuteNonQueryAsync(ct);
        signal.Notify();
    }

    public async Task<bool?> FindAsync(Guid semesterId, Subject subject, int day, CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand(
            "SELECT asked FROM lesson_outcomes WHERE semester_id = $1 AND subject = $2 AND day = $3");
        command.Parameters.Add(new NpgsqlParameter { Value = semesterId });
        command.Parameters.Add(new NpgsqlParameter { Value = subject.ToString() });
        command.Parameters.Add(new NpgsqlParameter { Value = day });

        return await command.ExecuteScalarAsync(ct) is bool asked ? asked : null;
    }

    public async Task<bool?> WaitForAsync(Guid semesterId, Subject subject, int day, TimeSpan timeout, CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        while (true)
        {
            Task changed = signal.NextChange;

            if (await FindAsync(semesterId, subject, day, ct) is { } asked)
                return asked;

            try
            {
                await changed.WaitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return null;
            }
        }
    }
}
