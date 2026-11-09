namespace CsTaskHosted;

public interface IHistory : IReadOnlyStudentHistory
{
    public void SetAttended(int day, Subject subject);
    public void SetAsked(int day, Subject subject);
}

public class StudentHistory : IHistory
{
    private readonly Dictionary<int, HashSet<Subject>> _attendedHistory = new();
    private readonly Dictionary<int, HashSet<Subject>> _askedHistory = new();

    public void SetAttended(int day, Subject subject)
    {
        if (!_attendedHistory.ContainsKey(day))
            _attendedHistory[day] = new();
        
        _attendedHistory[day].Add(subject);
    }

    public void SetAsked(int day, Subject subject)
    {
        if (!_askedHistory.ContainsKey(day))
            _askedHistory[day] = new();
        
        _askedHistory[day].Add(subject);
    }
    
    public bool Attended(int day, Subject subject)
    {
        return _attendedHistory.TryGetValue(day, out var subjects) && subjects.Contains(subject);
    }

    public bool? WasAsked(int day, Subject subject)
    {
        if (_askedHistory.TryGetValue(day, out var value) && value.Contains(subject))
            return true;

        return Attended(day, subject) ? false : null;
    }
}

