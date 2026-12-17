namespace CsTask.StrategyLab;

internal static class Ranking
{
    private const int Size = 10_000;

    public static void Run(int iterations, int seed)
    {
        if (iterations < 2 * Size || iterations % Size != 0)
            throw new ArgumentException("Нужно минимум две полные серии по 10 000 семестров.");

        var fixedWeights = new BayesOptions { AdaptivePrior = false };
        (string Name, Func<ISkipStrategy> Create)[] variants =
        [
            ("Solution", () => new Solution()),
            ("Golf", () => new G()),
            ("Фиксированные веса", () => new BayesSkipStrategy(fixedWeights)),
            ("Условная ставка", () => new BayesSkipStrategy(fixedWeights with
                { AskWorldStake = true, RateAsked = 0.5, RateNeverAsked = 0.7 }))
        ];
        int count = iterations / Size;
        var scores = new double[count, variants.Length];
        var fails = new int[count, variants.Length];
        // Перемешиваем начальные значения вместо последовательных seed + i.
        var random = new Random(seed);
        int[] seeds = Enumerable.Range(0, iterations).Select(_ => random.Next()).ToArray();
        Parallel.For(0, count, b =>
        {
            var history = new FastHistory(100);
            for (int v = 0; v < variants.Length; v++)
            {
                var strategy = variants[v].Create();
                int total = 0, failed = 0;
                for (int i = b * Size; i < (b + 1) * Size; i++)
                {
                    var result = FastEngine.RunSemester(strategy, history, new Random(seeds[i]), 100);
                    total += result.Pleasure;
                    if (result.Failed) failed++;
                }
                scores[b, v] = (double)total / Size;
                fails[b, v] = failed;
            }
        });

        var batches = Enumerable.Range(0, count).ToArray();
        Console.WriteLine($"Серий по {Size} семестров — {count}");
        Console.WriteLine("| Вариант | Среднее | Вылеты | SD серий | Δ к Solution | SE разности | Серии с Δ > 0 |");
        Console.WriteLine("|---|---|---|---|---|---|---|");
        for (int v = 0; v < variants.Length; v++)
        {
            var values = batches.Select(b => scores[b, v]).ToArray();
            var diff = batches.Select(b => scores[b, v] - scores[b, 0]).ToArray();
            Console.WriteLine($"| {variants[v].Name} | {values.Average():F3} | {batches.Average(b => fails[b, v]):F2} | {Sd(values):F3} | {diff.Average():F3} | {Sd(diff) / Math.Sqrt(count):F3} | {diff.Count(d => d > 0)} |");
        }
        var baseline = batches.Select(b => scores[b, 0]).Order().ToArray();
        var failures = batches.Select(b => fails[b, 0]).Order().ToArray();
        int lo = count / 20, hi = count - 1 - lo;
        Console.WriteLine($"Solution P5–P95 {baseline[lo]:F2}–{baseline[hi]:F2}, вылеты {failures[lo]}–{failures[hi]}");
        Console.WriteLine($"Выше 345.44 в {baseline.Count(x => x > 345.44)} сериях, выше 345.16 в {baseline.Count(x => x > 345.16)}");
    }

    private static double Sd(double[] values)
    {
        double mean = values.Average();
        return Math.Sqrt(values.Sum(x => (x - mean) * (x - mean)) / (values.Length - 1));
    }
}
