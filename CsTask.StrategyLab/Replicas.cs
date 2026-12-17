namespace CsTask.StrategyLab;

// Одни и те же исходы для всех политик. После дня 14 все варианты
// пропускают каждую пару с непустым единогласным прогнозом молчания.
static class Replicas
{
    static readonly int[] Rows = Enumerable.Range(1,63).Where(x=>int.PopCount(x)<=2)
        .OrderBy(x=>int.PopCount(x)).ToArray();
    static readonly int[] Yes = Enumerable.Range(0,64).Select(x=>
        Rows.Select((r,j)=>(int.PopCount(x&r)&1)<<j).Sum()).ToArray();
    const int Block=100;
    record Policy(string Family,double Risk);
    static readonly Policy[] Policies = new double[]{35,50,100,130,150,180,200,225,250,275,300,325,350,375,400,450,500,550,600,700,900,1100}
        .Select(r=>new Policy("fixed",r)).Concat(
        new[]{"base","ask","count"}.SelectMany(f=>new double[]{.12,.35,.48,.6,.7,.8,.85,.9,.95,1,1.05,1.1,1.2,1.3,1.5,1.8,2,3}
            .Select(r=>new Policy(f,r)))).ToArray();

    internal static int Count => Policies.Length;
    internal static int Replay(int seed,Span<int> scores)
    {
        var rng=new Random(seed);
        var rules=FastEngine.CreateRules(rng);
        Span<int> graph=stackalloc int[6], live=stackalloc int[6], odds=stackalloc int[6];
        Span<double> rates=stackalloc double[6];
        int coins=0;
        for(int j=0;j<6;j++)
        {
            var r=rules[j];
            graph[j]=r.Kind switch { RuleKind.Random=>0,RuleKind.CopyA=>1<<r.A,_=>(1<<r.A)|(1<<r.B) };
            if (graph[j]==0) coins|=1<<j;
        }
        live.Fill((1<<21)-1);
        scores.Fill(100);
        int prev=0,seen=0,oracle=100,late=0;
        for(int day=1;day<=100;day++)
        {
            int asked=0, possible=0;
            double sum=0, mix=0;
            for(int j=0;j<6;j++)
            {
                int row=graph[j];
                if(row==0 ? rng.NextDouble()>0.5 : int.PopCount(row&prev)%2!=0) asked|=1<<j;
                int m=live[j];
                if(m==0) continue;
                if(day<=14)
                {
                    int w=2*int.PopCount(m)+3*int.PopCount(m&63);
                    int mass=w<<(day-1);
                    odds[j]=15+mass;
                    double det=(double)mass/(mass+30);
                    sum+=det;
                    rates[j]=det*((seen&(1<<j))==0 ? .7 : .5);
                    mix+=rates[j];
                }
                if ((m&Yes[prev])==0) possible|=1<<j;
                live[j]&=(asked&(1<<j))!=0 ? Yes[prev] : ~Yes[prev];
            }
            oracle+=6-int.PopCount(asked|coins);
            if(day>14)
            {
                if((possible&asked)!=0) scores.Clear();
                late+=int.PopCount(possible);
            }
            else if(day>=2 && possible!=0)
            {
                for(int v=0;v<Policies.Length;v++)
                {
                    int points=scores[v];
                    if(points==0) continue;
                    var p=Policies[v];
                    int skips=0;
                    for(int bits=possible;bits!=0;bits&=bits-1)
                    {
                        int j=int.TrailingZeroCount(bits);
                        double stake=p.Family switch
                        {
                            "fixed"=>1,
                            "base"=>points+(101-day)*sum*.6,
                            "ask"=>points+(101-day)*(mix-rates[j]),
                            _=>points+(101-day)*sum*.5
                        };
                        if(odds[j]>15*p.Risk*stake) skips|=1<<j;
                    }
                    scores[v]=(skips&asked)==0 ? points+int.PopCount(skips) : 0;
                }
            }
            prev=asked;
            seen|=asked;
        }
        for(int i=0;i<scores.Length;i++) if(scores[i]>0) scores[i]+=late;
        return oracle;
    }

    public static void Run(int n,int seed)
    {
        if(n<10000 || n%10000!=0) throw new ArgumentException();
        int columns=Policies.Length+2;
        var rng=new Random(seed);
        int[] seeds=Enumerable.Range(0,n).Select(_=>rng.Next()).ToArray();
        int[][] records=new int[n/Block][];
        int[] checks=Policies.Select((p,i)=>(p,i)).Where(x=>x.p.Risk==1).Select(x=>x.i).ToArray();
        Parallel.For(0,records.Length,b=>
        {
            var target=new GraphStrategy();
            var history=new FastHistory(100);
            int[] totals=records[b]=new int[2*columns];
            int[] temp=new int[columns];
            for(int i=b*Block;i<(b+1)*Block;i++)
            {
                int s=seeds[i];
                temp[0]=FastEngine.RunSemester(target,history,new Random(s),100).Pleasure;
                temp[1]=Replay(s,temp.AsSpan(2));
                if(i<10000)
                {
                    foreach(int j in checks)
                    {
                        var f=Policies[j].Family;
                        var options=new BayesOptions{AdaptivePrior=false,AskWorldStake=f=="ask",
                            RateAsked=f=="base"?.6:.5,RateNeverAsked=f=="ask"?.7:f=="base"?.6:.5};
                        int score=FastEngine.RunSemester(new BayesSkipStrategy(options),history,new Random(s),100).Pleasure;
                        if(score!=temp[j+2]) throw new ArithmeticException($"{f} {s} {score} vs {temp[j+2]}");
                    }
                    int o=FastEngine.RunSemester(new OracleStrategy(),history,new Random(s),100).Pleasure;
                    if(o!=temp[1]) throw new ArithmeticException($"oracle {s}");
                }
                for(int j=0;j<columns;j++) { totals[j]+=temp[j]; if(temp[j]==0) totals[j+columns]++; }
            }
        });
        string path=Path.Combine(AppContext.BaseDirectory,"replicas.csv");
        using var writer=new StreamWriter(path);
        string[] labels=["linear","oracle",..Policies.Select(p=>$"{p.Family}{p.Risk}")];
        writer.WriteLine(string.Join(',',labels.Concat(labels.Select(x=>"fail_"+x))));
        foreach(var row in records) writer.WriteLine(string.Join(',',row));
        Console.WriteLine($"{records.Length} blocks, {columns} columns. {path}");
    }
}
