using System.Globalization;
using CsTask.StrategyLab;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

// Использование: dotnet run -c Release -- [iterations] [seed] [mode]
// mode: compare (по умолчанию) | risk | stake | robust | golf | contest | ranking | difficulty
//       forecast | precision | verify-forecast (см. results/07-forecast.md)
//       bound [crypto] | verify-bound (см. results/08-bound.md)
//       tight samples [crypto] | verify-tight | refined | finals (см. results/09-tight.md и 10-finals.md)
//       2000000 383276 replicas (см. results/11-reconstruction.md)
//       cup [fresh] | verify-cup | ten (см. results/12-tournament.md, 13-top10.md)
//       verify-field (см. results/14-field-size.md)
// Вывод — строки markdown-таблицы, их можно переносить в results/*.md как есть.
int iterations = args.Length > 0 ? int.Parse(args[0]) : 200_000;
int seed = args.Length > 1 ? int.Parse(args[1]) : 12345;
string mode = args.Length > 2 ? args[2] : "compare";

Console.WriteLine($"iterations={iterations} seed={seed} mode={mode}");
Console.WriteLine();

void Header()
{
    Console.WriteLine("| Вариант | Среднее | ± | Вылеты, % | Среднее у выживших | Время, с |");
    Console.WriteLine("|---|---|---|---|---|---|");
}

void Row(string label, Func<ISkipStrategy> factory, double[]? kindProbs = null, bool parallel = true, int? iters = null,
    int? seedOverride = null)
{
    var s = FastEngine.Run(factory, iters ?? iterations, seedOverride ?? seed, parallel: parallel, kindProbs: kindProbs);
    Console.WriteLine(
        $"| {label} | {s.Mean:F2} | {s.StdErr:F2} | {s.FailRate * 100:F2} | {s.MeanSurvived:F2} | {s.Elapsed.TotalSeconds:F1} |");
}

ISkipStrategy Bayes(BayesOptions o) => new BayesSkipStrategy(o);
var def = new BayesOptions();

switch (mode)
{
    case "verify-field":
        FieldVerification.Run(iterations, seed);
        break;

    case "ten":
        CupBench.TopTen(iterations,seed);
        break;

    case "verify-cup":
        CupBench.Verify(iterations,seed);
        break;

    case "cup":
        CupBench.Run(iterations,seed,args.Contains("fresh"));
        break;

    case "replicas":
        Replicas.Run(iterations,seed);
        break;

    case "refined":
        PrecisionBench.Run(iterations,seed,args[3..],true);
        break;

    case "finals":
        Finals.Run(iterations,seed,args[3..]);
        break;

    case "verify-tight":
        UpperBound.VerifyTight(iterations,seed);
        break;

    case "tight":
        UpperBound.Tight(iterations,seed,args.Length>3 && args[3]!="crypto" ? int.Parse(args[3]) : 12,args.Contains("crypto"));
        break;

    case "verify-bound":
        UpperBound.Verify(iterations,seed);
        break;

    case "bound":
        UpperBound.Run(iterations, seed, args.Contains("crypto"));
        break;

    case "verify-forecast":
        PrecisionBench.Verify(iterations, seed);
        break;

    case "precision":
        PrecisionBench.Run(iterations, seed, args[3..]);
        break;

    case "forecast":
        ForecastBench.Run(iterations, seed, args[3..]);
        break;

    case "difficulty":
        Difficulty.Run(iterations, seed);
        break;

    case "ranking":
        Ranking.Run(iterations, seed);
        break;

    case "compare":
        Header();
        Row("Ходить всегда", () => new AlwaysAttendStrategy());
        Row("Оракул", () => new OracleStrategy());
        Row("Байес (по умолчанию)", () => new BayesSkipStrategy());
        Row("Solution.cs (файл под сдачу)", () => new Solution());
        Row("SolutionGolf.cs (минимум символов)", () => new G());
        break;

    case "risk":
        Header();
        foreach (double r in new[] { 0.5, 0.7, 0.85, 1.0, 1.2, 1.5 })
            Row($"risk={r}", () => Bayes(def with { RiskEarly = r, RiskLate = r }));
        foreach (var (e, l) in new[] { (0.5, 1.0), (0.7, 1.0), (1.0, 0.7), (1.0, 1.5), (1.5, 1.0), (0.7, 1.3), (1.3, 0.7) })
            Row($"risk {e}→{l}", () => Bayes(def with { RiskEarly = e, RiskLate = l }));
        break;

    case "stake":
        Header();
        Row("база", () => Bayes(def with { AskWorldStake = false, RateAsked = 0.6, RateNeverAsked = 0.6 }));
        Row("ставка в мире опроса", () => Bayes(def with { AskWorldStake = true, RateAsked = 0.6, RateNeverAsked = 0.6 }));
        foreach (var (a, n) in new[] { (0.5, 0.7), (0.5, 0.85), (0.5, 1.0), (0.4, 0.8), (0.6, 0.9) })
        {
            Row($"доли {a}/{n}", () => Bayes(def with { AskWorldStake = false, RateAsked = a, RateNeverAsked = n }));
            Row($"доли {a}/{n} + мир опроса", () => Bayes(def with { AskWorldStake = true, RateAsked = a, RateNeverAsked = n }));
        }
        foreach (double r in new[] { 0.8, 1.0, 1.2 })
            Row($"доли 0.5/0.85 + мир опроса, risk={r}",
                () => Bayes(def with { AskWorldStake = true, RateAsked = 0.5, RateNeverAsked = 0.85, RiskEarly = r, RiskLate = r }));
        break;

    case "robust":
        // Что будет, если в боевом движке типы правил распределены не 1/3–1/3–1/3.
        foreach (var probs in new[]
                 {
                     new[] { 1.0 / 3, 1.0 / 3 }, new[] { 0.6, 0.2 }, new[] { 0.15, 0.425 }, new[] { 0.05, 0.475 },
                     new[] { 0.8, 0.1 }, new[] { 1.0 / 3, 0.6 }, new[] { 1.0 / 3, 0.07 }
                 })
        {
            Console.WriteLine($"### Движок: случайный={probs[0]:F2}, копия={probs[1]:F2}, XOR={1 - probs[0] - probs[1]:F2}");
            Console.WriteLine();
            Header();
            Row("Оракул", () => new OracleStrategy(), probs);
            Row("Байес, веса 1/3 (по умолчанию)", () => Bayes(def with { AdaptivePrior = false }), probs);
            Row("Байес, веса как в движке", () => Bayes(def with { AdaptivePrior = false, PRandom = probs[0], PCopy = probs[1] }), probs);
            Row("Байес, веса подстраиваются", () => Bayes(def with { AdaptivePrior = true }), probs);
            Console.WriteLine();
        }
        break;

    case "golf":
        Header();
        Row("Solution.cs", () => new Solution());
        foreach (int k in new[] { 4000, 6000, 8000, 9999, 12000, 16000 })
            Row($"веса 5:2, K={k}", () => new GolfTune(k, 0));
        foreach (int k in new[] { 4000, 6000, 8000, 9999, 12000 })
            Row($"веса 3:2, K={k}", () => new GolfTune(k, 1));
        foreach (int k in new[] { 9, 10, 11, 12, 13 })
            Row($"порог по дню, d<{k}", () => new GolfTune(k, 2));
        break;

    case "contest":
        // Как в конкурсе: 1000 итераций, один поток, один экземпляр стратегии на все семестры.
        Header();
        for (int k = 0; k < 10; k++)
            Row($"Solution #{k}", () => new Solution(), parallel: false, iters: 1000, seedOverride: seed + k * 1000);
        for (int k = 0; k < 10; k++)
            Row($"SolutionGolf #{k}", () => new G(), parallel: false, iters: 1000, seedOverride: seed + k * 1000);
        break;

    default:
        Console.WriteLine("unknown mode");
        break;
}








