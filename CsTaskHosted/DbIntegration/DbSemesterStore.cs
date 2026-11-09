namespace CsTaskHosted.DbIntegration;

public class DbSemesterStore : ISemesterStore
{
    public Task<int> StartSemesterAsync(CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public Task SaveDayAsync(int semesterId, DayRecord day, CancellationToken ct)
    {
        throw new NotImplementedException();
    }

    public Task FinishSemesterAsync(int semesterId, SemesterResult result, CancellationToken ct)
    {
        throw new NotImplementedException();
    }
}