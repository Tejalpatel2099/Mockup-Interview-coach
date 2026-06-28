using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class InterviewPrepResultTests
{
    [Test]
    public void NewInstance_HasExpectedDefaults()
    {
        var before = DateTime.UtcNow;
        var result = new InterviewPrepResult();
        var after = DateTime.UtcNow;

        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.EqualTo(0));
            Assert.That(result.InterviewRequestId, Is.EqualTo(0));
            Assert.That(result.CompanyBrief, Is.EqualTo(string.Empty));
            Assert.That(result.JobAnalysis, Is.Empty);
            Assert.That(result.TailoredQuestions, Is.Empty);
            Assert.That(result.ResumeAlignment, Is.Empty);
            Assert.That(result.FitAssessment, Is.Null);
            Assert.That(result.InterviewerQuestions, Is.Empty);
            Assert.That(result.ElevatorPitch, Is.EqualTo(string.Empty));
            Assert.That(result.GeneratedAt, Is.InRange(before, after));
        });
    }

    [Test]
    public void Properties_CanBeAssignedAndRead()
    {
        var generated = DateTime.UtcNow.AddHours(-2);
        var fit = new FitAssessment
        {
            Strengths = new List<string> { "5 years C# experience" },
            Gaps = new List<string> { "No Go experience" }
        };
        var questions = new List<TailoredQuestion>
        {
            new() { Question = "Tell me about a hard project.", Type = "behavioral", Why = "Common opener." }
        };

        var result = new InterviewPrepResult
        {
            Id = 99,
            InterviewRequestId = 11,
            CompanyBrief = "Acme builds things.",
            JobAnalysis = new List<string> { "C#", "Azure" },
            TailoredQuestions = questions,
            ResumeAlignment = new List<string> { "Your API work matches" },
            FitAssessment = fit,
            InterviewerQuestions = new List<string> { "What's the team size?" },
            ElevatorPitch = "I'm a software engineer focused on...",
            GeneratedAt = generated
        };

        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.EqualTo(99));
            Assert.That(result.InterviewRequestId, Is.EqualTo(11));
            Assert.That(result.CompanyBrief, Is.EqualTo("Acme builds things."));
            Assert.That(result.JobAnalysis, Is.EquivalentTo(new[] { "C#", "Azure" }));
            Assert.That(result.TailoredQuestions, Is.EquivalentTo(questions));
            Assert.That(result.ResumeAlignment, Is.EquivalentTo(new[] { "Your API work matches" }));
            Assert.That(result.FitAssessment, Is.SameAs(fit));
            Assert.That(result.InterviewerQuestions, Is.EquivalentTo(new[] { "What's the team size?" }));
            Assert.That(result.ElevatorPitch, Does.StartWith("I'm a software engineer"));
            Assert.That(result.GeneratedAt, Is.EqualTo(generated));
        });
    }
}

[TestFixture]
public class FitAssessmentTests
{
    [Test]
    public void NewInstance_HasExpectedDefaults()
    {
        var fit = new FitAssessment();

        Assert.Multiple(() =>
        {
            Assert.That(fit.Strengths, Is.Empty);
            Assert.That(fit.Gaps, Is.Empty);
        });
    }

    [Test]
    public void Properties_CanBeAssignedAndRead()
    {
        var fit = new FitAssessment
        {
            Strengths = new List<string> { "API design", "Cloud experience" },
            Gaps = new List<string> { "No Rust" }
        };

        Assert.Multiple(() =>
        {
            Assert.That(fit.Strengths, Is.EquivalentTo(new[] { "API design", "Cloud experience" }));
            Assert.That(fit.Gaps, Is.EquivalentTo(new[] { "No Rust" }));
        });
    }
}

[TestFixture]
public class TailoredQuestionTests
{
    [Test]
    public void NewInstance_HasExpectedDefaults()
    {
        var question = new TailoredQuestion();

        Assert.Multiple(() =>
        {
            Assert.That(question.Question, Is.EqualTo(string.Empty));
            Assert.That(question.Type, Is.EqualTo(string.Empty));
            Assert.That(question.Why, Is.EqualTo(string.Empty));
        });
    }

    [Test]
    public void Properties_CanBeAssignedAndRead()
    {
        var question = new TailoredQuestion
        {
            Question = "Why this role?",
            Type = "behavioral",
            Why = "Standard opener."
        };

        Assert.Multiple(() =>
        {
            Assert.That(question.Question, Is.EqualTo("Why this role?"));
            Assert.That(question.Type, Is.EqualTo("behavioral"));
            Assert.That(question.Why, Is.EqualTo("Standard opener."));
        });
    }
}
