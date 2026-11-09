namespace CsTaskHosted;

public interface ITeacherAssignmentStore
{
    public Subject? MySubject { get; init; }
    public Subject SubjectA { get; set; }
    public Subject SubjectB { get; set; }
    public int RuleId { get; set; }
}