namespace CsTask.Contracts;


//POST /history , message in queue
public record LessonOutcome(Guid SemesterId, Subject Subject, int Day, bool Asked);

// GET /history/{semesterId}/{subject}/{day}
public record WasAskedResponse(bool Asked);

public static class HistoryApi
{
    public const string RecordPath = "history";

    public static string WasAskedPath(Guid semesterId, Subject subject, int day, int waitMs) =>
        $"history/{semesterId}/{subject}/{day}?waitMs={waitMs}";
}

public static class HistoryQueue
{
    public const string Name = "history.lesson-outcomes";
}
