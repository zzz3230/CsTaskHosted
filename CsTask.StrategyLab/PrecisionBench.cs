namespace CsTask.StrategyLab;

// Только для измерения качества. Стратегия получает исключительно FastHistory.
static class PrecisionBench
{
    static readonly int[] Rows = Enumerable.Range(1,63).Where(x => int.PopCount(x) <= 2).ToArray();
    static readonly int[] Predictions = Enumerable.Range(0,64).Select(x =>
        Rows.Select((r,j) => (int.PopCount(x&r)&1)<<j).Sum()).ToArray();
    static readonly int Copies = Rows.Select((r,j) => int.PopCount(r)==1 ? 1<<j : 0).Sum();

    static int Step(int[] graph, int y)
    {
        int next = 0;
        for (int j=0; j<6; j++) next |= (int.PopCount(graph[j]&y)&1)<<j;
        return next;
    }

    // Вероятность конкретной расстановки k монеток умножается на C(6,k).
    // Детерминированные строки имеют условные веса 5/60 и 2/60.
    public static double OracleMean()
    {
        int[] choose = [1,6,15,20,15,6,1];
        double result = 0;
        for (int k=0; k<=6; k++)
        {
            int[] graph = new int[6];
            double Enumerate(int i)
            {
                if (i<6)
                {
                    double total = 0;
                    foreach (int row in Rows)
                    {
                        graph[i] = row;
                        total += (int.PopCount(row)==1 ? 5 : 2)*Enumerate(i+1);
                    }
                    return total/60;
                }
                Span<int> impulses = stackalloc int[6];
                for (int j=0; j<k; j++) impulses[j] = 1<<j;
                int active = (1<<k)-1;
                double points = 700-100*k;
                for (int d=1; d<6 && active!=63; d++)
                {
                    int reached = 0;
                    for (int j=0; j<k; j++) reached |= impulses[j] = Step(graph,impulses[j]);
                    points -= 0.5*(100-d)*int.PopCount(reached & ~active);
                    active |= reached;
                }
                return points;
            }
            double mean = k==0 ? 700 : Enumerate(k);
            Console.WriteLine($"k={k} oracle={mean:F6}");
            result += choose[k]*Math.Pow(2,6-k)*mean/729;
        }
        return result;
    }

    sealed class Trial
    {
        readonly int[] graph = new int[6], outcomes = new int[101], masks = new int[6];
        readonly double[] rates = new double[6];
        readonly FastHistory history = new(100);
        int oracle;
        public double Control { get; private set; }
        public void Generate(int seed)
        {
            var rng = new Random(seed);
            var rules = FastEngine.CreateRules(rng);
            int coins = 0;
            for (int j=0; j<6; j++)
            {
                var r = rules[j];
                graph[j] = r.Kind switch
                {
                    RuleKind.Random => 0, RuleKind.CopyA => 1<<r.A, _ => (1<<r.A)|(1<<r.B)
                };
                if (graph[j]==0) coins |= 1<<j;
            }
            oracle = 100;
            for (int day=1; day<=100; day++)
            {
                int y = Step(graph,outcomes[day-1]);
                for (int bits=coins; bits!=0; bits &= bits-1)
                    if (rng.NextDouble()>0.5) y |= bits & -bits;
                outcomes[day] = y;
                oracle += 6-int.PopCount(y|coins);
            }
            ReadOnlySpan<int> b = [17,17,12,7,3,-1,-5];
            Control = oracle/20.0 + b[int.PopCount(coins)] -
                (377.151448681603/20 + (17*64+17*192+12*240+7*160+3*60-12-5)/729.0);
            // Оценка цены вылета зависит от других строк, собственная всегда заменена монеткой.
            for (int i=0; i<6; i++)
            {
                int save = graph[i];
                graph[i] = 0;
                int sources = coins | (1<<i);
                int active = sources;
                for (int bits=sources; bits!=0; bits &= bits-1)
                {
                    int impulse = bits & -bits;
                    for (int d=1; d<6 && active!=63 && impulse!=0; d++)
                        active |= impulse = Step(graph,impulse);
                }
                rates[i] = 7 - 0.5*(int.PopCount(active)+int.PopCount(sources));
                graph[i] = save;
            }
            Array.Fill(masks,(1<<21)-1);
        }

        public (int Raw,double Centered) Play(ISkipStrategy strategy)
        {
            history.Clear();
            int score = 0;
            double correction = 0;
            for (int day=1; day<=100; day++)
            {
                var go = strategy.DecideDay(day,history);
                int attended = 0, yes = Predictions[outcomes[day-1]], y = outcomes[day];
                for (int j=0; j<6; j++)
                {
                    if (go[j]) attended |= 1<<j;
                    else
                    {
                        bool failed = (y & (1<<j))!=0;
                        if (day<=25)
                        {
                            int m = masks[j], pos = yes & m;
                            double r = Math.ScaleB(30,1-day);
                            double p = (0.5*r+2*int.PopCount(pos)+3*int.PopCount(pos & Copies)) /
                                (r+2*int.PopCount(m)+3*int.PopCount(m & Copies));
                            correction += ((failed ? 1 : 0)-p)*(score+(101-day)*rates[j]);
                        }
                        if (failed) return (0,correction-oracle);
                        score++;
                    }
                    if (day<=25) masks[j] &= (y & (1<<j))!=0 ? yes : ~yes;
                }
                history.Set(day,attended,y);
                score++;
            }
            return (score,score+correction-oracle);
        }
    }

    public static void Verify(int n, int seed)
    {
        var rng = new Random(seed);
        var trial = new Trial();
        var history = new FastHistory(100);
        string[] variants = ["Base", "Simple", "Linear-256", "Joint-32", "Hybrid-16", "Rollout-8","Marginal-512"];
        foreach (var spec in variants)
        {
            var actual = ForecastBench.Create(spec);
            var reference = ForecastBench.Create(spec == "Simple" ? "Base" : spec);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int[] seeds = Enumerable.Range(0,n).Select(_ => rng.Next()).ToArray();
            var results = new int[n];
            for (int i=0; i<n; i++)
                results[i] = FastEngine.RunSemester(reference, history, new Random(seeds[i]), 100).Pleasure;
            watch.Stop();
            for (int i=0; i<n; i++)
            {
                trial.Generate(seeds[i]);
                var (raw, centered) = trial.Play(actual);
                if (raw != results[i] || !double.IsFinite(centered))
                    throw new InvalidOperationException($"{spec} seed={seeds[i]}: {raw} vs {results[i]}");
            }
            Console.WriteLine($"{spec} OK, {n} FastEngine semesters in {watch.Elapsed.TotalSeconds:F3}s");
        }
    }

    public static void Run(int n,int seed,string[] variants, bool refine=false)
    {
        if (n < 2) throw new ArgumentOutOfRangeException(nameof(n));
        double oracle = OracleMean();
        Console.WriteLine($"Oracle={oracle:F8}");
        var rng = new Random(seed);
        int[] seeds = Enumerable.Range(0,n).Select(_=>rng.Next()).ToArray();
        var baseline = new double[n];
        Console.WriteLine("| Метод | Баллы | Вылеты % | Оценка | SE | Δ | SE Δ | Секунды |");
        string first = refine ? "Linear-256" : "Base";
        foreach (string spec in new[]{first}.Concat(variants))
        {
            var raw = new int[n];
            var adjusted = new double[n];
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Parallel.For(0,(n+999)/1000,b =>
            {
                var strategy = ForecastBench.Create(spec);
                var trial = new Trial();
                for (int i=b*1000; i<Math.Min(n,(b+1)*1000); i++)
                {
                    trial.Generate(seeds[i]);
                    (raw[i],adjusted[i]) = trial.Play(strategy);
                    if (refine) adjusted[i] += trial.Control;
                }
            });
            watch.Stop();
            if (spec==first) baseline = adjusted;
            double avg = adjusted.Average(), delta = avg-baseline.Average();
            double se = Math.Sqrt(adjusted.Average(x=>(x-avg)*(x-avg))/(n-1));
            double paired = Math.Sqrt(adjusted.Zip(baseline,(x,y)=>Math.Pow(x-y-delta,2)).Average()/(n-1));
            Console.WriteLine($"| {spec} | {raw.Average():F4} | {100.0*raw.Count(x=>x==0)/n:F4} | {avg+oracle:F6} | {se:F6} | {delta:F6} | {paired:F6} | {watch.Elapsed.TotalSeconds:F2} |");
        }
    }
}
