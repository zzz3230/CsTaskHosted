namespace CsTaskHosted;

public interface ITeacherRule
{
    public string Key { get; }

    public bool RunRule(int day, Subject a, Subject b);
}

public class TeacherRuleWithProbability(IRandomSource randomSource) : ITeacherRule
{
    public string Key => "probability";

    public bool RunRule(int day, Subject a, Subject b)
    {
        return randomSource.NextBoolean();
    }
}

public class TeacherRuleDependsA(IHistory history) : ITeacherRule
{
    public string Key => "depends-a";

    public bool RunRule(int day, Subject a, Subject b)
    {
        return history.WasAsked(day - 1, a) ?? false;
    }
}

public class TeacherRuleDependsAAndB(IHistory history) : ITeacherRule
{
    public string Key => "depends-a-and-b";

    public bool RunRule(int day, Subject a, Subject b)
    {
        bool askedA = history.WasAsked(day - 1, a) ?? false;
        bool askedB = history.WasAsked(day - 1, b) ?? false;
        if (askedA ^ askedB)
            return true;
        return false;
    }
}
