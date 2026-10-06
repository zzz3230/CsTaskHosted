namespace CsTaskHosted;

public interface ISkipStrategy
{
    string Name { get; }
    
    /// <summary>
    /// Решение на день: для каждого предмета — идти на пару (true) или прогулять (false).
    /// Вызывается один раз в начале каждого дня, до того как станут известны сегодняшние исходы.
    /// </summary>
    bool[] DecideDay(int day, IReadOnlyStudentHistory history);
}

class MyStrategy1(IRandomSource randomSource) : ISkipStrategy
{
    public string Name => "MyStrategy1";
    public bool[] DecideDay(int day, IReadOnlyStudentHistory history)
    {
        return [false,false,true, true,true,true,];
        
        return Enumerable.Range(0, 6).Select(_ => randomSource.NextBoolean()).ToArray();
    }
}