using NUnit.Framework;

namespace CsTaskHosted.Tests;

[TestFixture]
public class TeacherTest
{

    [Test]
    public void Teacher_ProbabilityRule()
    {
        List<Subject> subjects = Enum.GetValues<Subject>().ToList();
        
        List<ITeacherRule> rules = new List<ITeacherRule>()
        {
            new TeacherRuleWithProbability(new MockRandomSource(
                [], 
                [true, false, false, true])
            )
        };
        var t = new Teacher(
            Subject.English,
            subjects,
            rules,
            new MockRandomSource([0])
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
        List<Subject> subjects = Enum.GetValues<Subject>().ToList();
        
        StudentHistory history = new StudentHistory();
        
        List<ITeacherRule> rules = new List<ITeacherRule>()
        {
            null!,
            new TeacherRuleDependsA(history)
        };
        
        var t = new Teacher(
            Subject.DiscreteMath,
            subjects,
            rules,
            new MockRandomSource([
                1, // my rule 
                subjects.IndexOf(Subject.Physics), // subject A
                subjects.IndexOf(Subject.DiscreteMath) // subject B
            ])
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
        List<Subject> subjects = Enum.GetValues<Subject>().ToList();
        
        StudentHistory history = new StudentHistory();
        
        List<ITeacherRule> rules = new List<ITeacherRule>()
        {
            null!,
            null!,
            new TeacherRuleDependsAAndB(history)
        };
        
        var t = new Teacher(
            Subject.English,
            subjects,
            rules,
            new MockRandomSource([
                2, // my rule 
                subjects.IndexOf(Subject.Programming), // subject A
                subjects.IndexOf(Subject.English) // subject B
            ])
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