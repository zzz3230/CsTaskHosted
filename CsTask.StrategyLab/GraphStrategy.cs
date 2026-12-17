using System.Numerics;

namespace CsTask.StrategyLab;

public enum Forecast { Reach, Linear, Rollout, Hybrid, Simple, Joint, Value, Marginal }

/// <summary>Лабораторный вариант. Равные вероятности правил, последовательные вызовы, дни 1..100.</summary>
public sealed partial class GraphStrategy(Forecast mode = Forecast.Linear, int samples = 256, double scale = 1) : ISkipStrategy
{
    const int All = (1 << 21) - 1;
    // Относительные веса случайного правила, копии и XOR равны 30, 5 и 2.
    static readonly int[] Rows = Enumerable.Range(1,63).Where(x => int.PopCount(x) <= 2)
        .OrderBy(x => int.PopCount(x)).ToArray();
    static readonly int[] Positive = Enumerable.Range(0,64).Select(x =>
        Rows.Select((r,j) => (int.PopCount(x & r) & 1) << j).Sum()).ToArray();

    readonly int[] live = new int[6];
    int prev, earned, ever;
    public string Name => $"{mode}-{samples} x{scale}";
    static int Weight(int m) => 2 * int.PopCount(m) + 3 * int.PopCount(m & 63);

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        if (samples <= 0 || !double.IsFinite(scale) || scale <= 0)
            throw new ArgumentOutOfRangeException(nameof(samples));
        if (day == 1)
        {
            Array.Fill(live, All);
            prev = earned = ever = 0;
        }
        else
        {
            int asked = 0;
            earned++;
            for (int i = 0; i < 6; i++)
            {
                if (!history.Attended(day-1, (Subject)i)) earned++;
                else if (history.WasAsked(day-1, (Subject)i) == true) asked |= 1 << i;
            }
            Update(live, prev, asked);
            prev = asked;
            ever |= asked;
        }

        var attend = new bool[6];
        Span<double> probs = stackalloc double[6], costs = stackalloc double[6];
        int optional = 0, guaranteed = 0;
        double random = Math.ScaleB(30, 1-day);
        for (int i = 0; i < 6; i++)
        {
            // Даже одна гипотеза с опросом даёт вероятность не меньше 2/60.
            if (live[i] == 0 || (live[i] & Positive[prev]) != 0)
            {
                attend[i] = true;
                continue;
            }
            // (1-p)/p при условии, что все детерминированные правила молчат.
            double odds = 1 + 2 * Weight(live[i]) / random;
            if (odds > (earned + (101-day)*7) * scale)
            {
                guaranteed++;
                continue;
            }
            if (odds <= (earned + 101-day) * scale) { attend[i] = true; continue; }

            double stake = mode switch
            {
                Forecast.Simple => SimpleStake(live, i, day, earned, ever, random),
                Forecast.Value or Forecast.Marginal => MarginalCost(i, day, random, odds / scale),
                _ => Estimate(i, day, random)
            };
            attend[i] = odds <= scale * stake;
            if (mode == Forecast.Joint)
            {
                optional |= 1<<i;
                probs[i] = 1/(1+odds);
                // Убираем прогноз прогулов текущего дня. Их число известно для каждого набора.
                costs[i] = (stake - (stake-earned)/(101-day) + 1) * scale;
            }
        }
        if (optional != 0) ChooseSet(attend,optional,guaranteed,probs,costs);
        return attend;
    }

    // Перебираем до 64 наборов. Для одновременного опроса нескольких пропущенных
    // предметов используем приближение по первому вылету в порядке предметов.
    static void ChooseSet(bool[] attend, int optional, int fixedSkips,
        ReadOnlySpan<double> probs, ReadOnlySpan<double> costs)
    {
        int best = 0;
        double value = fixedSkips;
        for (int set = optional; set != 0; set = (set-1)&optional)
        {
            double survive = 1, loss = 0;
            for (int bits = set; bits != 0; bits &= bits-1)
            {
                int j = int.TrailingZeroCount(bits);
                loss += survive * probs[j] * costs[j];
                survive *= 1-probs[j];
            }
            double gain = survive * (fixedSkips + int.PopCount(set)) - loss;
            if (gain > value) { best = set; value = gain; }
        }
        for (int j=0; j<6; j++)
            if ((optional & (1<<j))!=0) attend[j] = (best & (1<<j))==0;
    }

    static void Update(Span<int> masks, int prev, int asked)
    {
        for (int j = 0; j < 6; j++)
            masks[j] &= (asked & (1<<j)) != 0 ? Positive[prev] : ~Positive[prev];
    }

    static double SimpleStake(ReadOnlySpan<int> masks, int i, int d, int points, int seen, double random)
    {
        double rate = 1;
        for (int j = 0; j < 6; j++)
        {
            int w = Weight(masks[j]);
            if (j != i) rate += w / (w + random) * ((seen & (1<<j)) == 0 ? 0.7 : 0.5);
        }
        return points + rate * (101-d);
    }

    // Воспроизводимая выборка из апостериорного распределения. Нулевая строка означает монетку.
    static uint Next(ref uint x)
    {
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        return x;
    }

    // Маржинальная ценность +1 при молчании равна вероятности дожить до конца.
    // На далёких от порога случаях хватает предварительной оценки по графу.
    double MarginalCost(int target, int day, double random, double odds)
    {
        uint seed = (uint)(1+day*397+prev*17+target);
        foreach (int m in live) seed = unchecked(seed*16777619^(uint)m);
        if (seed==0) seed=1;
        Span<int> graph = stackalloc int[6];
        double estimate = 0, sum = 0, hazard = 0;
        const int pilot = 32;
        int targetBit = 1<<target;
        int end = samples;
        for (int s=-pilot; s<end; s++)
        {
            int coins=targetBit;
            for (int j=0; j<6; j++)
            {
                graph[j] = j==target ? 0 : Draw(live[j],random,ref seed);
                if (graph[j]==0) coins |= 1<<j;
            }
            int active = Active(graph,coins,false);
            double rate = 7-0.5*(int.PopCount(active)+int.PopCount(coins));
            if (s<0)
            {
                estimate += earned + (101-day)*rate;
                if (s==-1 && Math.Abs(estimate/pilot-odds)>45) return estimate/pilot;
                continue;
            }
            // Смешиваем отдельный поток траектории, чтобы её первые биты
            // не совпадали с выбором правила в следующем графе.
            uint stream = unchecked(Next(ref seed)*0x9E3779B9u);
            sum += Project(graph,coins,target,day,random,stream,true,rate);
            if (mode==Forecast.Marginal)
            {
                // Условный вес случайного правила при отсутствии опроса сегодня.
                graph[target] = Draw(live[target],random*0.5,ref seed);
                if (graph[target]!=0) coins &= ~targetBit;
                hazard += Project(graph,coins,target,day,random,stream,false,rate);
            }
            if (s==63 && Math.Abs(sum/(64-hazard)-odds)>18) return sum/(64-hazard);
        }
        return sum/(samples-hazard);
    }

    double Project(ReadOnlySpan<int> graph,int coins,int target,int day,double random,
        uint stream,bool force,double rate)
    {
        Span<int> masks = stackalloc int[6];
        live.CopyTo(masks);
        int score = earned + 101-day, y = prev;
        double penalty=0, hazard=0;
        for (int d=day; d<=18; d++, random*=0.5)
        {
            int asked = (int)Next(ref stream)&coins;
            if (d==day) asked = (asked & ~(1<<target)) | (force ? 1<<target : 0);
            int count=0;
            for (int j=0; j<6; j++)
            {
                asked |= (int.PopCount(graph[j]&y)&1)<<j;
                if (masks[j]!=0 && !(d==day && force && j==target)) count++;
            }
            for (int j=0; j<6; j++)
            {
                int m=masks[j];
                if (m==0 || (d==day && j==target) || (m&Positive[y])!=0) continue;
                double cost=score+(101-d)*0.6*(count-1);
                double odds=1+2*Weight(m)/random;
                if (odds<=cost) continue;
                hazard += 1/(1+odds);
                penalty += cost/(1+odds);
                if ((asked & (1<<j))!=0) return force ? cost-penalty : hazard;
                score++;
            }
            Update(masks,y,asked);
            y=asked;
        }
        return force ? score-penalty+82*(rate-1) : hazard;
    }

    static int Draw(int mask, double random, ref uint seed)
    {
        if (mask == 0) return 0;
        double u = Next(ref seed) * (1.0 / 4294967296) * (Weight(mask) + random);
        if (u < random) return 0;
        int copies = mask & 63;
        double v = u - random;
        int mass = 5 * int.PopCount(copies);
        int pool = v < mass ? copies : mask & ~63;
        int k = v < mass ? (int)(v/5) : (int)((v-mass)/2);
        while (k-- > 0) pool &= pool-1;
        return Rows[int.TrailingZeroCount(pool)];
    }

    double Estimate(int target, int day, double random)
    {
        uint seed = (uint)(1 + day * 397 + prev * 17 + target);
        foreach (int m in live) seed = unchecked(seed * 16777619 ^ (uint)m);
        if (seed == 0) seed = 1;
        Span<int> graph = stackalloc int[6];
        double sum = 0;
        for (int s = 0; s < samples; s++)
        {
            int coins = 0;
            for (int j = 0; j < 6; j++)
            {
                graph[j] = j == target ? 0 : Draw(live[j], random, ref seed);
                if (graph[j] == 0) coins |= 1 << j;
            }
            if (mode == Forecast.Rollout)
                sum += Simulate(graph, coins, target, day, random, ref seed, 101);
            else
            {
                int active = Active(graph, coins, mode == Forecast.Reach);
                double rate = 7 - 0.5 * (int.PopCount(active) + int.PopCount(coins));
                if (mode == Forecast.Hybrid)
                {
                    int stop = Math.Min(101, day + 10);
                    double score = Simulate(graph, coins, target, day, random, ref seed, stop);
                    if (score > 0) sum += score + (101-stop) * rate;
                }
                else sum += earned + (101-day) * rate;
            }
        }
        return sum / samples;
    }

    // Простая достижимость либо отклик на независимые единичные импульсы над GF(2).
    // По теореме Кэли — Гамильтона достаточно степеней от 0 до 5.
    static int Active(ReadOnlySpan<int> graph, int coins, bool reach)
    {
        int active = coins;
        for (int sources = coins; sources != 0; sources &= sources-1)
        {
            int pulse = sources & -sources;
            for (int k = 1; k < 6 && pulse != 0 && active != 63; k++)
            {
                int next = 0;
                for (int j = 0; j < 6; j++)
                {
                    int m = pulse & graph[j];
                    if (reach ? m != 0 : (int.PopCount(m) & 1) != 0) next |= 1 << j;
                }
                pulse = next;
                active |= pulse;
            }
        }
        return active;
    }

    // Продолжение при посещении target и гарантированном опросе по нему сегодня.
    // Дальше применяется упрощённая условная ставка. Вылет обнуляет весь прогноз.
    double Simulate(ReadOnlySpan<int> graph, int coins, int target, int day, double random, ref uint seed, int stop)
    {
        Span<int> masks = stackalloc int[6];
        live.CopyTo(masks);
        int y = prev, score = earned, seen = ever;
        for (int d = day; d < stop; d++, random *= 0.5)
        {
            int asked = (int)Next(ref seed) & coins;
            if (d == day) asked |= 1 << target;
            int skips = 0;
            for (int j = 0; j < 6; j++)
            {
                asked |= (int.PopCount(y & graph[j]) & 1) << j;
                if (d == day && j == target || masks[j] == 0 || (masks[j] & Positive[y]) != 0) continue;
                if (d >= 16 || 1 + 2 * Weight(masks[j]) / random > SimpleStake(masks,j,d,score,seen,random))
                    skips |= 1 << j;
            }
            if ((skips & asked) != 0) return 0;
            score += 1 + int.PopCount(skips);
            Update(masks,y,asked);
            seen |= asked;
            y = asked;
        }
        return score;
    }
}


