namespace CsTaskHosted;

public interface IRandomSource
{
    public bool NextBoolean();
    public int NextInt(int maxValueExclusive);
    public int[] Next2Int(int maxValueExclusive);
}

public class RandomSource() : IRandomSource
{
    public bool NextBoolean()
    {
        return Random.Shared.NextDouble() > 0.5;
    }

    public int NextInt(int maxValueExclusive)
    {
        return Random.Shared.Next(maxValueExclusive);
    }

    public int[] Next2Int(int maxValueExclusive)
    {
        int first = NextInt(maxValueExclusive);
        int second = NextInt(maxValueExclusive - 1);
    
        if (second >= first)
            second++;
        
        return new[] { first, second };
    }
}