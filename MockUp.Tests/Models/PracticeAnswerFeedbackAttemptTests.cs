using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class PracticeAnswerFeedbackAttemptTests
{
    [Test]
    public void DefaultValues_AreSafeForPersistence()
    {
        var attempt = new PracticeAnswerFeedbackAttempt();

        Assert.Multiple(() =>
        {
            Assert.That(attempt.Id, Is.Empty);
            Assert.That(attempt.CustomerId, Is.Zero);
            Assert.That(attempt.InterviewRequestId, Is.Zero);
            Assert.That(attempt.QuestionIndex, Is.Zero);
            Assert.That(attempt.QuestionText, Is.Empty);
            Assert.That(attempt.AnswerText, Is.Empty);
            Assert.That(attempt.OverallBand, Is.Empty);
            Assert.That(attempt.Strengths, Is.Empty);
            Assert.That(attempt.Improvements, Is.Empty);
            Assert.That(attempt.ModelPhrasing, Is.Empty);
            Assert.That(attempt.ServiceId, Is.EqualTo(InterviewPrepServiceIds.PracticeAnswerFeedback));
            Assert.That(attempt.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
        });
    }

    [Test]
    public void Properties_CanBeSetAndRead()
    {
        var createdAt = new DateTime(2026, 5, 22, 12, 0, 0, DateTimeKind.Utc);
        var attempt = new PracticeAnswerFeedbackAttempt
        {
            Id = "507f1f77bcf86cd799439011",
            CustomerId = 42,
            InterviewRequestId = 123,
            QuestionIndex = 2,
            QuestionText = "Tell me about a launch.",
            AnswerText = "I led a launch.",
            OverallBand = "Strong",
            Strengths = ["Clear story"],
            Improvements = ["Add metrics"],
            ModelPhrasing = "Specifically, I shipped X in Y weeks.",
            ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
            CreatedAt = createdAt
        };

        Assert.Multiple(() =>
        {
            Assert.That(attempt.Id, Is.EqualTo("507f1f77bcf86cd799439011"));
            Assert.That(attempt.CustomerId, Is.EqualTo(42));
            Assert.That(attempt.InterviewRequestId, Is.EqualTo(123));
            Assert.That(attempt.QuestionIndex, Is.EqualTo(2));
            Assert.That(attempt.QuestionText, Is.EqualTo("Tell me about a launch."));
            Assert.That(attempt.AnswerText, Is.EqualTo("I led a launch."));
            Assert.That(attempt.OverallBand, Is.EqualTo("Strong"));
            Assert.That(attempt.Strengths, Is.EqualTo(new[] { "Clear story" }));
            Assert.That(attempt.Improvements, Is.EqualTo(new[] { "Add metrics" }));
            Assert.That(attempt.ModelPhrasing, Is.EqualTo("Specifically, I shipped X in Y weeks."));
            Assert.That(attempt.ServiceId, Is.EqualTo(InterviewPrepServiceIds.PracticeAnswerFeedback));
            Assert.That(attempt.CreatedAt, Is.EqualTo(createdAt));
        });
    }
}
