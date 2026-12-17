using Npgsql;

namespace CsTaskHosted.DbIntegration;

/// <remarks>Все команды одного NpgsqlBatch выполняются в одной транзакции.</remarks>
public sealed class DbSemesterStore(
    NpgsqlDataSource dataSource,
    TeacherAssigner teacherAssigner,
    IHistory history
    ) : ISemesterStore
{
    private Guid _semesterId;
    private SemesterState? _current;

    public SemesterState Current =>
        _current ?? throw new InvalidOperationException($"{nameof(BeginAsync)} must be called first.");

    public async Task BeginAsync(CancellationToken ct)
    {
        if (await FindUnfinishedSemesterAsync(ct) is var (semesterId, number))
            await ResumeAsync(semesterId, number, ct);
        else
            await StartNewAsync(ct);
    }

    private async Task<(Guid Id, int Number)?> FindUnfinishedSemesterAsync(CancellationToken ct)
    {
        await using var command = dataSource.CreateCommand("SELECT id, number FROM semesters WHERE finished_at IS NULL");
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetGuid(0), reader.GetInt32(1)) : null;
    }

    private async Task ResumeAsync(Guid semesterId, int number, CancellationToken ct)
    {
        await using var batch = dataSource.CreateBatch();
        batch.BatchCommands.Add(Command(
            "SELECT subject, rule_key, subject_a, subject_b FROM teacher_assignments WHERE semester_id = $1",
            semesterId));
        batch.BatchCommands.Add(Command(
            "SELECT day, pleasure FROM semester_days WHERE semester_id = $1 ORDER BY day DESC LIMIT 1",
            semesterId));
        batch.BatchCommands.Add(Command(
            "SELECT day, subject, attended, asked FROM attendance WHERE semester_id = $1",
            semesterId));

        await using var reader = await batch.ExecuteReaderAsync(ct);

        var teachers = new List<TeacherAssignment>();
        while (await reader.ReadAsync(ct))
        {
            teachers.Add(new TeacherAssignment(
                Enum.Parse<Subject>(reader.GetString(0)),
                reader.GetString(1),
                Enum.Parse<Subject>(reader.GetString(2)),
                Enum.Parse<Subject>(reader.GetString(3))));
        }

        await reader.NextResultAsync(ct);
        int nextDay = 1;
        int pleasure = 0;
        if (await reader.ReadAsync(ct))
        {
            nextDay = reader.GetInt32(0) + 1;
            pleasure = reader.GetInt32(1);
        }

        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            int day = reader.GetInt32(0);
            var subject = Enum.Parse<Subject>(reader.GetString(1));

            if (reader.GetBoolean(2))
                history.SetAttended(day, subject);
            if (reader.GetBoolean(3))
                history.SetAsked(day, subject);
        }

        _semesterId = semesterId;
        _current = new SemesterState(number, nextDay, pleasure, teachers);
    }

    private async Task StartNewAsync(CancellationToken ct)
    {
        var semesterId = Guid.CreateVersion7();
        var teachers = teacherAssigner.CreateAssignments();

        await using var numberCommand = dataSource.CreateCommand("SELECT COALESCE(MAX(number), 0) + 1 FROM semesters");
        int number = (int)(await numberCommand.ExecuteScalarAsync(ct))!;

        await using var batch = dataSource.CreateBatch();
        batch.BatchCommands.Add(Command("INSERT INTO semesters (id, number) VALUES ($1, $2)", semesterId, number));

        foreach (var teacher in teachers)
        {
            batch.BatchCommands.Add(Command(
                """
                INSERT INTO teacher_assignments (semester_id, subject, rule_key, subject_a, subject_b)
                VALUES ($1, $2, $3, $4, $5)
                """,
                semesterId,
                teacher.Subject.ToString(),
                teacher.RuleKey,
                teacher.SubjectA.ToString(),
                teacher.SubjectB.ToString()));
        }

        await batch.ExecuteNonQueryAsync(ct);

        _semesterId = semesterId;
        _current = new SemesterState(number, NextDay: 1, Pleasure: 0, teachers);
    }

    public async Task SaveDayAsync(DayRecord day, CancellationToken ct)
    {
        _ = Current;

        await using var batch = dataSource.CreateBatch();
        AddDayCommands(batch, day);
        await batch.ExecuteNonQueryAsync(ct);
    }

    public async Task FinishAsync(DayRecord lastDay, SemesterResult result, CancellationToken ct)
    {
        _ = Current;

        await using var batch = dataSource.CreateBatch();
        AddDayCommands(batch, lastDay);
        batch.BatchCommands.Add(Command(
            """
            UPDATE semesters
            SET finished_at = now(), last_day = $2, final_pleasure = $3, failed = $4
            WHERE id = $1
            """,
            _semesterId,
            result.LastDay,
            result.Pleasure,
            result.Failed));

        await batch.ExecuteNonQueryAsync(ct);
    }

    private void AddDayCommands(NpgsqlBatch batch, DayRecord day)
    {
        batch.BatchCommands.Add(Command(
            "INSERT INTO semester_days (semester_id, day, pleasure) VALUES ($1, $2, $3)",
            _semesterId,
            day.DayNumber,
            day.Pleasure));

        foreach (var subject in day.Subjects)
        {
            batch.BatchCommands.Add(Command(
                """
                INSERT INTO attendance (semester_id, day, subject, attended, asked)
                VALUES ($1, $2, $3, $4, $5)
                """,
                _semesterId,
                day.DayNumber,
                subject.Subject.ToString(),
                subject.Attended,
                subject.Asked));
        }
    }

    private static NpgsqlBatchCommand Command(string sql, params object[] values)
    {
        var command = new NpgsqlBatchCommand(sql);
        foreach (var value in values)
            command.Parameters.Add(new NpgsqlParameter { Value = value });

        return command;
    }
}
