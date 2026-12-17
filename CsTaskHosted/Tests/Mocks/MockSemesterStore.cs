namespace CsTaskHosted.Tests;

public class MockSemesterStore : ISemesterStore
{
    public SemesterState Current { get; } = new(Number: 1, NextDay: 1, Pleasure: 0, Teachers: []);

    public Task BeginAsync(CancellationToken ct) => Task.CompletedTask;

    public Task SaveDayAsync(DayRecord day, CancellationToken ct) => Task.CompletedTask;

    public SemesterResult? FinishedWith { get; private set; }

    public Task FinishAsync(DayRecord lastDay, SemesterResult result, CancellationToken ct)
    {
        FinishedWith = result;
        return Task.CompletedTask;
    }
}
