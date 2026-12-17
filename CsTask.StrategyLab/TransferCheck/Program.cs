extern alias submission;
using System.IO.Compression;
using System.Security.Cryptography;
using CsTask.StrategyLab;
using Host = CsTask.Student;
using HostSubject = CsTask.Contracts.Subject;
using Contest = submission::CsTask.Student;
using ContestSubject = submission::CsTask.Contracts.Subject;

// Запуск из CsTask.StrategyLab. Сверяем все три исходника и архив для сдачи.
var original = File.ReadAllText("Submission/TopTenSolution.cs");
var service = File.ReadAllText("../CsTask.Student/SkipStrategy.cs");
static string ClassBody(string source) => source[source.IndexOf('{')..].ReplaceLineEndings().Trim();
if (ClassBody(original) != ClassBody(service)) throw new Exception("Class body changed");
var hash = SHA256.HashData(File.ReadAllBytes("../CsTask.Student/SkipStrategy.cs"));
if (!hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes("../CsTask.Higher030/SkipStrategy.cs"))))
    throw new Exception("Source mismatch");
using (var zip = ZipFile.OpenRead("bin/Higher-0.30.zip"))
{
    foreach (string file in new[] { "SkipStrategy.cs", "Contracts.cs", "CsTask.Higher030.csproj" })
    {
        using var entry = zip.GetEntry(file)!.Open();
        if (!SHA256.HashData(entry).SequenceEqual(SHA256.HashData(File.ReadAllBytes("../CsTask.Higher030/" + file))))
            throw new Exception($"Archive mismatch: {file}");
    }
}
Console.WriteLine($"Class body and archive match, SHA-256={Convert.ToHexString(hash)}");

if (args.Contains("batches"))
{
    Batches.Run();
    return;
}

var rng = new Random(184395);
var check = new Comparison();
var oracle = new OracleStrategy();
var history = new FastHistory(100);
int sum = 0, oracleSum = 0, failures = 0, days = 0;
var counts = new int[7];
for (int i = 1; i <= 10000; i++)
{
    int seed = rng.Next();
    int coins = FastEngine.CreateRules(new Random(seed)).Count(r => r.Kind == RuleKind.Random);
    counts[coins]++;
    var score = FastEngine.RunSemester(check, history, new Random(seed), 100);
    days += score.LastDay;
    sum += score.Pleasure;
    if (score.Failed) failures++;
    oracleSum += FastEngine.RunSemester(oracle, history, new Random(seed), 100).Pleasure;
    if (i is 1000 or 10000)
    {
        Console.WriteLine($"n={i} days={days} score={sum/(double)i:F4} failed={failures} oracle={oracleSum/(double)i:F4} gap={(oracleSum-sum)/(double)i:F4} counts={string.Join(',', counts)}");
        if ((i == 1000 && (sum != 344372 || failures != 17)) ||
            (i == 10000 && (sum != 3441445 || failures != 152))) throw new Exception("Replay mismatch");
    }
}

static class Batches
{
    public static void Run()
    {
        var rng = new Random(819473);
        var seeds = Enumerable.Range(0, 1_000_000).Select(_ => rng.Next()).ToArray();
        int[] scores = new int[1000], oracleScores = new int[1000], fails = new int[1000];
        Parallel.For(0, 100, series =>
        {
            var strategy = new ContestBridge();
            var oracle = new OracleStrategy();
            var history = new FastHistory(100);
            for (int i = series * 10000; i < (series + 1) * 10000; i++)
            {
                var result = FastEngine.RunSemester(strategy, history, new Random(seeds[i]), 100);
                scores[i/1000] += result.Pleasure;
                if (result.Failed) fails[i/1000]++;
                oracleScores[i/1000] += FastEngine.RunSemester(oracle, history, new Random(seeds[i]), 100).Pleasure;
            }
        });
        Console.WriteLine($"First half mean={scores.Take(500).Sum()/500000.0:F4} fails={fails.Take(500).Sum()}");
        Console.WriteLine($"All mean={scores.Sum()/1e6:F6} oracle={oracleScores.Sum()/1e6:F6} fails={fails.Sum()}");
        foreach (int blocks in new[] {1, 10})
        {
            var sums = scores.Chunk(blocks).Select(g => g.Sum()).ToArray();
            int limit = blocks == 1 ? 344372 : 3441445;
            int n = sums.Length;
            double mean = sums.Average();
            double sd = Math.Sqrt(sums.Sum(x => (x-mean)*(x-mean))/(n-1))/(blocks*1000);
            Console.WriteLine($"size={blocks*1000} series={n} SD={sd:F4} atOrBelow={sums.Count(x => x<=limit)} min={sums.Min()/(blocks*1000.0):F4} max={sums.Max()/(blocks*1000.0):F4}");
        }
    }

    private sealed class ContestBridge : ISkipStrategy, Contest.IReadOnlyStudentHistory
    {
        private readonly Contest.SkipStrategy strategy = new();
        private IReadOnlyStudentHistory source = null!;
        public string Name => strategy.Name;
        public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
        {
            source = history;
            return strategy.DecideDay(day, this);
        }
        public bool Attended(int day, ContestSubject subject) => source.Attended(day, (Subject)subject);
        public bool? WasAsked(int day, ContestSubject subject) => source.WasAsked(day, (Subject)subject);
    }
}

sealed class Comparison : ISkipStrategy, Contest.IReadOnlyStudentHistory
{
    // У сервиса новый объект на семестр. Конкурсный вариант переиспользуем.
    private Host.SkipStrategy student = null!;
    private Host.StudentHistory journal = null!;
    private readonly Contest.SkipStrategy submitted = new();
    private readonly TopTenStrategy reference = new();
    private int semester;
    public string Name => "TransferCheck";

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        if (day == 1)
        {
            semester++;
            student = new();
            journal = new();
        }
        else
        {
            for (int j = 0; j < 6; j++)
            {
                if (!history.Attended(day - 1, (Subject)j)) continue;
                journal.SetAttended(day - 1, (HostSubject)j);
                if (history.WasAsked(day - 1, (Subject)j) == true)
                    journal.SetAsked(day - 1, (HostSubject)j);
            }
        }
        var actual = student.DecideDay(day, journal);
        var contest = submitted.DecideDay(day, this);
        var expected = reference.DecideDay(day, history);
        if (!actual.SequenceEqual(expected) || !contest.SequenceEqual(expected))
            throw new Exception($"Decision mismatch at semester {semester}, day {day}");
        return actual;
    }
    public bool Attended(int day, ContestSubject subject) => journal.Attended(day, (HostSubject)subject);
    public bool? WasAsked(int day, ContestSubject subject) => journal.WasAsked(day, (HostSubject)subject);
}
