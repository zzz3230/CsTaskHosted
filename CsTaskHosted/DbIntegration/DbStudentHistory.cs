namespace CsTaskHosted.DbIntegration;

public class DbStudentHistory : IHistory
{
    public bool Attended(int day, Subject subject)
    {
        throw new NotImplementedException();
    }

    public bool? WasAsked(int day, Subject subject)
    {
        throw new NotImplementedException();
    }

    public void SetAttended(int day, Subject subject)
    {
        throw new NotImplementedException();
    }

    public void SetAsked(int day, Subject subject)
    {
        throw new NotImplementedException();
    }
}