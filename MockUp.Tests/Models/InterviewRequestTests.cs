using MockUp.Models;

namespace MockUp.Tests.Models;

[TestFixture]
public class InterviewRequestTests
{
    [Test]
    public void NewInstance_HasExpectedDefaults()
    {
        var before = DateTime.UtcNow;
        var request = new InterviewRequest();
        var after = DateTime.UtcNow;

        Assert.Multiple(() =>
        {
            Assert.That(request.Id, Is.EqualTo(0));
            Assert.That(request.CustomerId, Is.EqualTo(0));
            Assert.That(request.CompanyName, Is.EqualTo(string.Empty));
            Assert.That(request.JobTitle, Is.EqualTo(string.Empty));
            Assert.That(request.JobDescription, Is.EqualTo(string.Empty));
            Assert.That(request.JobListingUrl, Is.Null);
            Assert.That(request.ResumeFilename, Is.EqualTo(string.Empty));
            Assert.That(request.ResumeContentType, Is.EqualTo(string.Empty));
            Assert.That(request.ResumeData, Is.Empty);
            Assert.That(request.CoverLetterFilename, Is.Null);
            Assert.That(request.CoverLetterContentType, Is.Null);
            Assert.That(request.CoverLetterData, Is.Null);
            Assert.That(request.CreatedAt, Is.InRange(before, after));
        });
    }

    [Test]
    public void Properties_CanBeAssignedAndRead()
    {
        var resumeBytes = new byte[] { 1, 2, 3 };
        var coverLetterBytes = new byte[] { 4, 5, 6 };
        var created = DateTime.UtcNow.AddDays(-1);

        var request = new InterviewRequest
        {
            Id = 42,
            CustomerId = 7,
            CompanyName = "Acme Corp",
            JobTitle = "Software Engineer",
            JobDescription = "Build things.",
            JobListingUrl = "https://example.com/job",
            ResumeFilename = "resume.pdf",
            ResumeContentType = "application/pdf",
            ResumeData = resumeBytes,
            CoverLetterFilename = "cover.pdf",
            CoverLetterContentType = "application/pdf",
            CoverLetterData = coverLetterBytes,
            CreatedAt = created
        };

        Assert.Multiple(() =>
        {
            Assert.That(request.Id, Is.EqualTo(42));
            Assert.That(request.CustomerId, Is.EqualTo(7));
            Assert.That(request.CompanyName, Is.EqualTo("Acme Corp"));
            Assert.That(request.JobTitle, Is.EqualTo("Software Engineer"));
            Assert.That(request.JobDescription, Is.EqualTo("Build things."));
            Assert.That(request.JobListingUrl, Is.EqualTo("https://example.com/job"));
            Assert.That(request.ResumeFilename, Is.EqualTo("resume.pdf"));
            Assert.That(request.ResumeContentType, Is.EqualTo("application/pdf"));
            Assert.That(request.ResumeData, Is.EqualTo(resumeBytes));
            Assert.That(request.CoverLetterFilename, Is.EqualTo("cover.pdf"));
            Assert.That(request.CoverLetterContentType, Is.EqualTo("application/pdf"));
            Assert.That(request.CoverLetterData, Is.EqualTo(coverLetterBytes));
            Assert.That(request.CreatedAt, Is.EqualTo(created));
        });
    }

    [Test]
    public void OptionalProperties_CanBeSetToNull()
    {
        var request = new InterviewRequest
        {
            JobListingUrl = null,
            CoverLetterFilename = null,
            CoverLetterContentType = null,
            CoverLetterData = null
        };

        Assert.Multiple(() =>
        {
            Assert.That(request.JobListingUrl, Is.Null);
            Assert.That(request.CoverLetterFilename, Is.Null);
            Assert.That(request.CoverLetterContentType, Is.Null);
            Assert.That(request.CoverLetterData, Is.Null);
        });
    }
}
