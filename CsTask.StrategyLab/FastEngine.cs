using System.Diagnostics;
using System.Numerics;

namespace CsTask.StrategyLab;

public enum RuleKind { Random, CopyA, XorAB }

public readonly record struct TeacherRule(RuleKind Kind, int A, int B);

/// <summary>Стратегия-оракул получает правила преподавателей — нужна только для замера потолка.</summary>
public interface IRulesAware
{
    void SetRules(IReadOnlyList<TeacherRule> rules);
}

public sealed class FastHistory(int days) : IReadOnlyStudentHistory
{
    private readonly byte[] _attended = new byte[days + 2];
    private readonly byte[] _asked = new byte[days + 2];

    public void Clear()
    {
        Array.Clear(_attended);
        Array.Clear(_asked);
    }

    public void Set(int day, int attendedMask, int askedMask)
    {
        _attended[day] = (byte)attendedMask;
        _asked[day] = (byte)askedMask;
    }

    public bool Attended(int day, Subject subject) =>
        (uint)day < (uint)_attended.Length && ((_attended[day] >> (int)subject) & 1) != 0;

    public bool? WasAsked(int day, Subject subject)
    {
        if (!Attended(day, subject)) return null;
        return ((_asked[day] >> (int)subject) & 1) != 0;
    }
}

public readonly record struct SemesterOutcome(int Pleasure, bool Failed, int LastDay);

public sealed record RunStats(string Name, int Iterations, double Mean, double StdErr, double FailRate,
    double MeanSurvived, TimeSpan Elapsed);

/// <summary>
/// Быстрый движок в памяти. Семантика совпадает с CsTaskHosted.SemesterRunner:
/// правило выбирается равновероятно из трёх, A и Б — два разных случайных предмета,
/// в первый день «вчера никого не спрашивали», прогул при опросе обнуляет всё,
/// за каждый прожитый день +1 за пирожок.
/// </summary>
public static class FastEngine
{
    public const int Subjects = 6;

    /// <param name="kindProbs">Вероятности [случайный, копия]; null — равновероятно из трёх, как в CsTaskHosted.</param>
    public static TeacherRule[] CreateRules(Random rng, double[]? kindProbs = null)
    {
        var rules = new TeacherRule[Subjects];
        for (int i = 0; i < Subjects; i++)
        {
            RuleKind kind;
            if (kindProbs is null)
            {
                kind = (RuleKind)rng.Next(3);
            }
            else
            {
                double u = rng.NextDouble();
                kind = u < kindProbs[0] ? RuleKind.Random
                    : u < kindProbs[0] + kindProbs[1] ? RuleKind.CopyA
                    : RuleKind.XorAB;
            }
            int a = rng.Next(Subjects);
            int b = rng.Next(Subjects - 1);
            if (b >= a) b++;
            rules[i] = new TeacherRule(kind, a, b);
        }
        return rules;
    }

    public static SemesterOutcome RunSemester(ISkipStrategy strategy, FastHistory history, Random rng, int days,
        double[]? kindProbs = null)
    {
        history.Clear();
        var rules = CreateRules(rng, kindProbs);
        (strategy as IRulesAware)?.SetRules(rules);

        int prevAsked = 0;
        int pleasure = 0;

        for (int day = 1; day <= days; day++)
        {
            bool[] decision = strategy.DecideDay(day, history);

            int attended = 0;
            for (int j = 0; j < Subjects; j++)
            {
                if (decision[j]) attended |= 1 << j;
                else pleasure++;
            }

            int asked = 0;
            for (int j = 0; j < Subjects; j++)
            {
                var r = rules[j];
                bool ask = r.Kind switch
                {
                    RuleKind.Random => rng.NextDouble() > 0.5,
                    RuleKind.CopyA => ((prevAsked >> r.A) & 1) != 0,
                    _ => (((prevAsked >> r.A) ^ (prevAsked >> r.B)) & 1) != 0
                };
                if (ask) asked |= 1 << j;
            }

            history.Set(day, attended, asked & attended);

            if ((asked & ~attended) != 0)
                return new SemesterOutcome(0, true, day);

            pleasure++;
            prevAsked = asked;
        }

        return new SemesterOutcome(pleasure, false, days);
    }

    /// <summary>
    /// Прогон iterations семестров. Итерация i всегда использует seed + i,
    /// поэтому разные стратегии сравниваются на одних и тех же семестрах.
    /// </summary>
    /// <remarks>
    /// Семестры идут пачками по batchSize: на пачку один свежий экземпляр стратегии, внутри пачки — последовательно.
    /// Это повторяет конкурс (1000 итераций на одном экземпляре) и даёт честную оценку стратегиям с памятью между семестрами.
    /// </remarks>
    public static RunStats Run(Func<ISkipStrategy> factory, int iterations, int seed, int days = 100,
        bool parallel = true, double[]? kindProbs = null, int batchSize = 1000)
    {
        var results = new int[iterations];
        var sw = Stopwatch.StartNew();
        string name = factory().Name;
        int batches = (iterations + batchSize - 1) / batchSize;

        void Batch(int b)
        {
            var strategy = factory();
            var history = new FastHistory(days);
            int end = Math.Min(iterations, (b + 1) * batchSize);
            for (int i = b * batchSize; i < end; i++)
                results[i] = RunSemester(strategy, history, new Random(seed + i), days, kindProbs).Pleasure;
        }

        if (parallel) Parallel.For(0, batches, Batch);
        else for (int b = 0; b < batches; b++) Batch(b);

        sw.Stop();

        double sum = 0, sumSq = 0;
        int fails = 0;
        foreach (int r in results)
        {
            sum += r;
            sumSq += (double)r * r;
            if (r == 0) fails++;
        }

        double mean = sum / iterations;
        double variance = Math.Max(0, sumSq / iterations - mean * mean);
        double stdErr = Math.Sqrt(variance / iterations);
        double meanSurvived = fails == iterations ? 0 : sum / (iterations - fails);

        return new RunStats(name, iterations, mean, stdErr, (double)fails / iterations, meanSurvived, sw.Elapsed);
    }
}

/// <summary>Потолок: знает правила, прогуливает детерминированных, когда те точно не спросят.</summary>
public sealed class OracleStrategy : ISkipStrategy, IRulesAware
{
    private IReadOnlyList<TeacherRule> _rules = [];

    public string Name => "Oracle";

    public void SetRules(IReadOnlyList<TeacherRule> rules) => _rules = rules;

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        int prev = 0;
        for (int j = 0; j < FastEngine.Subjects; j++)
            if (history.WasAsked(day - 1, (Subject)j) == true) prev |= 1 << j;

        var result = new bool[FastEngine.Subjects];
        for (int j = 0; j < FastEngine.Subjects; j++)
        {
            var r = _rules[j];
            result[j] = r.Kind switch
            {
                RuleKind.Random => true,
                RuleKind.CopyA => ((prev >> r.A) & 1) != 0,
                _ => BitOperations.PopCount((uint)(prev & ((1 << r.A) | (1 << r.B)))) == 1
            };
        }
        return result;
    }
}

public sealed class AlwaysAttendStrategy : ISkipStrategy
{
    public string Name => "AlwaysAttend";
    public bool[] DecideDay(int day, IReadOnlyStudentHistory history) => [true, true, true, true, true, true];
}
