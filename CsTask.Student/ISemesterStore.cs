using CsTask.Contracts;

namespace CsTask.Student;

public record SubjectDay(Subject Subject, bool Attended, bool Asked);

public record DayRecord(int DayNumber, int Pleasure, IReadOnlyList<SubjectDay> Subjects);

public record SemesterState(Guid Id, int Number, int NextDay, int Pleasure);

public interface ISemesterStore
{
    /// <exception cref="InvalidOperationException">BeginAsync ещё не вызван.</exception>
    SemesterState Current { get; }

    Task BeginAsync(CancellationToken ct);
    Task SaveDayAsync(DayRecord day, CancellationToken ct);
    Task FinishAsync(DayRecord lastDay, SemesterResult result, CancellationToken ct);
}

public sealed class InMemorySemesterStore : ISemesterStore
{
    private readonly List<SemesterResult> _results = new();
    private SemesterState? _current;

    public SemesterState Current =>
        _current ?? throw new InvalidOperationException($"{nameof(BeginAsync)} must be called first.");

    public IReadOnlyList<SemesterResult> Results => _results;

    public Task BeginAsync(CancellationToken ct)
    {
        _current = new SemesterState(Guid.CreateVersion7(), _results.Count + 1, NextDay: 1, Pleasure: 0);
        return Task.CompletedTask;
    }

    public Task SaveDayAsync(DayRecord day, CancellationToken ct)
    {
        _current = Current with { NextDay = day.DayNumber + 1, Pleasure = day.Pleasure };
        return Task.CompletedTask;
    }

    public Task FinishAsync(DayRecord lastDay, SemesterResult result, CancellationToken ct)
    {
        _ = Current;
        _results.Add(result);
        return Task.CompletedTask;
    }
}
