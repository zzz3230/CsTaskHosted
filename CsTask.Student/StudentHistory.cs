using CsTask.Contracts;

namespace CsTask.Student;

/// <summary>Что знает сам студент: где был и спрашивали ли там. Нужна стратегии.</summary>
public interface IReadOnlyStudentHistory
{
    /// <summary>Был ли студент на паре по предмету в указанный день.</summary>
    bool Attended(int day, Subject subject);

    /// <summary>
    /// Спросили ли по предмету в указанный день — известно только если Attended(day, subject) == true.
    /// Если студент прогулял и его не спросили — здесь null.
    /// </summary>
    bool? WasAsked(int day, Subject subject);
}

public interface IHistory : IReadOnlyStudentHistory
{
    void SetAttended(int day, Subject subject);
    void SetAsked(int day, Subject subject);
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
