using System.Numerics;

namespace CsTask.StrategyLab;

/// <summary>Параметры для экспериментов. Значения по умолчанию — текущий лучший вариант.</summary>
public sealed record BayesOptions
{
    /// <summary>Множитель ставки в начале и в конце семестра (линейная интерполяция по дням).</summary>
    public double RiskEarly { get; init; } = 1.0;
    public double RiskLate { get; init; } = 1.0;

    /// <summary>
    /// Считать ставку отдельно для каждого преподавателя — в том мире, где он сегодня спросил
    /// (если риск идёт от гипотезы «случайный», будущих прогулов по нему всё равно не будет).
    /// </summary>
    public bool AskWorldStake { get; init; } = false;

    /// <summary>Ожидаемая доля прогулов у детерминированного преподавателя, который уже спрашивал / ещё ни разу.</summary>
    public double RateAsked { get; init; } = 0.6;
    public double RateNeverAsked { get; init; } = 0.6;

    /// <summary>Априорные вероятности типов правил (XOR = остаток).</summary>
    public double PRandom { get; init; } = 1.0 / 3;
    public double PCopy { get; init; } = 1.0 / 3;

    /// <summary>Подстраивать априорные вероятности типов по прошлым семестрам этого же экземпляра.</summary>
    public bool AdaptivePrior { get; init; } = true;
    public double PriorPseudoCount { get; init; } = 60;
}

/// <summary>
/// Точный байесовский вывод правила каждого преподавателя.
///
/// Вчерашняя картина «кого спросили» известна полностью: если прогулял и не вылетел — значит, не спросили.
/// Поэтому преподаватели выводятся независимо, у каждого 22 гипотезы:
/// случайный, «копия A» (6), «XOR A и Б» (15). Детерминированная гипотеза вычёркивается
/// при первом несовпадении, вес случайной делится на 2 каждый день.
/// Прогуливаем, когда вероятность опроса меньше 1 / (ожидаемый итог семестра).
/// </summary>
public sealed class BayesSkipStrategy : ISkipStrategy
{
    private const int N = 6;
    private const int H = 22;
    private const int SemesterDays = 100;

    private static readonly int[] Masks = BuildMasks();

    private readonly BayesOptions _opt;
    private readonly double[] _prior = new double[H];
    private readonly double[] _kindCounts = new double[3];

    private readonly double[] _w = new double[N * H];
    private bool _initialized;
    private int _firstDay;
    private int _nextDay;
    private int _prevMask;
    private int _everAsked;
    private int _accumulated;
    private int _observedDays;

    public BayesSkipStrategy() : this(new BayesOptions())
    {
    }

    public BayesSkipStrategy(BayesOptions options)
    {
        _opt = options;
        BuildPrior(_opt.PRandom, _opt.PCopy);
    }

    public string Name => "BayesSkip";

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        if (!_initialized || day != _nextDay)
            Reset(day, history);

        if (day > _firstDay)
            Observe(day - 1, history);

        _nextDay = day + 1;

        Span<double> pAsk = stackalloc double[N];
        Span<double> skipRate = stackalloc double[N];   // ожидаемые будущие прогулы в день по предмету
        Span<double> detShare = stackalloc double[N];   // доля вероятности опроса, идущая от детерминированных гипотез
        double skipRateSum = 0;

        for (int i = 0; i < N; i++)
        {
            int o = i * H;
            double total = _w[o];
            double askDet = 0;
            for (int h = 1; h < H; h++)
            {
                double w = _w[o + h];
                if (w == 0) continue;
                total += w;
                if ((BitOperations.PopCount((uint)(_prevMask & Masks[h])) & 1) != 0) askDet += w;
            }

            double ask = 0.5 * _w[o] + askDet;
            pAsk[i] = ask / total;
            detShare[i] = ask > 0 ? askDet / ask : 0;

            double rate = ((_everAsked >> i) & 1) != 0 ? _opt.RateAsked : _opt.RateNeverAsked;
            skipRate[i] = (1 - _w[o] / total) * rate;
            skipRateSum += skipRate[i];
        }

        int remaining = _firstDay + SemesterDays - day;
        if (remaining < 1) remaining = 1;
        double t = Math.Clamp((day - _firstDay) / (double)(SemesterDays - 1), 0, 1);
        double risk = _opt.RiskEarly + (_opt.RiskLate - _opt.RiskEarly) * t;

        var result = new bool[N];
        for (int i = 0; i < N; i++)
        {
            double rates = skipRateSum;
            if (_opt.AskWorldStake)
            {
                double rate = ((_everAsked >> i) & 1) != 0 ? _opt.RateAsked : _opt.RateNeverAsked;
                rates = skipRateSum - skipRate[i] + detShare[i] * rate;
            }

            double stake = _accumulated + remaining * (1 + rates);
            double threshold = 1.0 / (risk * stake + 1);
            result[i] = pAsk[i] >= threshold;
        }
        return result;
    }

    private void Reset(int day, IReadOnlyStudentHistory history)
    {
        if (_initialized && _opt.AdaptivePrior && _observedDays >= 20)
            LearnPrior();

        for (int i = 0; i < N; i++)
            Array.Copy(_prior, 0, _w, i * H, H);

        _prevMask = 0;
        _everAsked = 0;
        _accumulated = 0;
        _observedDays = 0;
        _initialized = true;

        // Нумерация дней в раннере может идти с 0 или с 1.
        _firstDay = day <= 0 ? day : 1;
        if (day >= 1)
        {
            for (int j = 0; j < N; j++)
                if (history.Attended(0, (Subject)j)) { _firstDay = 0; break; }
        }

        // Если экземпляр подключили посреди семестра — восстанавливаем состояние по истории.
        for (int d = _firstDay; d < day - 1; d++)
            Observe(d, history);
    }

    private void Observe(int d, IReadOnlyStudentHistory history)
    {
        int asked = 0;
        int skipped = 0;
        for (int j = 0; j < N; j++)
        {
            if (!history.Attended(d, (Subject)j)) skipped++;
            else if (history.WasAsked(d, (Subject)j) == true) asked |= 1 << j;
        }

        for (int i = 0; i < N; i++)
        {
            int o = i * H;
            int observed = (asked >> i) & 1;
            _w[o] *= 0.5;
            for (int h = 1; h < H; h++)
            {
                if (_w[o + h] == 0) continue;
                if ((BitOperations.PopCount((uint)(_prevMask & Masks[h])) & 1) != observed)
                    _w[o + h] = 0;
            }
        }

        _accumulated += 1 + skipped;
        _observedDays++;
        _everAsked |= asked;
        _prevMask = asked;
    }

    /// <summary>EM-шаг: добавляем апостериорные массы типов правил завершённого семестра в счётчики.</summary>
    private void LearnPrior()
    {
        for (int i = 0; i < N; i++)
        {
            int o = i * H;
            double r = _w[o], c = 0, x = 0;
            for (int h = 1; h <= 6; h++) c += _w[o + h];
            for (int h = 7; h < H; h++) x += _w[o + h];
            double total = r + c + x;
            _kindCounts[0] += r / total;
            _kindCounts[1] += c / total;
            _kindCounts[2] += x / total;
        }

        double pseudo = _opt.PriorPseudoCount;
        double n = _kindCounts[0] + _kindCounts[1] + _kindCounts[2] + pseudo;
        double pRandom = (_kindCounts[0] + pseudo * _opt.PRandom) / n;
        double pCopy = (_kindCounts[1] + pseudo * _opt.PCopy) / n;
        BuildPrior(pRandom, pCopy);
    }

    private void BuildPrior(double pRandom, double pCopy)
    {
        // Не даём ни одному типу уйти в ноль — иначе гипотеза станет невосстановимой.
        pRandom = Math.Clamp(pRandom, 0.01, 0.98);
        pCopy = Math.Clamp(pCopy, 0.005, 0.985 - pRandom);
        double pXor = Math.Max(0.005, 1 - pRandom - pCopy);

        _prior[0] = pRandom;
        for (int h = 1; h <= 6; h++) _prior[h] = pCopy / 6;
        for (int h = 7; h < H; h++) _prior[h] = pXor / 15;
    }

    private static int[] BuildMasks()
    {
        var masks = new int[H];
        int k = 1;
        for (int a = 0; a < N; a++) masks[k++] = 1 << a;
        for (int a = 0; a < N; a++)
            for (int b = a + 1; b < N; b++)
                masks[k++] = (1 << a) | (1 << b);
        return masks;
    }
}
