namespace CsTaskHosted;

public record SubjectDay(Subject Subject, bool Attended, bool Asked);

public record DayRecord(int DayNumber, int Pleasure, IReadOnlyList<SubjectDay> Subjects);

public record TeacherAssignment(Subject Subject, string RuleKey, Subject SubjectA, Subject SubjectB);

public record SemesterState(int Number, int NextDay, int Pleasure, IReadOnlyList<TeacherAssignment> Teachers);

public interface ISemesterStore
{
    /// <exception cref="InvalidOperationException">BeginAsync ещё не вызван.</exception>
    SemesterState Current { get; }

    Task BeginAsync(CancellationToken ct);
    Task SaveDayAsync(DayRecord day, CancellationToken ct);
    Task FinishAsync(DayRecord lastDay, SemesterResult result, CancellationToken ct);
}
