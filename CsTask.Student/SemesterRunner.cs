using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CsTask.Student;

public interface ISemesterRunner
{
    Task<SemesterResult> RunSemester(CancellationToken cancellationToken);
}

public record SemesterResult(int LastDay, int Pleasure, bool Failed);

public class SemesterRunner(
    ILogger<SemesterRunner> logger,
    IEnumerable<ITeacher> teachers,
    ISkipStrategy skipStrategy,
    IHistory history,
    ISemesterStore store,
    IOptions<RunnerSettings> runnerSettings
    ) : ISemesterRunner
{
    public async Task<SemesterResult> RunSemester(CancellationToken cancellationToken)
    {
        List<ITeacher> teachersList = teachers.OrderBy(x => x.MySubject).ToList();
        var subjects = teachersList.Select(x => x.MySubject).ToArray();

        Guid semesterId = store.Current.Id;
        int day = store.Current.NextDay;
        int pleasure = store.Current.Pleasure;

        while (!cancellationToken.IsCancellationRequested)
        {
            var result = skipStrategy.DecideDay(day, history);
            for (int j = 0; j < subjects.Length; j++)
            {
                if (result[j])
                    history.SetAttended(day, subjects[j]);
                else
                    pleasure++;
            }

            bool[] asked;
            try
            {
                asked = await Task.WhenAll(
                    teachersList.Select((teacher, j) => teacher.AskAsync(semesterId, day, result[j], cancellationToken)));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            bool isEnd = false;
            for (int j = 0; j < subjects.Length; j++)
            {
                if (!asked[j])
                    continue;

                if (!result[j])
                {
                    pleasure = 0;
                    isEnd = true;
                    continue;
                }

                history.SetAsked(day, subjects[j]);
            }

            var attendanceStr = string.Concat(result.Select(x => x ? "+" : "_"));
            var askedStr = string.Concat(asked.Select(x => x ? "?" : "."));
            logger.LogInformation($"Day {day:000}: total={pleasure:000} avg={(float)pleasure / day:00.00} [{attendanceStr}] [{askedStr}]");

            var subjectDays = subjects
                .Select((subject, j) => new SubjectDay(subject, result[j], asked[j]))
                .ToList();

            if (isEnd)
            {
                logger.LogInformation("Semester failed");
                var failedResult = new SemesterResult(day, pleasure, true);
                await store.FinishAsync(new DayRecord(day, pleasure, subjectDays), failedResult, cancellationToken);
                return failedResult;
            }

            pleasure++;
            var finishedDay = new DayRecord(day, pleasure, subjectDays);

            if (day >= runnerSettings.Value.SemesterDays)
            {
                logger.LogInformation("Semester completed");
                var completedResult = new SemesterResult(day, pleasure, false);
                await store.FinishAsync(finishedDay, completedResult, cancellationToken);
                return completedResult;
            }

            day++;

            try
            {
                await store.SaveDayAsync(finishedDay, cancellationToken);
                await Task.Delay(runnerSettings.Value.DaysDelay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        return new SemesterResult(day - 1, pleasure, false);
    }
}
