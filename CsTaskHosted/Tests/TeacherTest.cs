using NUnit.Framework;

namespace CsTaskHosted.Tests;

[TestFixture]
public class TeacherTest
{
    [Test]
    public void TeacherAssigner_UsesRandomForRuleAndSubjects()
    {
        Subject[] subjects = Enum.GetValues<Subject>();
        var history = new StudentHistory();
        ITeacherRule[] rules = [new TeacherRuleDependsA(history), new TeacherRuleDependsAAndB(history)];
        int[] randomValues = subjects
            .SelectMany(_ => new[]
            {
                1, // my rule
                Array.IndexOf(subjects, Subject.Physics), // subject A
                Array.IndexOf(subjects, Subject.English) // subject B
            })
            .ToArray();

        var assignments = new TeacherAssigner(rules, new MockRandomSource(randomValues)).CreateAssignments();

        Assert.That(assignments.Select(x => x.Subject), Is.EqualTo(subjects));
        Assert.That(
            assignments.Select(x => (x.RuleKey, x.SubjectA, x.SubjectB)).Distinct(),
            Is.EqualTo(new[] { (rules[1].Key, Subject.Physics, Subject.English) }));
    }

    [Test]
    public void Teacher_ProbabilityRule()
    {
        var rule = new TeacherRuleWithProbability(new MockRandomSource(
            [],
            [true, false, false, true])
        );
        var t = new Teacher(
            new TeacherAssignment(Subject.English, rule.Key, Subject.Calculus, Subject.Physics),
            [rule]
            );

        Assert.That(t.MySubject, Is.EqualTo(Subject.English));
        Assert.That(t.ApplyRule(1), Is.True);
        Assert.That(t.ApplyRule(2), Is.False);
        Assert.That(t.ApplyRule(3), Is.False);
        Assert.That(t.ApplyRule(4), Is.True);
    }
    
    [Test]
    public void Teacher_DependsARule()
    {
        StudentHistory history = new StudentHistory();

        var rule = new TeacherRuleDependsA(history);
        var t = new Teacher(
            new TeacherAssignment(Subject.DiscreteMath, rule.Key, Subject.Physics, Subject.DiscreteMath),
            [rule]
        );

        Assert.That(t.MySubject, Is.EqualTo(Subject.DiscreteMath));

        Assert.That(t.ApplyRule(1), Is.False);
        history.SetAsked(1, Subject.Physics);
        Assert.That(t.ApplyRule(2), Is.True);
        Assert.That(t.ApplyRule(3), Is.False);
        history.SetAsked(3, Subject.DiscreteMath);
        history.SetAsked(3, Subject.English);
        history.SetAsked(3, Subject.Calculus);
        history.SetAsked(3, Subject.LinearAlgebra);
        history.SetAsked(3, Subject.Programming);
        Assert.That(t.ApplyRule(4), Is.False);
        Assert.That(t.ApplyRule(5), Is.False);
        history.SetAsked(5, Subject.Calculus);
        history.SetAsked(5, Subject.Physics);
        Assert.That(t.ApplyRule(6), Is.True);
    }

    [Test]
    public void Teacher_DependsAAndBRule()
    {
        StudentHistory history = new StudentHistory();

        var rule = new TeacherRuleDependsAAndB(history);
        var t = new Teacher(
            new TeacherAssignment(Subject.English, rule.Key, Subject.Programming, Subject.English),
            [rule]
        );

        Assert.That(t.MySubject, Is.EqualTo(Subject.English));

        Assert.That(t.ApplyRule(1), Is.False);
        history.SetAsked(1, Subject.Programming);
        Assert.That(t.ApplyRule(2), Is.True);
        Assert.That(t.ApplyRule(3), Is.False);
        history.SetAsked(3, Subject.English);
        history.SetAsked(3, Subject.Programming);
        Assert.That(t.ApplyRule(4), Is.False);
        Assert.That(t.ApplyRule(5), Is.False);
        history.SetAsked(5, Subject.English);
        Assert.That(t.ApplyRule(6), Is.True);
    }
}