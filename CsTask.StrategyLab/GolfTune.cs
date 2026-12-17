namespace CsTask.StrategyLab;

/// <summary>
/// Параметризованный прототип короткого решения — только для подбора констант.
/// Целочисленный вариант: вес «случайного» = 2^-(дней), поэтому его не храним;
/// ходим, если живая гипотеза предсказывает опрос или масса живых гипотез t мала: t·2^d ≤ K.
/// mode: 0 — веса 5:2 и порог t·2^d ≤ K; 1 — веса 3:2 ((7>>c)*c); 2 — веса 5:2 и порог «день < K».
/// </summary>
public sealed class GolfTune(int k, int mode) : ISkipStrategy
{
    private readonly int[,] _w = new int[6, 64];
    private int _y;

    public string Name => "GolfTune";

    public bool[] DecideDay(int d, IReadOnlyStudentHistory h)
    {
        int j = 0, m, q = 0, t, p;
        var b = new bool[6];
        for (; j < 6; j++) q |= h.WasAsked(d - 1, (Subject)j) == true ? 1 << j : 0;
        for (; j-- > 0;)
        {
            for (t = p = 0, m = 64; m-- > 1; p += int.PopCount(q & m) % 2 * _w[j, m])
            {
                int c = int.PopCount(m);
                int prior = mode == 1 ? (7 >> c) * c : 168 >> c * 3 & 7;
                t += _w[j, m] = d < 2 ? prior : _w[j, m] * (~(int.PopCount(_y & m) ^ q >> j) & 1);
            }

            b[j] = mode == 2
                ? p > 0 | d < k | t < 1
                : p > 0 | t << d <= k & d < 14 | t < 1;
        }

        _y = q;
        return b;
    }
}
