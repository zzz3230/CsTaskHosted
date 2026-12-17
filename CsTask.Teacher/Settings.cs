using CsTask.Contracts;

namespace CsTask.Teacher;

public sealed class TeacherSettings
{
    public const string Position = "Teacher";

    public Subject Subject { get; set; }
    public string RuleKey { get; set; } = "";
    public Subject SubjectA { get; set; }
    public Subject SubjectB { get; set; }
}

public enum HistoryWriteMode
{
    Http,
    Queue
}

public sealed class HistorySettings
{
    public const string Position = "History";

    public string BaseUrl { get; set; } = "http://localhost:5100";
    public HistoryWriteMode WriteMode { get; set; } = HistoryWriteMode.Queue;

    public int ReadWaitMs { get; set; } = 5000;

    public int ReadAttempts { get; set; } = 3;
}

public sealed class RabbitMqSettings
{
    public const string Position = "RabbitMq";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string User { get; set; } = "guest";
    public string Password { get; set; } = "guest";
}
