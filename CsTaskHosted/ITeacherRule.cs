namespace CsTaskHosted;

public interface ITeacherRule
{
    public bool RunRule(int day, Subject a, Subject b);
}

public class TeacherRuleWithProbability(IRandomSource randomSource) : ITeacherRule
{
    public bool RunRule(int day, Subject a, Subject b)
    {
        return randomSource.NextBoolean();
    }
}

public class TeacherRuleDependsA(IHistory history) : ITeacherRule
{
    public bool RunRule(int day, Subject a, Subject b)
    {
        return history.WasAsked(day - 1, a) ?? false;
    }
}

public class TeacherRuleDependsAAndB(IHistory history) : ITeacherRule
{
    public bool RunRule(int day, Subject a, Subject b)
    {
        bool askedA = history.WasAsked(day - 1, a) ?? false;
        bool askedB = history.WasAsked(day - 1, b) ?? false;
        if (askedA ^ askedB)
            return true;
        return false;
    }
}