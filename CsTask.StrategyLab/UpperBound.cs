using System.Security.Cryptography;

namespace CsTask.StrategyLab;

// Верхняя оценка для любой политики, а не реализация ISkipStrategy.
// Обоснование и единицы измерения в results/08-bound.md.
internal sealed partial class UpperBound
{
    const int D = 18, Unit = 1000000, All = (1<<21)-1;
    const int Batch = 4096;
    static readonly int[] Rows = Enumerable.Range(1,63).Where(x => int.PopCount(x)<=2)
        .OrderBy(x => int.PopCount(x)).ToArray();
    static readonly int[] Yes = Enumerable.Range(0,64).Select(x =>
        Rows.Select((r,j)=>(int.PopCount(x&r)&1)<<j).Sum()).ToArray();

    readonly int[] graph = new int[6], masks = new int[6], flips = new int[Horizon+1];
    readonly byte[] bytes = new byte[65536];
    readonly Random? rng;
    int position = 65536, coins;

    UpperBound(int? seed) => rng = seed.HasValue ? new Random(seed.Value) : null;

    int Byte()
    {
        if (position == bytes.Length)
        {
            if (rng is null) RandomNumberGenerator.Fill(bytes);
            else rng.NextBytes(bytes);
            position = 0;
        }
        return bytes[position++];
    }

    void Generate()
    {
        coins = 0;
        for (int i=0; i<6; i++)
        {
            int v;
            do v = Byte(); while (v>=180);
            v %= 90;
            graph[i] = v<30 ? 0 : v<60 ? Rows[(v-30)/5] : Rows[6+(v-60)/2];
            if (graph[i]==0) coins |= 1<<i;
        }
        for (int d=1; d<=D; d++) flips[d] = Byte() & 63;
        Array.Fill(masks,All);
    }

    int Step(int y, int d, int random)
    {
        int z = flips[d] & random;
        for (int j=0; j<6; j++)
            z |= (int.PopCount(graph[j]&y)&1)<<j;
        return z;
    }

    static int Denominator(int m,int d)
    {
        int weight = 2*int.PopCount(m)+3*int.PopCount(m&63);
        return (weight<<(d-1))+15; // q = p/(1-p) = 15/denominator
    }

    // Двойное условное ожидание безопасных прогулов за дни D+1..100.
    // Двигаемся от предмета назад по линейным зависимостям до первой монетки.
    int Tail2(int y, int random, int start = D)
    {
        int sum = 0;
        for (int i=0; i<6; i++)
        {
            if ((random & (1<<i))!=0) continue;
            int row = 1<<i;
            for (int k=1; k<=6; k++)
            {
                int next = 0;
                for (int bits=row; bits!=0; bits &= bits-1)
                    next ^= graph[int.TrailingZeroCount(bits)];
                row = next;
                sum += 2*(1-(int.PopCount(row&y)&1));
                if ((row&random)!=0 || row==0 || k==6)
                {
                    // Если за 6 шагов источник не найден, ряд недостижим из нуля.
                    sum += (100-start-k)*((row&random)!=0 ? 1 : 2);
                    break;
                }
            }
        }
        return sum;
    }

    // В мире опроса по i строка i обязательно случайная.
    // Тот же префикс, другие правила и будущие монетки. Прогноз округляем вниз.
    int Price(int i,int day,int today)
    {
        int save = graph[i];
        graph[i] = 0;
        int random = coins | (1<<i);
        Span<int> live = stackalloc int[6];
        masks.CopyTo(live);
        int y = today | (1<<i);
        live[i] = 0;
        int price = 100*Unit;
        // Пропуски оставшихся пар сегодня игнорируем для нижней оценки цены.
        for (int d=day+1; d<=D; d++)
        {
            int z = Step(y,d,random);
            int positive = Yes[y];
            for (int j=0; j<6; j++)
            {
                int m = live[j];
                if (m==0) continue;
                if ((z & (1<<j))!=0) live[j] = m & positive;
                else if ((m&positive)!=0) live[j] = m & ~positive;
                else
                {
                    int den = Denominator(m,d);
                    if (den>15*700) price += (int)((long)Unit*(den-15*700)/den);
                }
            }
            y = z;
        }
        price += Tail2(y,random)*(Unit/2);
        graph[i] = save;
        return price;
    }

    // Вычитаем ранние детерминированные прогулы оракула, чтобы убрать общий шум.
    int Sample(bool generate = true)
    {
        if (generate) Generate();
        int y = 0, diff = 0;
        Span<int> denom = stackalloc int[6];
        for (int d=1; d<=D; d++)
        {
            int z = Step(y,d,coins), pos = Yes[y];
            diff -= Unit*(6-int.PopCount(coins|z));
            int candidates = 0;
            for (int j=0; j<6; j++)
            {
                int m = masks[j];
                if ((z&(1<<j))!=0) masks[j] = m & pos;
                else if ((m&pos)!=0) masks[j] = m & ~pos;
                else if (m!=0 && (denom[j]=Denominator(m,d))>15*100) candidates |= 1<<j;
            }
            // Теперь masks уже учитывают день d. При изменении z_j меняется только маска j.
            for (int bits=candidates; bits!=0; bits &= bits-1)
            {
                int i = int.TrailingZeroCount(bits);
                int price = Price(i,d,z);
                diff += Math.Max(0, Unit-(int)(15L*price/denom[i]));
            }
            y = z;
        }
        return diff;
    }

    // Независимая проверка. Идём вперёд и распространяем импульс каждой монетки.
    int Forward2(int y, int random, int days)
    {
        Span<int> pulses = stackalloc int[6];
        for (int j=0; j<6; j++) pulses[j] = random & (1<<j);
        int active = random, total = 0;
        int rate = 12-int.PopCount(random);
        for (int k=0; k<days; k++)
        {
            y = Step(y,1,0);
            total += rate - int.PopCount(active) - 2*int.PopCount(y & ~active);
            if (active==63 || k>=5 && y==0)
                return total + (days-k-1)*(rate-int.PopCount(active));
            for (int bits=random; bits!=0; bits &= bits-1)
            {
                int j = int.TrailingZeroCount(bits);
                active |= pulses[j] = Step(pulses[j],1,0);
            }
        }
        return total;
    }

    long WeightedSum(int i,int random)
    {
        if (i==6) return 200+Forward2(0,random,100);
        long total = 0;
        foreach (int row in Rows)
        {
            graph[i] = row;
            total += (int.PopCount(row)==1 ? 5 : 2)*WeightedSum(i+1,random);
        }
        return total;
    }

    // Медленная сверка всей оценки. Каждый альтернативный мир проигрываем с нуля,
    // явно проверяя все 21 правило. Никаких сохранённых масок или таблицы Yes.
    int Replay(int forceDay = 0,int target = -1)
    {
        int[] alive = Enumerable.Repeat(All,6).ToArray();
        int y = 0, value = target<0 ? 0 : 100*Unit;
        int random = target<0 ? coins : coins | (1<<target);
        for (int d=1; d<=D; d++)
        {
            int z = Step(y,d,coins);
            if (d>=forceDay && target>=0)
                z = (z & ~(1<<target)) | (d==forceDay ? 1<<target : flips[d] & (1<<target));
            for (int j=0; j<6; j++)
            {
                bool asked = (z & (1<<j))!=0;
                bool couldAsk = false;
                int weight = 0;
                for (int h=0; h<21; h++)
                {
                    if ((alive[j] & (1<<h))==0) continue;
                    int r = Rows[h];
                    bool prediction = int.PopCount(y&r)%2==1;
                    couldAsk |= prediction;
                    weight += int.PopCount(r)==1 ? 5 : 2;
                    if (prediction!=asked) alive[j] ^= 1<<h;
                }
                if (d<=forceDay || asked) continue;
                if (target<0 && graph[j]!=0) value -= Unit;
                if (couldAsk || weight==0) continue;
                decimal den = 15+weight*(1<<(d-1));
                if (target<0 && den>1500)
                    value += Math.Max(0, Unit-(int)decimal.Floor(15m*Replay(d,j)/den));
                else if (target>=0)
                    value += Math.Max(0,(int)decimal.Floor(Unit*(den-10500)/den));
            }
            y = z;
        }
        if (target<0) return value;
        int saved = graph[target];
        graph[target] = 0;
        value += Forward2(y,random,100-D)*(Unit/2);
        graph[target] = saved;
        return value;
    }

    public static void Verify(int n,int seed)
    {
        var t = new UpperBound(seed);
        int[] choose = [1,6,15,20,15,6,1];
        long numerator = 0, denominator = 2L*729*60*60*60*60*60;
        for (int k=0; k<=6; k++)
        {
            Array.Clear(t.graph);
            long scaled = k==0 ? 1400L*60*60*60*60*60 : t.WeightedSum(k,(1<<k)-1);
            for (int j=1; j<k; j++) scaled *= 60;
            numerator += scaled*choose[k]*(1<<(6-k));
        }
        Console.WriteLine($"oracle={numerator}/{denominator} = {(decimal)numerator/denominator:F12}");
        if (numerator>377.151449m*denominator ||
            Math.Abs((double)numerator/denominator-PrecisionBench.OracleMean())>1e-7)
            throw new ArithmeticException("Oracle");
        for (int b=0; b<n; b++)
        {
            t.Generate();
            int y = 0;
            for (int d=1; d<=D; d++) y = t.Step(y,d,t.coins);
            if (t.Tail2(y,t.coins)!=t.Forward2(y,t.coins,100-D))
                throw new ArithmeticException($"Tail {b}");
            if (b<10000 && t.Replay()!=t.Sample(false))
                throw new ArithmeticException($"Replay {b}");
        }
        Console.WriteLine($"Tail OK, n={n}. Replay OK, n={Math.Min(n,10000)}");
    }

    public static void Run(int n,int seed,bool crypto)
    {
        if (n<2) throw new ArgumentOutOfRangeException(nameof(n));
        // Верхнее округление точной дроби, проверяемой командой verify-bound.
        const decimal oracle = 377.151449m;
        var values = new int[n];
        Parallel.For(0,(n-1)/Batch+1,b =>
        {
            var trial = new UpperBound(crypto ? null : checked(seed+b));
            for (int i=b*Batch; i<Math.Min(n,(b+1)*Batch); i++) values[i] = trial.Sample();
        });
        long total = values.Sum(v => (long)v);
        decimal offset = (decimal)total / n / Unit;
        double mean = (double)offset;
        double variance = values.Sum(v => Math.Pow((double)v/Unit-mean,2))/(n-1);
        // Односторонняя граница Хёффдинга. 28 > ln(10^12).
        // Округление вверх до тысячных, проверяемое целочисленным неравенством.
        int ticks = (int)Math.Ceiling(1000*12*D*Math.Sqrt(14.0/n));
        if ((decimal)ticks*ticks*n < 14m*12000*D*12000*D) throw new ArithmeticException();
        decimal radius = ticks/1000m;
        Console.WriteLine($"crypto={crypto} total={total} oracle={oracle} offset={offset:F9} sd={Math.Sqrt(variance):F6} se={Math.Sqrt(variance/n):F6}");
        Console.WriteLine($"estimate={oracle+offset:F8} radius={radius} upper={Math.Ceiling((oracle+offset+radius)*1000000)/1000000}");
        // Отдельная проверка фиксированного порога на независимой выборке.
        // При E[X] >= a произведение (1+lambda*(a-X_i)) имеет ожидание <= 1.
        const decimal a = 346.730m-oracle, lambda = 0.00018m;
        decimal squares = 0;
        foreach (var v in values)
        {
            long delta = (long)(a*Unit)-v;
            squares += delta*delta;
        }
        decimal first = lambda*(a*n-(decimal)total/Unit);
        decimal second = 0.52m*lambda*lambda*squares/Unit/Unit;
        Console.WriteLine($"threshold=346.730 squares={squares} logLower={first-second:F9} test={first-second>28}");
    }
}

