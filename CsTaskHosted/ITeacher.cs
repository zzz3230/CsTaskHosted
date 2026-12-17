namespace CsTaskHosted;

public interface ITeacher
{
    public Subject MySubject { get; }
    public bool ApplyRule(int day);
}

public sealed class Teacher : ITeacher
{
    public Subject MySubject { get; }

    private readonly ITeacherRule _myRule;

    private readonly Subject _subjectA;
    private readonly Subject _subjectB;

    public Teacher(TeacherAssignment assignment, IEnumerable<ITeacherRule> rules)
    {
        _myRule = rules.Single(rule => rule.Key == assignment.RuleKey);

        MySubject = assignment.Subject;
        _subjectA = assignment.SubjectA;
        _subjectB = assignment.SubjectB;
    }
    
    public bool ApplyRule(int day)
    {
        return _myRule.RunRule(day,  _subjectA, _subjectB);
    }
}