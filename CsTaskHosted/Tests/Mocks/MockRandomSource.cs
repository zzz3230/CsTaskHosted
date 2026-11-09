namespace CsTaskHosted.Tests;

public class MockRandomSource(
    int[] intValues,
    bool[]? boolValues = null
    ) : IRandomSource
{
    private int _intId = 0;
    private int _boolId = 0;
    
    public bool NextBoolean()
    {
        if(boolValues == null)
            throw new InvalidOperationException("boolValues is null");
        
        return boolValues[_boolId++ % boolValues.Length];
    }

    public int NextInt(int maxValueExclusive)
    {
        return intValues[_intId++ % intValues.Length];
    }

    public int[] Next2Int(int maxValueExclusive)
    {
        return [NextInt(maxValueExclusive), NextInt(maxValueExclusive)];
    }
}