using System;
using System.Linq;
using CsTask.Contracts;

namespace CsTask.Student;

/// <summary>
/// Higher-0.30. Один экземпляр обслуживает любое число последовательных семестров.
/// Раннер вызывает DecideDay один раз в день, начиная с нуля или единицы.
/// </summary>
public sealed class SkipStrategy : ISkipStrategy
{
    public string Name => "Higher-0.30";

    private const int SubjectCount = 6;
    private const int SemesterLength = 100;
    private const int AllSubjects = (1 << SubjectCount) - 1;
    private const int GraphSamples = 256;
    private const double Caution = 0.30;

    // У правила копирования один вход, у XOR два. Храним входы шестью битами.
    // Первые шесть индексов заняты копиями, следующие пятнадцать заняты XOR.
    private static readonly int[] RuleInputs = Enumerable.Range(1, AllSubjects)
        .Where(inputs => int.PopCount(inputs) <= 2)
        .OrderBy(inputs => int.PopCount(inputs))
        .ToArray();

    private static readonly int AllRules = (1 << RuleInputs.Length) - 1;
    private const int CopyRules = (1 << SubjectCount) - 1;
    private static readonly int[] PredictingYes = BuildPredictions();

    private readonly int[] possibleRules = new int[SubjectCount];
    private int yesterdayAsked;
    private int everAsked;
    private int previousSkips;
    private int firstDay = 1;
    private int lastDay = -1;

    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        if (day == 0 || (day == 1 && lastDay != 0))
        {
            firstDay = day;
            Array.Fill(possibleRules, AllRules);
            yesterdayAsked = everAsked = previousSkips = 0;
        }
        else
        {
            ObserveYesterday(day - 1, history);
        }
        lastDay = day;

        int semesterDay = day - firstDay + 1;
        int daysLeft = SemesterLength - semesterDay + 1;
        // Начальные веса трёх типов равны 30 каждый. Любое наблюдение
        // вдвое уменьшает правдоподобие случайного правила.
        double coinWeight = Math.ScaleB(30, 1 - semesterDay);
        var attend = new bool[SubjectCount];
        int skipsToday = 0;
        for (int subject = 0; subject < SubjectCount; subject++)
        {
            attend[subject] = ShouldAttend(subject, semesterDay, daysLeft, coinWeight);
            if (!attend[subject]) skipsToday++;
        }
        previousSkips += skipsToday;
        return attend;
    }

    private static int[] BuildPredictions()
    {
        var table = new int[AllSubjects + 1];
        for (int asked = 0; asked <= AllSubjects; asked++)
        {
            for (int rule = 0; rule < RuleInputs.Length; rule++)
            {
                if ((int.PopCount(asked & RuleInputs[rule]) & 1) != 0)
                    table[asked] |= 1 << rule;
            }
        }
        return table;
    }

    private void ObserveYesterday(int day, IReadOnlyStudentHistory history)
    {
        // Если мы дошли до следующего дня, на всех пропущенных парах было тихо.
        // До обновления yesterdayAsked ещё хранит опросы позавчера.
        int predictedYes = PredictingYes[yesterdayAsked];
        int asked = 0;
        for (int j = 0; j < SubjectCount; j++)
        {
            var subject = (Subject)j;
            bool observedYes = history.Attended(day, subject) && history.WasAsked(day, subject) == true;
            possibleRules[j] &= observedYes ? predictedYes : ~predictedYes;
            if (observedYes) asked |= 1 << j;
        }
        yesterdayAsked = asked;
        everAsked |= asked;
    }

    private static int RuleWeight(int rules)
    {
        // 30 / 6 = 5 для одной копии, 30 / 15 = 2 для одной пары.
        return 5 * int.PopCount(rules & CopyRules) + 2 * int.PopCount(rules & ~CopyRules);
    }

    private bool ShouldAttend(int subject, int day, int daysLeft, double coinWeight)
    {
        int rules = possibleRules[subject];
        if (rules == 0 || (rules & PredictingYes[yesterdayAsked]) != 0)
            return true;

        // Все оставшиеся детерминированные правила предсказывают тишину.
        // Выигрыш при тишине равен единице. Сравниваем P(тишина)/P(опрос)
        // с ценой потерянного семестра при опросе.
        double odds = 1 + 2 * RuleWeight(rules) / coinWeight;
        if (odds < 75) return true;
        if (odds > 880) return false;

        double graphCost = SemesterLength + previousSkips
            + EstimateRemainingSkips(subject, day, daysLeft, coinWeight);
        double alternativeCost = EstimateFromHistory(subject, day, daysLeft, coinWeight);
        double threshold = graphCost + Caution * Math.Max(0, alternativeCost - graphCost);
        return odds <= threshold;
    }

    // Четыре простые оценки служат поправкой только в сторону осторожности.
    private double EstimateFromHistory(int target, int day, int daysLeft, double coinWeight)
    {
        double expectedDeterministic = 0;
        double conditionalDailyScore = 1; // пирожок
        for (int j = 0; j < SubjectCount; j++)
        {
            int weight = RuleWeight(possibleRules[j]);
            double probability = weight / (weight + coinWeight);
            expectedDeterministic += probability;
            if (j != target)
            {
                bool alwaysQuiet = (everAsked & (1 << j)) == 0;
                conditionalDailyScore += probability * (alwaysQuiet ? 0.7 : 0.5);
            }
        }
        double basic = SemesterLength + daysLeft * expectedDeterministic * 0.6;
        double atSixtyPercent = basic + previousSkips;
        double atFiftyPercent = SemesterLength + previousSkips + (basic - SemesterLength) * 5 / 6;
        double conditional = day - 1 + conditionalDailyScore * daysLeft + previousSkips;
        return (atSixtyPercent + atFiftyPercent + 1.1 * conditional + 310) / 4;
    }

    // При вылете целевой преподаватель мог спросить только по случайному правилу.
    // Остальные пять правил выбираем по их весам после всех наблюдений.
    private double EstimateRemainingSkips(int target, int day, int daysLeft, double coinWeight)
    {
        uint seed = (uint)(1 + day * 397 + yesterdayAsked * 17 + target);
        foreach (int rules in possibleRules)
            seed = unchecked(seed * 16777619 ^ (uint)rules);
        if (seed == 0) seed = 1;

        Span<int> inputs = stackalloc int[SubjectCount];
        double sum = 0;
        for (int sample = 0; sample < GraphSamples; sample++)
        {
            int coins = 0;
            for (int j = 0; j < SubjectCount; j++)
            {
                inputs[j] = j == target ? 0 : SampleInputs(possibleRules[j], coinWeight, ref seed);
                if (inputs[j] == 0) coins |= 1 << j;
            }
            int active = FindActiveSubjects(inputs, coins);
            // Случайные пары посещаем всегда. Среди зависящих от монеток
            // детерминированных пар доступна примерно половина, остальные тихие.
            double dailySkips = SubjectCount - 0.5 * (int.PopCount(active) + int.PopCount(coins));
            sum += daysLeft * dailySkips;
        }
        return sum / GraphSamples;
    }

    private static int SampleInputs(int rules, double coinWeight, ref uint seed)
    {
        if (rules == 0) return 0;
        // xorshift32 даёт одинаковые выборки при одинаковой истории.
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        double position = seed * (1.0 / 4294967296) * (RuleWeight(rules) + coinWeight);
        if (position < coinWeight) return 0;
        position -= coinWeight;

        int copies = rules & CopyRules;
        int copyWeight = 5 * int.PopCount(copies);
        bool chooseCopy = position < copyWeight;
        int candidates = chooseCopy ? copies : rules & ~CopyRules;
        int index = chooseCopy ? (int)(position / 5) : (int)((position - copyWeight) / 2);
        while (index-- > 0) candidates &= candidates - 1;
        return RuleInputs[int.TrailingZeroCount(candidates)];
    }

    // Проверяем отклик на каждую монетку отдельно. Два пути одного сигнала
    // могут взаимно уничтожиться в XOR. Для матрицы 6x6 над GF(2) достаточно
    // степеней от 0 до 5 по теореме Кэли — Гамильтона.
    private static int FindActiveSubjects(ReadOnlySpan<int> inputs, int coins)
    {
        int active = coins;
        for (int sources = coins; sources != 0; sources &= sources - 1)
        {
            int pulse = sources & -sources;
            for (int step = 1; step < SubjectCount && pulse != 0 && active != AllSubjects; step++)
            {
                int next = 0;
                for (int j = 0; j < SubjectCount; j++)
                {
                    if ((int.PopCount(pulse & inputs[j]) & 1) != 0)
                        next |= 1 << j;
                }
                pulse = next;
                active |= pulse;
            }
        }
        return active;
    }
}
