using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CsTaskHosted;

public interface ISemesterRunner
{
    public Task<SemesterResult> RunSemester(CancellationToken cancellationToken);
}

public record SemesterResult(int LastDay, int Pleasure, bool Failed);


public class SemesterRunner(
    ILogger<StrategyRunnerService> logger,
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
        Subject[] subjects = teachersList.Select(x => x.MySubject).ToArray();
        
        int day = store.Current.NextDay;
        int pleasure = store.Current.Pleasure;

        while (!cancellationToken.IsCancellationRequested)
        {
            var result = skipStrategy.DecideDay(day, history);
            for (int j = 0; j < subjects.Length; j++)
            {
                if (result[j])
                {
                    history.SetAttended(day, subjects[j]);
                }
                else
                {
                    pleasure++;
                }
            }

            bool isEnd = false;
            HashSet<Subject> askedToday = new();

            foreach (var teacher in teachersList)
            {
                bool asked = teacher.ApplyRule(day);
                if (asked)
                {
                    askedToday.Add(teacher.MySubject);
                    if (history.Attended(day, teacher.MySubject) == false)
                    {
                        pleasure = 0;
                        isEnd = true;
                        break;
                    }
                    history.SetAsked(day, teacher.MySubject);
                }
            }

            var attendanceStr = string.Join('\0', result.Select(x => x ? "+" : "_").ToArray());
            logger.LogInformation($"Day {day:000}: total={pleasure:000} avg={(float)pleasure/day:00.00} [{attendanceStr}]");

            var subjectDays = subjects
                .Select((subject, j) => new SubjectDay(subject, result[j], askedToday.Contains(subject)))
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