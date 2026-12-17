namespace CsTaskHosted;

public sealed class TeacherAssigner(IEnumerable<ITeacherRule> rules, IRandomSource randomSource)
{
    public IReadOnlyList<TeacherAssignment> CreateAssignments()
    {
        var rulesList = rules.ToList();
        Subject[] subjects = Enum.GetValues<Subject>();

        return subjects
            .Select(subject =>
            {
                var rule = rulesList[randomSource.NextInt(rulesList.Count)];
                var ids = randomSource.Next2Int(subjects.Length);
                return new TeacherAssignment(subject, rule.Key, subjects[ids[0]], subjects[ids[1]]);
            })
            .ToList();
    }
}
