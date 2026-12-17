using CsTaskHosted.DbIntegration;
using NUnit.Framework;

namespace CsTaskHosted.IntegrationTests.Persistence;

[TestFixture]
public class DbSemesterStoreTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [SetUp]
    public async Task CleanDatabase()
    {
        await using var command = PostgresFixture.DataSource.CreateCommand("TRUNCATE semesters CASCADE");
        await command.ExecuteNonQueryAsync(Ct);
    }

    [Test]
    public async Task BeginSaveFinish_PersistsWholeSemester()
    {
        var store = CreateStore(new StudentHistory());

        await store.BeginAsync(Ct);
        await store.SaveDayAsync(
            new DayRecord(1, 2, [new SubjectDay(Subject.Calculus, true, true), new SubjectDay(Subject.Physics, false, false)]),
            Ct);
        await store.FinishAsync(
            new DayRecord(2, 0, [new SubjectDay(Subject.Calculus, false, true), new SubjectDay(Subject.Physics, true, false)]),
            new SemesterResult(2, 0, true),
            Ct);

        var semesters = await Query(
            "SELECT number, finished_at IS NOT NULL, last_day, final_pleasure, failed FROM semesters",
            r => (Number: r.GetInt32(0), Finished: r.GetBoolean(1), LastDay: r.GetInt32(2), Pleasure: r.GetInt32(3), Failed: r.GetBoolean(4)));
        Assert.That(semesters, Is.EqualTo(new[] { (1, true, 2, 0, true) }));

        var teachers = await Query(
            "SELECT subject, rule_key, subject_a, subject_b FROM teacher_assignments",
            r => new TeacherAssignment(
                Enum.Parse<Subject>(r.GetString(0)),
                r.GetString(1),
                Enum.Parse<Subject>(r.GetString(2)),
                Enum.Parse<Subject>(r.GetString(3))));
        Assert.That(teachers, Is.EquivalentTo(store.Current.Teachers));
        Assert.That(teachers, Has.Count.EqualTo(Enum.GetValues<Subject>().Length));

        var days = await Query(
            "SELECT day, pleasure FROM semester_days ORDER BY day",
            r => (r.GetInt32(0), r.GetInt32(1)));
        Assert.That(days, Is.EqualTo(new[] { (1, 2), (2, 0) }));

        var attendance = await Query(
            "SELECT day, subject, attended, asked FROM attendance ORDER BY day, subject",
            r => (r.GetInt32(0), r.GetString(1), r.GetBoolean(2), r.GetBoolean(3)));
        Assert.That(attendance, Is.EqualTo(new[]
        {
            (1, "Calculus", true, true),
            (1, "Physics", false, false),
            (2, "Calculus", false, true),
            (2, "Physics", true, false)
        }));
    }

    [Test]
    public async Task Begin_WithUnfinishedSemester_RestoresItsState()
    {
        var original = CreateStore(new StudentHistory());
        await original.BeginAsync(Ct);
        await original.SaveDayAsync(
            new DayRecord(1, 2, [new SubjectDay(Subject.Calculus, true, true), new SubjectDay(Subject.Physics, false, false)]),
            Ct);
        await original.SaveDayAsync(
            new DayRecord(2, 5, [new SubjectDay(Subject.Calculus, true, false), new SubjectDay(Subject.Physics, true, false)]),
            Ct);

        var restoredHistory = new StudentHistory();
        var restored = CreateStore(restoredHistory);
        await restored.BeginAsync(Ct);

        Assert.That(restored.Current.Number, Is.EqualTo(1));
        Assert.That(restored.Current.NextDay, Is.EqualTo(3));
        Assert.That(restored.Current.Pleasure, Is.EqualTo(5));
        Assert.That(restored.Current.Teachers, Is.EquivalentTo(original.Current.Teachers));

        Assert.That(restoredHistory.WasAsked(1, Subject.Calculus), Is.True);
        Assert.That(restoredHistory.Attended(1, Subject.Physics), Is.False);
        Assert.That(restoredHistory.WasAsked(1, Subject.Physics), Is.Null);
        Assert.That(restoredHistory.WasAsked(2, Subject.Calculus), Is.False);

        // Восстановленный семестр дописывается в ту же запись, а следующий получает новый номер.
        await restored.FinishAsync(
            new DayRecord(3, 0, [new SubjectDay(Subject.Calculus, false, true)]),
            new SemesterResult(3, 0, true),
            Ct);

        var next = CreateStore(new StudentHistory());
        await next.BeginAsync(Ct);

        Assert.That(next.Current.Number, Is.EqualTo(2));
        Assert.That(next.Current.NextDay, Is.EqualTo(1));

        var semesters = await Query(
            "SELECT number, last_day FROM semesters WHERE finished_at IS NOT NULL",
            r => (r.GetInt32(0), r.GetInt32(1)));
        Assert.That(semesters, Is.EqualTo(new[] { (1, 3) }));
    }

    private static DbSemesterStore CreateStore(IHistory history)
    {
        var randomSource = new RandomSource();
        return new DbSemesterStore(
            PostgresFixture.DataSource,
            new TeacherAssigner([new TeacherRuleWithProbability(randomSource)], randomSource),
            history);
    }

    private static async Task<List<T>> Query<T>(string sql, Func<Npgsql.NpgsqlDataReader, T> map)
    {
        await using var command = PostgresFixture.DataSource.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync(Ct);

        var rows = new List<T>();
        while (await reader.ReadAsync(Ct))
            rows.Add(map(reader));

        return rows;
    }
}
