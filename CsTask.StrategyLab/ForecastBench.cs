using System.Diagnostics;
namespace CsTask.StrategyLab;

static class ForecastBench
{
    public static ISkipStrategy Create(string spec)
    {
        string[] p = spec.Split('-');
        return spec switch
        {
            "Base" => new BayesSkipStrategy(new BayesOptions { AdaptivePrior = false, AskWorldStake = true,
                RateAsked = 0.5, RateNeverAsked = 0.7 }),
            "Solution" => new Solution(),
            "CupLate" => new TournamentStrategy(),
            "TopTen" => new TopTenStrategy(),
            "Higher" => new TopTenSolution(),
            _ => new GraphStrategy(Enum.Parse<Forecast>(p[0]), p.Length > 1 ? int.Parse(p[1]) : 256,
                p.Length > 2 ? double.Parse(p[2]) : 1)
        };
    }

    public static void Run(int n, int seed, string[] variants)
    {
        if (n < 2) throw new ArgumentOutOfRangeException(nameof(n));
        var rng = new Random(seed);
        int[] seeds = Enumerable.Range(0,n).Select(_ => rng.Next()).ToArray();
        int[] baseline = new int[n];
        Console.WriteLine("| Метод | Баллы | Вылеты % | Δ | SE Δ | Отличий | Секунды |");
        Console.WriteLine("|---|---:|---:|---:|---:|---:|---:|");
        foreach (string spec in new[]{"Base"}.Concat(variants))
        {
            var scores = new int[n];
            var sw = Stopwatch.StartNew();
            Parallel.For(0,(n+999)/1000,b =>
            {
                var history = new FastHistory(100);
                var strategy = Create(spec);
                for (int i=b*1000; i<Math.Min(n,(b+1)*1000); i++)
                    scores[i] = FastEngine.RunSemester(strategy, history, new Random(seeds[i]), 100).Pleasure;
            });
            sw.Stop();
            if (spec == "Base") baseline = scores;
            double delta = scores.Average() - baseline.Average();
            double se = Math.Sqrt(scores.Zip(baseline,(x,y) => Math.Pow(x-y-delta,2)).Average() / (n-1));
            int changes = scores.Zip(baseline,(x,y) => x!=y).Count(x=>x);
            Console.WriteLine($"| {spec} | {scores.Average():F4} | {100.0*scores.Count(x=>x==0)/n:F4} | {delta:F4} | {se:F4} | {changes} | {sw.Elapsed.TotalSeconds:F2} |");
        }
    }
}


