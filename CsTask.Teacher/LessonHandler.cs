using System.Collections.Concurrent;
using CsTask.Contracts;
using Microsoft.Extensions.Options;

namespace CsTask.Teacher;

/// <summary>
/// Ответы, уже данные студенту. Если студент повторит запрос за тот же день (ретрай, перезапуск),
/// он получит тот же ответ: иначе правило "probability" могло бы ответить по-другому.
/// </summary>
public sealed class AnswerCache
{
    private readonly ConcurrentDictionary<(Guid SemesterId, int Day), bool> _answers = new();

    public bool TryGet(Guid semesterId, int day, out bool asked) => _answers.TryGetValue((semesterId, day), out asked);

    public bool GetOrAdd(Guid semesterId, int day, bool asked) => _answers.GetOrAdd((semesterId, day), asked);
}

public sealed class LessonHandler(
    IOptions<TeacherSettings> settings,
    IEnumerable<ITeacherRule> rules,
    IOutcomePublisher publisher,
    AnswerCache cache,
    ILogger<LessonHandler> logger)
{
    private readonly TeacherSettings _settings = settings.Value;
    private readonly ITeacherRule _rule = rules.Single(rule => rule.Key == settings.Value.RuleKey);

    public async Task<LessonResponse> HandleAsync(LessonRequest request, CancellationToken ct)
    {
        if (!cache.TryGet(request.SemesterId, request.Day, out bool asked))
        {
            var context = new RuleContext(request.SemesterId, request.Day, _settings.SubjectA, _settings.SubjectB);
            asked = cache.GetOrAdd(request.SemesterId, request.Day, await _rule.RunAsync(context, ct));
        }

       
        await publisher.PublishAsync(new LessonOutcome(request.SemesterId, _settings.Subject, request.Day, asked), ct);

        logger.LogInformation("Day {Day}: {Subject} attended={Attended} asked={Asked}",
            request.Day, _settings.Subject, request.Attended, asked);

        return new LessonResponse(_settings.Subject, request.Day, asked);
    }
}
