namespace CsTaskHosted.Tests;

public class MockTeacher(
    Subject mySubject,
    params int[] askDays
    ) : ITeacher
{
    public Subject MySubject => mySubject;

    public List<int> CalledDays { get; } = new();

    public bool ApplyRule(int day)
    {
        CalledDays.Add(day);
        return askDays.Contains(day);
    }
}
