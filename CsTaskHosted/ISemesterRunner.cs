using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CsTaskHosted;

public interface ISemesterRunner
{
    public Task RunSemester(CancellationToken cancellationToken);
}


public class SemesterRunner(
    ILogger<StrategyRunnerService> logger,
    IEnumerable<ITeacher> teachers,
    ISkipStrategy skipStrategy,
    IHistory history,
    IOptions<RunnerSettings> runnerSettings
    ) : ISemesterRunner
{
    public async Task RunSemester(CancellationToken cancellationToken)
    {
        List<ITeacher> teachersList = teachers.OrderBy(x => x.MySubject).ToList();
        Subject[] subjects = teachersList.Select(x => x.MySubject).ToArray();
        
        int day = 1;
        int pleasure = 0;
        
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
            
            foreach (var teacher in teachersList)
            {
                bool asked = teacher.ApplyRule(day);
                if (asked)
                {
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

            if (isEnd)
            {
                logger.LogInformation("Semester failed");
                break;
            }

            day++;
            pleasure++;

            try
            {
                await Task.Delay(runnerSettings.Value.DaysDelay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}