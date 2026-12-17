using System.Net;
using CsTask.Contracts;
using Microsoft.Extensions.Options;

namespace CsTask.Teacher;

public interface IHistoryReader
{
    Task<bool> WasAskedAsync(Guid semesterId, Subject subject, int day, CancellationToken ct);
}

public sealed class HistoryNotReadyException(string message) : Exception(message);

public sealed class HistoryClient(
    HttpClient http,
    IOptions<HistorySettings> settings,
    ILogger<HistoryClient> logger
    ) : IHistoryReader
{
    public async Task<bool> WasAskedAsync(Guid semesterId, Subject subject, int day, CancellationToken ct)
    {
        if (day < 1)
            return false;

        var s = settings.Value;
        for (int attempt = 1; attempt <= s.ReadAttempts; attempt++)
        {
            using var response = await http.GetAsync(HistoryApi.WasAskedPath(semesterId, subject, day, s.ReadWaitMs), ct);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                logger.LogWarning("History has no {Subject} day {Day} yet (attempt {Attempt}/{Attempts})",
                    subject, day, attempt, s.ReadAttempts);
                continue;
            }

            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<WasAskedResponse>(ct)
                ?? throw new InvalidOperationException("Empty response from History.");
            return body.Asked;
        }

        throw new HistoryNotReadyException($"History has no record for {subject} day {day} of semester {semesterId}.");
    }
}
