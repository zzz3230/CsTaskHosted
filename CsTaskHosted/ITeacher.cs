namespace CsTaskHosted;

public interface ITeacher
{
    public Subject MySubject { get; }
    public bool ApplyRule(int day);
}

public sealed class Teacher : ITeacher
{
    public Subject MySubject { get; private set; }
    
    private readonly ITeacherRule _myRule;
    
    private readonly Subject _subjectA;
    private readonly Subject _subjectB;
    
    public Teacher(Subject mySubject, IList<Subject> subjects, IEnumerable<ITeacherRule> rules, IRandomSource randomSource)
    {
        var rulesList = rules.ToList();
        _myRule = rulesList[randomSource.NextInt(rulesList.Count)];
        
        MySubject = mySubject;
        var ids = randomSource.Next2Int(subjects.Count);
        _subjectA = subjects[ids[0]];
        _subjectB = subjects[ids[1]];
    }
    
    public bool ApplyRule(int day)
    {
        return _myRule.RunRule(day,  _subjectA, _subjectB);
    }
}