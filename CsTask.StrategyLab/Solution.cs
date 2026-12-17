using System.Numerics;

namespace CsTask.StrategyLab;

/// <summary>
/// Решение для конкурса: один класс, без внешних зависимостей и без параметров.
/// На быстром движке: в среднем 346.5 за семестр, вылеты 1.2% (см. results/README.md).
///
/// Идея.
/// 1. Вчерашняя картина «кого спросили» известна полностью: если прогулял и не вылетел — значит, не спросили.
/// 2. Поэтому правило каждого преподавателя выводится независимо. Гипотез 22:
///    случайный, «копия A» (6 вариантов), «XOR A и Б» (15 пар).
///    Детерминированная гипотеза вычёркивается при первом несовпадении,
///    вес «случайного» делится на 2 за каждый день.
/// 3. P(спросят сегодня) = 0.5·P(случайный) + вес живых гипотез, предсказывающих опрос по вчерашнему дню.
/// 4. Прогул даёт +1, вылет отнимает весь ожидаемый итог семестра,
///    поэтому прогуливаем, только если P(спросят) &lt; 1 / (ожидаемый итог + 1).
/// 5. Априорные доли типов правил стартуют с 1/3–1/3–1/3 и подстраиваются по прошлым семестрам,
///    если раннер переиспользует экземпляр между итерациями.
/// </summary>
public sealed class Solution : ISkipStrategy
{
    private const int SubjectCount = 6;
    private const int HypothesisCount = 22;      // 0 — случайный, 1..6 — копия, 7..21 — XOR
    private const int SemesterDays = 100;

    /// <summary>Ожидаемая доля будущих прогулов у неслучайного преподавателя — для оценки ставки.</summary>
    private const double FutureSkipRate = 0.6;

    /// <summary>Вес стартовых долей 1/3 при подстройке, в «преподавателях» (60 = десять семестров).</summary>
    private const double PriorPseudoCount = 60;

    /// <summary>Сколько дней семестра нужно увидеть, чтобы учесть его при подстройке долей.</summary>
    private const int MinDaysToLearn = 20;

    /// <summary>Маска предметов, от которых зависит гипотеза: один бит — копия, два — XOR.</summary>
    private static readonly int[] Masks = BuildMasks();

    private readonly double[] _prior = new double[HypothesisCount];
    private readonly double[] _kindCounts = new double[3];
    private readonly double[] _weights = new double[SubjectCount * HypothesisCount];

    private bool _initialized;
    private int _firstDay;
    private int _nextDay;
    private int _askedYesterday;
    private int _accumulated;
    private int _observedDays;

    public Solution()
    {
        BuildPrior(1.0 / 3, 1.0 / 3);
    }

    public string Name => "BayesSkip";

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        // Новый семестр (или первый вызов) — начинаем вывод заново.
        if (!_initialized || day != _nextDay)
            Reset(day, history);

        if (day > _firstDay)
            Observe(day - 1, history);

        _nextDay = day + 1;

        Span<double> askProbability = stackalloc double[SubjectCount];
        double expectedSkipsPerDay = 0;

        for (int i = 0; i < SubjectCount; i++)
        {
            int offset = i * HypothesisCount;
            double random = _weights[offset];
            double total = random;
            double ask = 0.5 * random;

            for (int h = 1; h < HypothesisCount; h++)
            {
                double w = _weights[offset + h];
                if (w == 0) continue;
                total += w;
                if (Predicts(h, _askedYesterday)) ask += w;
            }

            askProbability[i] = ask / total;
            expectedSkipsPerDay += (1 - random / total) * FutureSkipRate;
        }

        // Что стоит на кону: уже накопленное плюс ожидаемое до конца семестра.
        int remainingDays = Math.Max(1, _firstDay + SemesterDays - day);
        double stake = _accumulated + remainingDays * (1 + expectedSkipsPerDay);
        double threshold = 1.0 / (stake + 1);

        var attend = new bool[SubjectCount];
        for (int i = 0; i < SubjectCount; i++)
            attend[i] = askProbability[i] >= threshold;
        return attend;
    }

    private static bool Predicts(int hypothesis, int askedYesterday) =>
        (BitOperations.PopCount((uint)(askedYesterday & Masks[hypothesis])) & 1) != 0;

    private void Reset(int day, IReadOnlyStudentHistory history)
    {
        if (_initialized && _observedDays >= MinDaysToLearn)
            LearnPrior();

        for (int i = 0; i < SubjectCount; i++)
            Array.Copy(_prior, 0, _weights, i * HypothesisCount, HypothesisCount);

        _askedYesterday = 0;
        _accumulated = 0;
        _observedDays = 0;
        _initialized = true;

        // Нумерация дней в раннере может идти с 0 или с 1. В первый день мы всегда ходим на всё,
        // поэтому посещение в день 0 означает нумерацию с нуля.
        _firstDay = day <= 0 ? day : 1;
        if (day >= 1)
        {
            for (int j = 0; j < SubjectCount; j++)
                if (history.Attended(0, (Subject)j)) { _firstDay = 0; break; }
        }

        // Если экземпляр подключили посреди семестра — восстанавливаем вывод по истории.
        for (int d = _firstDay; d < day - 1; d++)
            Observe(d, history);
    }

    /// <summary>Учитывает исходы дня d: обновляет веса гипотез и накопленное удовольствие.</summary>
    private void Observe(int d, IReadOnlyStudentHistory history)
    {
        int asked = 0;
        int skipped = 0;
        for (int j = 0; j < SubjectCount; j++)
        {
            // Прогулял и дожил до сегодня — значит, не спросили.
            if (!history.Attended(d, (Subject)j)) skipped++;
            else if (history.WasAsked(d, (Subject)j) == true) asked |= 1 << j;
        }

        for (int i = 0; i < SubjectCount; i++)
        {
            int offset = i * HypothesisCount;
            bool wasAsked = ((asked >> i) & 1) != 0;

            _weights[offset] *= 0.5;
            for (int h = 1; h < HypothesisCount; h++)
            {
                if (_weights[offset + h] != 0 && Predicts(h, _askedYesterday) != wasAsked)
                    _weights[offset + h] = 0;
            }
        }

        _accumulated += 1 + skipped;
        _observedDays++;
        _askedYesterday = asked;
    }

    /// <summary>Добавляет апостериорные доли типов правил завершённого семестра в счётчики (шаг EM).</summary>
    private void LearnPrior()
    {
        for (int i = 0; i < SubjectCount; i++)
        {
            int offset = i * HypothesisCount;
            double random = _weights[offset], copy = 0, xor = 0;
            for (int h = 1; h <= 6; h++) copy += _weights[offset + h];
            for (int h = 7; h < HypothesisCount; h++) xor += _weights[offset + h];

            double total = random + copy + xor;
            _kindCounts[0] += random / total;
            _kindCounts[1] += copy / total;
            _kindCounts[2] += xor / total;
        }

        double n = _kindCounts[0] + _kindCounts[1] + _kindCounts[2] + PriorPseudoCount;
        BuildPrior(
            (_kindCounts[0] + PriorPseudoCount / 3) / n,
            (_kindCounts[1] + PriorPseudoCount / 3) / n);
    }

    private void BuildPrior(double pRandom, double pCopy)
    {
        // Ни один тип не должен уйти в ноль, иначе его гипотезы станут невосстановимыми.
        pRandom = Math.Clamp(pRandom, 0.01, 0.98);
        pCopy = Math.Clamp(pCopy, 0.005, 0.985 - pRandom);
        double pXor = Math.Max(0.005, 1 - pRandom - pCopy);

        _prior[0] = pRandom;
        for (int h = 1; h <= 6; h++) _prior[h] = pCopy / 6;
        for (int h = 7; h < HypothesisCount; h++) _prior[h] = pXor / 15;
    }

    private static int[] BuildMasks()
    {
        var masks = new int[HypothesisCount];
        int k = 1;
        for (int a = 0; a < SubjectCount; a++)
            masks[k++] = 1 << a;
        for (int a = 0; a < SubjectCount; a++)
            for (int b = a + 1; b < SubjectCount; b++)
                masks[k++] = (1 << a) | (1 << b);
        return masks;
    }
}
