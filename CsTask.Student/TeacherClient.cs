using System.Net.Http.Json;
using CsTask.Contracts;
using Microsoft.Extensions.Logging;

namespace CsTask.Student;

public interface ITeacher
{
    Subject MySubject { get; }

    Task<bool> AskAsync(Guid semesterId, int day, bool attended, CancellationToken ct);
}

public sealed class HttpTeacher(Subject subject, HttpClient http, ILogger<HttpTeacher> logger) : ITeacher
{
    private const int MaxAttempts = 10;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(1);

    public Subject MySubject => subject;

    public async Task<bool> AskAsync(Guid semesterId, int day, bool attended, CancellationToken ct)
    {
        var request = new LessonRequest(semesterId, day, attended);

        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await http.PostAsJsonAsync(TeacherApi.LessonPath, request, ct);
                response.EnsureSuccessStatusCode();

                var body = await response.Content.ReadFromJsonAsync<LessonResponse>(ct)
                    ?? throw new InvalidOperationException($"Empty response from {subject} teacher.");
                return body.Asked;
            }
            catch (HttpRequestException e) when (attempt < MaxAttempts)
            {
                logger.LogWarning("{Subject} teacher: {Error}, retry {Attempt}/{Max}", subject, e.Message, attempt, MaxAttempts);
                await Task.Delay(RetryDelay, ct);
            }
        }
    }
}
