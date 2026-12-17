namespace CsTask.Student;

public interface ISkipStrategy
{
    string Name { get; }

    /// <summary>
    /// Решение на день для каждого предмета. true означает посещение пары.
    /// Вызывается один раз в начале дня до получения сегодняшних исходов.
    /// </summary>
    bool[] DecideDay(int day, IReadOnlyStudentHistory history);
}
