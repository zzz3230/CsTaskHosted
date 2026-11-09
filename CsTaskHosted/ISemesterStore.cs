namespace CsTaskHosted;

public record DayRecord(int DayNumber, int Pleasure);

public interface ISemesterStore
{
    Task<int> StartSemesterAsync(CancellationToken ct);
    Task SaveDayAsync(int semesterId, DayRecord day, CancellationToken ct);
    Task FinishSemesterAsync(int semesterId, SemesterResult result, CancellationToken ct);
}