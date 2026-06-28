using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class PracticeAnswerFeedbackResultTests
{
    [Test]
    public void DefaultValues_AreSafeForRendering()
    {
        var result = new PracticeAnswerFeedbackResult();

        Assert.Multiple(() =>
        {
            Assert.That(result.IsLimitReached, Is.False);
            Assert.That(result.UpgradeMessage, Is.Empty);
            Assert.That(result.ErrorMessage, Is.Empty);
            Assert.That(result.OverallBand, Is.Empty);
            Assert.That(result.Strengths, Is.Empty);
            Assert.That(result.Improvements, Is.Empty);
            Assert.That(result.ModelPhrasing, Is.Empty);
        });
    }

    [Test]
    public void Properties_CanBeSetAndRead()
    {
        var result = new PracticeAnswerFeedbackResult
        {
            IsLimitReached = true,
            UpgradeMessage = "Upgrade",
            ErrorMessage = "Could not save",
            OverallBand = "Strong",
            Strengths = ["Clear story"],
            Improvements = ["Add metrics"],
            ModelPhrasing = "Specifically, I shipped X in Y weeks."
        };

        Assert.Multiple(() =>
        {
            Assert.That(result.IsLimitReached, Is.True);
            Assert.That(result.UpgradeMessage, Is.EqualTo("Upgrade"));
            Assert.That(result.ErrorMessage, Is.EqualTo("Could not save"));
            Assert.That(result.OverallBand, Is.EqualTo("Strong"));
            Assert.That(result.Strengths, Is.EqualTo(new[] { "Clear story" }));
            Assert.That(result.Improvements, Is.EqualTo(new[] { "Add metrics" }));
            Assert.That(result.ModelPhrasing, Is.EqualTo("Specifically, I shipped X in Y weeks."));
        });
    }
}
