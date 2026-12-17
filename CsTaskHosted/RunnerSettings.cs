namespace CsTaskHosted;

public class RunnerSettings
{
    public const string Position = "RunnerSettings";

    public int DaysDelay { get; set; } = -1;
    public bool StopOnFail { get; set; } = false;
    public int SemesterDays { get; set; } = 100;
}