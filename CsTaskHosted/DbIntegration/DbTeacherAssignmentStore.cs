namespace CsTaskHosted.DbIntegration;

public class DbTeacherAssignmentStore : ITeacherAssignmentStore
{
    public Subject? MySubject { get; init; }
    public Subject SubjectA { get; set; }
    public Subject SubjectB { get; set; }
    public int RuleId { get; set; }
}