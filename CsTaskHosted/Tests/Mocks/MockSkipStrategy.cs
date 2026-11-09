namespace CsTaskHosted.Tests;


public class MockSkipStrategy(
    Func<int, bool[]> decide,
    int stopAfterDay,
    CancellationTokenSource cts
    ) : ISkipStrategy
{
    public string Name => "MockSkipStrategy";

    public List<int> CalledDays { get; } = new();

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        CalledDays.Add(day);

        if (day >= stopAfterDay)
            cts.Cancel();

        return decide(day);
    }
}
