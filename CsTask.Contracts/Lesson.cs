namespace CsTask.Contracts;

// POST /lesson student -> teacher
public record LessonRequest(Guid SemesterId, int Day, bool Attended);

/// teacher -> student
public record LessonResponse(Subject Subject, int Day, bool Asked);

public static class TeacherApi
{
    public const string LessonPath = "lesson";
}
