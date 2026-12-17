namespace CsTask.StrategyLab;

internal sealed class FieldVerification : ISkipStrategy
{
    private readonly TopTenStrategy prototype = new();
    private readonly TopTenSolution oneBased = new();
    private readonly TopTenSolution zeroBased = new();
    private readonly ShiftedHistory shifted = new();
    private int calls;
    public string Name => "verify-field";

    private sealed class ShiftedHistory : IReadOnlyStudentHistory
    {
        public IReadOnlyStudentHistory Source { get; set; } = null!;
        public int Today { get; set; }

        public bool Attended(int day, Subject subject)
        {
            if (day < 0 || day >= Today) throw new InvalidOperationException("Дата вне истории");
            return Source.Attended(day + 1, subject);
        }

        public bool? WasAsked(int day, Subject subject)
        {
            if (!Attended(day, subject)) throw new InvalidOperationException("Пара пропущена");
            return Source.WasAsked(day + 1, subject);
        }
    }

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        shifted.Source = history;
        shifted.Today = day - 1;
        bool[] expected = prototype.DecideDay(day, history);
        bool[] first = oneBased.DecideDay(day, history);
        bool[] second = zeroBased.DecideDay(day - 1, shifted);
        if (!expected.SequenceEqual(first) || !expected.SequenceEqual(second))
            throw new InvalidOperationException($"Mismatch on call {calls + 1}, day {day}");
        calls++;
        return expected;
    }

    internal static void Run(int count, int seed)
    {
        var strategy = new FieldVerification();
        var history = new FastHistory(100);
        var rng = new Random(seed);
        int failures = 0;
        long total = 0;
        for (int i = 0; i < count; i++)
        {
            var outcome = FastEngine.RunSemester(strategy, history, new Random(rng.Next()), 100);
            total += outcome.Pleasure;
            if (outcome.Failed) failures++;
        }
        Console.WriteLine($"Matched days={strategy.calls} mean={(double)total/count:F4} failures={failures}");
    }
}
