namespace CsTask.StrategyLab;

internal static class CupBench
{
    internal static readonly double[] Scales=[1,.75,.80,.85,.88,.90,.92,.94,.96,.97,.98,.99,.995,1.005,1.01,1.02,1.03,1.04,1.06,1.08,1.10,1.12,1.15,1.20,1.25];
    internal const int Block=100;

    // Наблюдаемые оценки отрыва от Linear и от более осторожного Байеса.
    static void Semester(int seed,GraphStrategy graph,Span<int> scores,Span<double> relative,Span<double> rival,bool topTen=false)
    {
        var rng=new Random(seed);
        var rules=FastEngine.CreateRules(rng);
        int n=scores.Length;
        Span<double> ask=stackalloc double[6];
        Span<int> points=stackalloc int[n+1], skips=stackalloc int[n+1];
        Span<double> odds=stackalloc double[6],cost=stackalloc double[6];
        int prev=0,tail=0;
        points.Clear();
        relative.Clear();
        rival.Clear();
        for(int d=1;d<=100;d++)
        {
            graph.CupDay(d,prev,odds,cost,out double basic);
            int asked=0;
            for(int j=0;j<6;j++)
            {
                var r=rules[j];
                if(r.Kind switch
                {
                    RuleKind.Random => rng.NextDouble()>.5,
                    RuleKind.CopyA => ((prev>>r.A)&1)!=0,
                    _ => (((prev>>r.A)^(prev>>r.B))&1)!=0
                }) asked|=1<<j;
            }
            prev=asked;
            if(d>14)
            {
                int s=TournamentStrategy.Skip(1,0,odds,cost);
                if ((s&asked)!=0)
                {
                    for(int i=0;i<=n;i++) points[i]=-1;
                    break;
                }
                tail+=int.PopCount(s);
                continue;
            }
            if(topTen) graph.ReferenceCosts(d,ask);
            for(int i=0;i<n;i++)
                skips[i]=points[i]<0 ? 0 : topTen ?
                    TopTenStrategy.Decide(i,points[i],odds,cost,basic,ask) :
                    TournamentStrategy.Skip(Scales[i],points[i],odds,cost);
            skips[n]=0;
            if(points[n]>=0)
                for(int j=0;j<6;j++)
                    if(odds[j]>basic+points[n]) skips[n]|=1<<j;
            for(int i=0;i<n;i++)
            {
                if(points[i]<0 || (asked&skips[i])==0) continue;
                if(points[0]>=0) relative[i]=TournamentStrategy.Lost(skips[i],skips[0],points[0],odds,cost);
                if(points[n]>=0) rival[i]=TournamentStrategy.Lost(skips[i],skips[n],points[n],odds,cost);
            }
            for(int i=0;i<=n;i++)
                if(points[i]>=0) points[i]=(skips[i]&asked)!=0 ? -1 : points[i]+int.PopCount(skips[i]);
        }
        for(int i=0;i<n;i++)
        {
            scores[i]=points[i]<0 ? 0 : 100+points[i]+tail;
            if(points[i]<0) continue;
            relative[i]=points[0]<0 ? scores[i] : points[i]-points[0];
            rival[i]=points[n]<0 ? scores[i] : points[i]-points[n];
        }
    }

    public static void TopTen(int n,int seed)
    {
        if(n<10000 || n%10000!=0) throw new ArgumentException();
        int m=TopTenStrategy.Count;
        var rng=new Random(seed);
        var seeds=Enumerable.Range(0,n).Select(_=>rng.Next()).ToArray();
        int[][] rows=new int[n/Block][];
        Parallel.For(0,rows.Length,b=>
        {
            var history=new FastHistory(100);
            var graph=new GraphStrategy();
            int[] scores=new int[m], totals=rows[b]=new int[2*m];
            double[] relative=new double[m],rival=new double[m];
            for(int i=b*Block;i<(b+1)*Block;i++)
            {
                Semester(seeds[i],graph,scores,relative,rival,true);
                for(int j=0;j<m;j++)
                {
                    totals[j]+=scores[j];
                    if(scores[j]==0) totals[j+m]++;
                    if(i>=100) continue;
                    var test=new TopTenStrategy(j);
                    int actual=FastEngine.RunSemester(test,history,new Random(seeds[i]),100).Pleasure;
                    if(actual!=scores[j]) throw new ArithmeticException($"day replay {i}, {j}");
                }
            }
        });
        string path=Path.Combine(AppContext.BaseDirectory,$"ten-{seed}.csv");
        using var writer=new StreamWriter(path);
        writer.WriteLine(string.Join(',',Enumerable.Range(0,m).Select(TopTenStrategy.Label)));
        foreach(var row in rows) writer.WriteLine(string.Join(',',row));
        Console.WriteLine($"{n} semesters, {m} variants, {path}");
    }

    public static void Verify(int n,int seed)
    {
        int[] seeds=Enumerable.Range(0,n).ToArray();
        var rng=new Random(seed);
        for(int i=0;i<n;i++) seeds[i]=rng.Next();
        var dir=AppContext.BaseDirectory;
        var blocks=File.ReadLines(Path.Combine(dir,"cup.csv")).Skip(1)
            .Select(s=>s.Split(',').Select(double.Parse).ToArray()).ToArray();
        var checks=File.ReadAllLines(Path.Combine(dir,"cup-check.csv"));
        int[] scaleCounts=new int[Scales.Length];
        Parallel.ForEach(checks,line=>
        {
            var strategy=new TournamentStrategy();
            var history=new FastHistory(100);
            int[] indices=line.Split(',').Select(int.Parse).ToArray();
            if(indices.Length!=100) throw new InvalidDataException();
            double gap=0;
            bool locked=false;
            for(int b=0;b<100;b++)
            {
                locked |= gap>=700;
                double scale=locked ? 1 : b>=80 && gap<300 ? 1.25 : 1.15;
                int j=Array.IndexOf(Scales,scale);
                int sum=0;
                for(int k=0;k<Block;k++)
                {
                    int s=seeds[indices[b]*Block+k];
                    sum+=FastEngine.RunSemester(strategy,history,new Random(s),100).Pleasure;
                    if(strategy.CurrentScale!=scale) throw new ArithmeticException($"Block {b} scale");
                }
                var row=blocks[indices[b]];
                if(sum!=row[j]) throw new ArithmeticException($"Block {b} score");
                gap+=row[2*Scales.Length+j];
                Interlocked.Increment(ref scaleCounts[j]);
            }
        });
        Console.WriteLine($"OK: {checks.Length} complete series. Blocks by scale: {string.Join(',',scaleCounts)}");
    }

    public static void Run(int n,int seed,bool fresh=false)
    {
        if(n<10000 || n%10000!=0) throw new ArgumentException();
        var rng=new Random(seed);
        int[] seeds=Enumerable.Range(0,n).Select(_=>rng.Next()).ToArray();
        int m=Scales.Length;
        double[][] rows=new double[n/Block][];
        int[][]? peers=fresh ? new int[n/Block][] : null;
        Parallel.For(0,rows.Length,b=>
        {
            var graph=new GraphStrategy();
            var history=new FastHistory(100);
            double[] totals=rows[b]=new double[m*4], relative=new double[m], rival=new double[m];
            int[] scores=new int[m];
            int columns=Replicas.Count+2;
            int[] tmp=new int[columns];
            if(peers!=null) peers[b]=new int[2*columns];
            for(int i=b*Block;i<(b+1)*Block;i++)
            {
                Semester(seeds[i],graph,scores,relative,rival);
                if(peers!=null)
                {
                    tmp[0]=scores[0];
                    tmp[1]=Replicas.Replay(seeds[i],tmp.AsSpan(2));
                    for(int j=0;j<columns;j++)
                    {
                        peers[b][j]+=tmp[j];
                        if(tmp[j]==0) peers[b][j+columns]++;
                    }
                }
                for(int j=0;j<m;j++)
                {
                    totals[j]+=scores[j];
                    if(scores[j]==0) totals[j+m]++;
                    totals[j+2*m]+=relative[j];
                    totals[j+3*m]+=rival[j];
                    if(i<1000 && j%4==0)
                    {
                        var test=new GraphStrategy(scale:Scales[j]);
                        int expected=FastEngine.RunSemester(test,history,new Random(seeds[i]),100).Pleasure;
                        if(expected!=scores[j]) throw new ArithmeticException($"seed={seeds[i]} scale={Scales[j]} expected={expected} actual={scores[j]}");
                    }
                }
            }
        });
        if(peers!=null)
        {
            using var output=new StreamWriter(Path.Combine(AppContext.BaseDirectory,"fresh-peers.csv"));
            foreach(var row in peers) output.WriteLine(string.Join(',',row));
        }
        string path=Path.Combine(AppContext.BaseDirectory,fresh ? "fresh-cup.csv" : "cup.csv");
        using var writer=new StreamWriter(path);
        writer.WriteLine(string.Join(',',Scales));
        foreach(var row in rows) writer.WriteLine(string.Join(',',row));
        Console.WriteLine($"{rows.Length} blocks, {m} variants: {path}");
    }
}


