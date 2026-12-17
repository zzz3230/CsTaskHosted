namespace CsTask.StrategyLab;

// Усиленная граница. Семестр после дня Horizon считаем известным, как в опыте 08.
internal sealed partial class UpperBound
{
    const int Horizon = 23;
    const int Scale = 100000;
    static int Mass(int m) => 2*int.PopCount(m)+3*int.PopCount(m&63);
    readonly int[] backup = new int[6];
    int startCount;
    bool verify;

    int Uniform(int bound)
    {
        uint x;
        ulong p;
        do
        {
            x = (uint)(Byte() | Byte()<<8 | Byte()<<16 | Byte()<<24);
            p = (ulong)x*(uint)bound;
        } while ((uint)p < (1UL<<32)%(uint)bound);
        return (int)(p>>32);
    }

    int Posterior(int mask,int day)
    {
        if (mask==0) return 0;
        int n = Uniform(30 + (Mass(mask)<<day))-30;
        if (n<0) return 0;
        n >>= day;
        int c = 5*int.PopCount(mask&63);
        int pool = n<c ? mask&63 : mask&~63;
        int rank = n<c ? n/5 : (n-c)/2;
        while (rank-->0) pool &= pool-1;
        return Rows[int.TrailingZeroCount(pool)];
    }

    // Доступная политика продолжения. Поправка (индикатор вылета - p)*K
    // имеет нулевое среднее. p*K округляем вверх, тем самым занижая цену.
    int Continuation(int i,int day,int y,int random,ReadOnlySpan<int> later,bool reuse,out bool survived)
    {
        Span<int> live = stackalloc int[6];
        masks.CopyTo(live);
        live[i] = 0;
        int score = 100, correction = 0;
        survived = false;
        for (int d=day; d<=Horizon; d++)
        {
            int z = y, positive = 0;
            if (d>day)
            {
                positive = Yes[y];
                int noise = reuse ? flips[d] : Byte();
                z = noise & random;
                for (int j=0; j<6; j++) z |= (int.PopCount(graph[j]&y)&1)<<j;
            }
            int count = 0;
            for (int j=0; j<6; j++) if (live[j]!=0) count++;
            if (d==day) count = startCount-1;
            for (int j=d==day ? i+1 : 0; j<6; j++)
            {
                int m = live[j];
                if (d==day ? later[j]==0 : m==0) continue;
                bool asked = (z&(1<<j))!=0;
                if (d>day && (m&positive)!=0)
                {
                    live[j] &= asked ? positive : ~positive;
                    continue;
                }
                int den = d==day ? later[j] : Denominator(m,d);
                if (asked) live[j] = 0;
                int price = score + (101-d)*(count-1)*3/5;
                if (den<=15*price) continue;
                correction -= (int)((15L*price*Scale+den+14)/(den+15));
                if (asked) return price*Scale+correction;
                score++;
            }
            y = z;
        }
        survived = true;
        return score*Scale+correction+Tail2(y,random,Horizon)*(Scale/2);
    }

    // При всех исходах сегодняшних пар, кроме i, альтернативный мир имеет
    // те же правдоподобия остальных строк. На первом проходе используем их исходные значения.
    (int cost,int slope) Quote(int i,int day,int z,ReadOnlySpan<int> den,int samples)
    {
        long sum = 0;
        int survived = 0;
        graph.CopyTo(backup,0);
        graph[i] = 0;
        for (int k=0; k<samples; k++)
        {
            int random = coins | (1<<i);
            if (k>0)
            {
                random = 0;
                for (int j=0; j<6; j++)
                {
                    graph[j] = j==i ? 0 : Posterior(masks[j],day);
                    if (graph[j]==0) random |= 1<<j;
                }
            }
            int cost = Continuation(i,day,z|(1<<i),random,den,k==0,out bool ok);
            if (verify && (cost<0 || k==0 && SlowQuote(i,day)!=(cost,ok)))
                throw new ArithmeticException($"Quote mismatch day={day} subject={i}");
            sum += cost;
            if (ok) survived++;
        }
        backup.CopyTo(graph,0);
        return ((int)(sum/samples),survived*Scale/samples);
    }

    (int x,int k,int oracle) TightSample(int samples)
    {
        Generate();
        for (int d=D+1; d<=Horizon; d++) flips[d] = Byte()&63;
        int state=0, baseline=0, n=0;
        Span<int> den = stackalloc int[6];
        Span<(int den,int cost,int slope)> options = stackalloc (int,int,int)[6*Horizon];
        for (int d=1; d<=Horizon; d++)
        {
            int z = Step(state,d,coins), pos = Yes[state];
            baseline += 6-int.PopCount(coins|z);
            startCount = 0;
            for (int j=0; j<6; j++)
            {
                int m = masks[j];
                if (m!=0) startCount++;
                den[j] = (m&pos)==0 && m!=0 ? Denominator(m,d) : 0;
                masks[j] &= (z&(1<<j))==0 ? ~pos : pos;
            }
            for (int j=0; j<6; j++)
            {
                if (den[j]<=1500 || (z&(1<<j))!=0) continue;
                var (cost,slope) = Quote(j,d,z,den,den[j]<15*660 ? samples : 1);
                options[n++] = (den[j],cost,slope);
            }
            state = z;
        }
        Span<int> dp = stackalloc int[6*Horizon+1];
        for (int a=0; a<=n; a++) dp[a] = a*Scale;
        for (int t=n-1; t>=0; t--)
        {
            var (q,cost,slope) = options[t];
            for (int a=0; a<=t; a++)
                dp[a] = Math.Max(dp[a],dp[a+1]-(int)(15L*(cost+a*slope)/q));
        }
        if (verify)
        {
            // Второй порядок обхода. Для каждого числа прогулов храним лучшую сумму.
            int[] best = new int[n+1];
            Array.Fill(best,-1000000000);
            best[0]=0;
            for (int t=0; t<n; t++)
            {
                var (denom,cost,slope)=options[t];
                for (int a=t; a>=0; a--)
                    best[a+1]=Math.Max(best[a+1],best[a]+Scale-(int)(15L*(cost+a*slope)/denom));
            }
            if (best.Max()!=dp[0]) throw new ArithmeticException("DP mismatch");
        }
        return (dp[0]-baseline*Scale,int.PopCount(coins),Forward2(0,coins,100)+200);
    }

    // Воспроизводим опрос в альтернативном мире от первого дня.
    // Решение о прогуле всегда вычисляется до чтения текущего исхода.
    (int,bool) SlowQuote(int target,int day)
    {
        int[] live=Enumerable.Repeat(All,6).ToArray();
        int score=100,penalty=0,y=0;
        int random=coins|(1<<target);
        for (int d=1; d<=Horizon; d++)
        {
            int z=0;
            int count=live.Count(m=>m!=0)-(d==day ? 1 : 0);
            for (int j=0; j<6; j++)
            {
                int m=live[j], price=score+(101-d)*(count-1)*3/5;
                int den=Denominator(m,d);
                bool skip=(d>day || d==day && j>target) && m!=0 &&
                    (m&Yes[y])==0 && den>15*price;
                int row=d<day ? backup[j] : graph[j];
                bool ask=j==target && d==day ||
                    (row==0 ? (flips[d]&(1<<j))!=0 : int.PopCount(row&y)%2!=0);
                if (skip)
                {
                    penalty+=(int)decimal.Ceiling(15m*price*Scale/(den+15));
                    if (ask) return (price*Scale-penalty,false);
                    score++;
                }
                if (ask) z|=1<<j;
                live[j]&=ask ? Yes[y] : ~Yes[y];
            }
            y=z;
        }
        return (score*Scale-penalty+Forward2(y,random,100-Horizon)*(Scale/2),true);
    }

    public static void VerifyTight(int n,int seed)
    {
        var t = new UpperBound(seed) { verify=true };
        for (int i=0; i<n; i++) t.TightSample(12);
        Console.WriteLine($"Continuation, tail and forward DP OK, n={n}");
    }

    public static void Tight(int n,int seed,int samples,bool crypto)
    {
        if (samples is <1 or >1000 || n<2) throw new ArgumentOutOfRangeException();
        var values = new (int x,int k,int oracle)[n];
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0,(n-1)/Batch+1,b =>
        {
            var trial = new UpperBound(crypto ? null : checked(seed+b));
            for (int i=b*Batch; i<Math.Min(n,(b+1)*Batch); i++) values[i] = trial.TightSample(samples);
        });
        double mean = values.Average(t=>t.x)/(double)Scale;
        Console.WriteLine($"samples={samples} crypto={crypto} upperEstimate={377.151448682+mean:F7} elapsed={watch.Elapsed.TotalSeconds:F2}");
        // Y = X + oracle(graph)/20 + b[k]. E[b] известно по биномиальным весам.
        int[] b0 = [17,17,12,7,3,-1,-5];
        int[] weights = [64,192,240,160,60,12,1];
        decimal eb = b0.Zip(weights,(x,w)=>x*w).Sum()/729m;
        decimal anchor = 0.95m*377.151449m-eb;
        long total=0;
        decimal square=0;
        foreach (var (x,k,o) in values)
        {
            long y = x + b0[k]*Scale + o*(Scale/40);
            total += y;
            square += y*y;
        }
        decimal avg = (decimal)total/n/Scale;
        decimal varY = square/n/Scale/Scale-avg*avg;
        Console.WriteLine($"sum={total} sum2={square} anchor={anchor:F9} estimate={anchor+avg:F8} sd={Math.Sqrt((double)varY):F6}");
        // Для |t|<=0.2 имеем log(1+t)>=t-0.625*t².
        const decimal lambda=0.0009m;
        decimal diff = 346.580m-anchor-avg;
        decimal logLower = n*(lambda*diff-0.625m*lambda*lambda*(varY+diff*diff));
        Console.WriteLine($"threshold=346.580 logLower={logLower:F6} test={logLower>28}");
    }
}

