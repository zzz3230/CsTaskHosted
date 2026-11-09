using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NUnit.Framework;

namespace CsTaskHosted.Tests;

[TestFixture]
public class SemesterRunnerTest
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static Task<SemesterResult> Run(
        IEnumerable<ITeacher> teachers,
        ISkipStrategy strategy,
        IHistory history,
        CancellationToken cancellationToken)
    {
        var runner = new SemesterRunner(
            NullLogger<StrategyRunnerService>.Instance,
            teachers,
            strategy,
            history,
            Options.Create(new RunnerSettings { DaysDelay = 1 })
        );

        return runner.RunSemester(cancellationToken).WaitAsync(Timeout);
    }

    [TestCase(true, true, false, 1, true)]     // был, спросили
    [TestCase(true, false, false, 1, false)]   // был, не спросили
    [TestCase(false, false, false, 2, null)]   // прогулял, не спросили
    [TestCase(false, true, true, 0, null)]     // прогулял, спросили
    public async Task Day_AttendanceAndAskCombinations(
        bool attend, bool asked, bool expectedFailed, int expectedPleasure, bool? expectedWasAsked)
    {
        var history = new StudentHistory();
        var cts = new CancellationTokenSource();
        var strategy = new MockSkipStrategy(_ => [attend], 1, cts);
        var teacher = asked
            ? new MockTeacher(Subject.Calculus, 1)
            : new MockTeacher(Subject.Calculus);

        var result = await Run([teacher], strategy, history, cts.Token);

        Assert.That(result, Is.EqualTo(new SemesterResult(1, expectedPleasure, expectedFailed)));
        Assert.That(history.Attended(1, Subject.Calculus), Is.EqualTo(attend));
        Assert.That(history.WasAsked(1, Subject.Calculus), Is.EqualTo(expectedWasAsked));
        Assert.That(strategy.CalledDays, Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public async Task History_RecordsEachDaySeparately()
    {
        var history = new StudentHistory();
        var cts = new CancellationTokenSource();

        // Calculus, LinearAlgebra
        bool[][] decisions =
        [
            [true, false],  // день 1
            [false, true],  // день 2
            [true, true]    // день 3
        ];
        var strategy = new MockSkipStrategy(day => decisions[day - 1], 3, cts);

        var result = await Run(
            [
                new MockTeacher(Subject.Calculus, 1, 3),
                new MockTeacher(Subject.LinearAlgebra, 2)
            ],
            strategy, history, cts.Token);

        Assert.That(result, Is.EqualTo(new SemesterResult(3, 5, false)));

        Assert.That(history.WasAsked(1, Subject.Calculus), Is.True);
        Assert.That(history.WasAsked(1, Subject.LinearAlgebra), Is.Null);
        Assert.That(history.WasAsked(2, Subject.Calculus), Is.Null);
        Assert.That(history.WasAsked(2, Subject.LinearAlgebra), Is.True);
        Assert.That(history.WasAsked(3, Subject.Calculus), Is.True);
        Assert.That(history.WasAsked(3, Subject.LinearAlgebra), Is.False);
    }

    [TestCase(true, true, 0)]   
    [TestCase(false, false, 3)]
    public async Task Yesterday_IsVisibleToRuleNextDay(bool askCalculusOnDay1, bool expectedFailed, int expectedPleasure)
    {
        var history = new StudentHistory();
        var cts = new CancellationTokenSource();

        List<Subject> subjects = [Subject.Calculus, Subject.Physics];
        var physics = new Teacher(
            Subject.Physics,
            subjects,
            [new TeacherRuleDependsA(history)],
            new MockRandomSource([
                0, // my rule
                subjects.IndexOf(Subject.Calculus), // subject A
                subjects.IndexOf(Subject.Physics) // subject B
            ])
        );
        var calculus = askCalculusOnDay1
            ? new MockTeacher(Subject.Calculus, 1)
            : new MockTeacher(Subject.Calculus);

        // Calculus, Physics
        bool[][] decisions =
        [
            [true, true],
            [true, false] 
        ];
        var strategy = new MockSkipStrategy(day => decisions[day - 1], 2, cts);

        var result = await Run([calculus, physics], strategy, history, cts.Token);

        Assert.That(result, Is.EqualTo(new SemesterResult(2, expectedPleasure, expectedFailed)));
    }
    

    [Test]
    public async Task Fail_LaterTeachersNotAskedThatDay()
    {
        var history = new StudentHistory();
        var cts = new CancellationTokenSource();

        var strategy = new MockSkipStrategy(_ => [false, true], 100, cts);
        var calculus = new MockTeacher(Subject.Calculus, 1);
        var physics = new MockTeacher(Subject.Physics, 1);

        var result = await Run([physics, calculus], strategy, history, cts.Token);

        Assert.That(result.Failed, Is.True);
        Assert.That(calculus.CalledDays, Is.EqualTo([1]));
        Assert.That(physics.CalledDays, Is.Empty);
        Assert.That(history.WasAsked(1, Subject.Physics), Is.False);
    }

    [Test]
    public async Task Decision_IndexMapsToSortedSubjects()
    {
        var history = new StudentHistory();
        var cts = new CancellationTokenSource();

        var strategy = new MockSkipStrategy(_ => [true, false, true], 1, cts);

        var result = await Run(
            [
                new MockTeacher(Subject.English),
                new MockTeacher(Subject.Calculus),
                new MockTeacher(Subject.Physics)
            ],
            strategy, history, cts.Token);

        Assert.That(result, Is.EqualTo(new SemesterResult(1, 2, false)));
        Assert.That(history.Attended(1, Subject.Calculus), Is.True);
        Assert.That(history.Attended(1, Subject.Physics), Is.False);
        Assert.That(history.Attended(1, Subject.English), Is.True);
    }
}
