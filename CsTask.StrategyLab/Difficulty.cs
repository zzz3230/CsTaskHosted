namespace CsTask.StrategyLab;

internal static class Difficulty
{
    const int Size = 10_000;
    const double Leader = 345.44;

    public static void Run(int iterations, int seed)
    {
        int n = iterations / Size;
        if (n < 2 || iterations % Size != 0)
            throw new ArgumentException("Нужно минимум две полные серии по 10 000 семестров.");
        var rng = new Random(seed);
        int[] seeds = Enumerable.Range(0, iterations).Select(_ => rng.Next()).ToArray();
        var scores = new double[n][];
        var failures = new int[n][];
        var shortRuns = new double[n * 10];
        var silent = new int[n];
        Parallel.For(0, n, b =>
        {
            ISkipStrategy[] players =
            [
                new Solution(),
                new BayesSkipStrategy(new BayesOptions { AdaptivePrior = false, RiskEarly = 1.2, RiskLate = 1.2 }),
                new BayesSkipStrategy(new BayesOptions { AdaptivePrior = false, AskWorldStake = true,
                    RateAsked = 0.5, RateNeverAsked = 0.7 }),
                new OracleStrategy()
            ];
            var history = new FastHistory(100);
            scores[b] = new double[players.Length];
            failures[b] = new int[players.Length];
            for (int j = 0; j < players.Length; j++)
            {
                int sum = 0, block = 0;
                for (int i = 0; i < Size; i++)
                {
                    int s = seeds[b * Size + i];
                    var result = FastEngine.RunSemester(players[j], history, new Random(s), 100);
                    sum += result.Pleasure;
                    if (result.Failed) failures[b][j]++;
                    if (j == 0)
                    {
                        block += result.Pleasure;
                        if (i % 1000 == 999)
                        {
                            shortRuns[10 * b + i / 1000] = block / 1000.0;
                            block = 0;
                        }
                    }
                    // При нулевом начальном состоянии оракул получает 700
                    // тогда и только тогда, когда нет случайных преподавателей.
                    if (j == 3 && result.Pleasure == 700) silent[b]++;
                }
                scores[b][j] = (double)sum / Size;
            }
        });

        var ids = Enumerable.Range(0, n).ToArray();
        var x = scores.Select(row => row[0]).ToArray();
        var best = scores.Select(row => row.Take(3).Max()).ToArray();
        var low = ids.Where(i => best[i] <= Leader).ToArray();
        var high = ids.Where(i => best[i] > Leader).ToArray();
        Console.WriteLine($"All <= {Leader}: {low.Length}/{n}, spread <= 0.28: {ids.Count(i => best[i] - scores[i].Take(3).Min() <= 0.28)}");
        foreach (var group in new[] { ids, low, high }.Where(g => g.Length > 0))
        {
            Console.WriteLine($"n={group.Length}, silent={group.Average(i => silent[i]):F2}, best={group.Average(i => best[i]):F3}");
            for (int j = 0; j < 4; j++)
            {
                var y = group.Select(i => scores[i][j]).ToArray();
                var baseline = group.Select(i => x[i]).ToArray();
                double meanY = y.Average(), meanX = baseline.Average();
                double cov = y.Zip(baseline, (a,b) => (a-meanY)*(b-meanX)).Average();
                Console.WriteLine($"{j} mean={y.Average():F3} sd={Sd(y):F3} fail={group.Average(i => failures[i][j]):F2} r={cov/Sd(y)/Sd(baseline):F4} <=leader={y.Count(v => v <= Leader)}");
            }
        }
        foreach (var a in new[] { shortRuns, x, best })
        {
            Array.Sort(a);
            Console.WriteLine($"n={a.Length}, p5={a[a.Length/20]:F3}, p95={a[a.Length-1-a.Length/20]:F3}, >=348: {a.Count(v=>v>=348)}, >=350: {a.Count(v=>v>=350)}, >=355: {a.Count(v=>v>=355)}");
        }
    }

    static double Sd(double[] x)
    {
        double mean = x.Average();
        return Math.Sqrt(x.Average(v => (v - mean) * (v - mean)));
    }
}
