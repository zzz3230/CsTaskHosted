using CsTask.Contracts;

namespace CsTask.Teacher;

public record RuleContext(Guid SemesterId, int Day, Subject A, Subject B);

public interface ITeacherRule
{
    string Key { get; }

    Task<bool> RunAsync(RuleContext context, CancellationToken ct);
}

public interface IRandomSource
{
    bool NextBoolean();
}

public sealed class RandomSource : IRandomSource
{
    public bool NextBoolean() => Random.Shared.NextDouble() > 0.5;
}

public sealed class TeacherRuleWithProbability(IRandomSource randomSource) : ITeacherRule
{
    public string Key => "probability";

    public Task<bool> RunAsync(RuleContext context, CancellationToken ct) =>
        Task.FromResult(randomSource.NextBoolean());
}

public sealed class TeacherRuleDependsA(IHistoryReader history) : ITeacherRule
{
    public string Key => "depends-a";

    public Task<bool> RunAsync(RuleContext context, CancellationToken ct) =>
        history.WasAskedAsync(context.SemesterId, context.A, context.Day - 1, ct);
}

public sealed class TeacherRuleDependsAAndB(IHistoryReader history) : ITeacherRule
{
    public string Key => "depends-a-and-b";

    public async Task<bool> RunAsync(RuleContext context, CancellationToken ct)
    {
        var askedA = history.WasAskedAsync(context.SemesterId, context.A, context.Day - 1, ct);
        var askedB = history.WasAskedAsync(context.SemesterId, context.B, context.Day - 1, ct);

        return await askedA ^ await askedB;
    }
}
