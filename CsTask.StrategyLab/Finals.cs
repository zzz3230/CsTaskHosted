namespace CsTask.StrategyLab;

internal static class Finals
{
    internal static void Run(int n,int seed,string[] specs)
    {
        const int size=10000;
        if (n<size || n%size!=0 || specs.Length==0) throw new ArgumentException();
        int count=n/size;
        var random = new Random(seed);
        int[] seeds=Enumerable.Range(0,n).Select(_=>random.Next()).ToArray();
        double[]? reference=null;
        foreach (var spec in specs)
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var totals=new double[count];
            var fails=new int[count];
            var blocks=new double[10*count];
            Parallel.For(0,count,b=>
            {
                var history=new FastHistory(100);
                var strategy=ForecastBench.Create(spec);
                int sum=0, failed=0, partial=0;
                for (int i=0; i<size; i++)
                {
                    var r=FastEngine.RunSemester(strategy,history,new Random(seeds[size*b+i]),100);
                    sum+=r.Pleasure;
                    partial+=r.Pleasure;
                    if (r.Failed) failed++;
                    if (i%1000==999)
                    {
                        blocks[b*10+i/1000]=partial/1000.0;
                        partial=0;
                    }
                }
                totals[b]=sum/(double)size;
                fails[b]=failed;
            });
            timer.Stop();
            reference??=totals;
            var diff=totals.Zip(reference,(x,y)=>x-y).ToArray();
            int worst=Array.IndexOf(totals,totals.Min());
            double[] sorted=totals.Order().ToArray();
            double avg=totals.Average();
            double sd=Math.Sqrt(totals.Average(x=>(x-avg)*(x-avg)));
            Console.WriteLine($"{spec} n={count} mean={avg:F5} sd={sd:F4} min={sorted[0]:F4} worstIndex={worst} worstFails={fails[worst]} P05={sorted[(count-1)/20]:F4} median={(sorted[(count-1)/2]+sorted[count/2])/2:F4} max={sorted[^1]:F4} avgFails={fails.Average():F3} wins={diff.Count(x=>x>0)} >=346.60={totals.Count(x=>x>=346.60)} blockMin={blocks.Min():F3} time={timer.Elapsed.TotalSeconds:F2}s");
        }
    }
}
