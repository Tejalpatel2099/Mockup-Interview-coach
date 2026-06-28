using System.Reflection;
using System.Text;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;

namespace MockUp.Tests;

[TestFixture]
public class InterviewPrepGeneratorTests
{
    private static IConfiguration ConfigWithKey(string key = "sk-test-not-a-real-key") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OPENAI_API_KEY"] = key
        })
        .Build();

    [Test]
    public void Constructor_WithValidDependencies_DoesNotThrow()
    {
        Assert.DoesNotThrow(() => new InterviewPrepGenerator(ConfigWithKey(), new ResumeTextExtractor()));
    }

    [Test]
    public void IsConfigured_WithApiKeyInConfiguration_ReturnsTrue()
    {
        var generator = new InterviewPrepGenerator(ConfigWithKey(), new ResumeTextExtractor());

        Assert.That(generator.IsConfigured, Is.True);
    }

    [Test]
    public void IsConfigured_WithBlankApiKey_ReturnsFalse()
    {
        var original = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        try
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", null);
            var generator = new InterviewPrepGenerator(ConfigWithKey("   "), new ResumeTextExtractor());

            Assert.That(generator.IsConfigured, Is.False);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", original);
        }
    }

    [Test]
    public void IsConfigured_WithApiKeyInEnvironment_ReturnsTrue()
    {
        var original = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        try
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", "sk-from-env");

            var generator = new InterviewPrepGenerator(new ConfigurationBuilder().Build(), new ResumeTextExtractor());

            Assert.That(generator.IsConfigured, Is.True);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", original);
        }
    }

    [Test]
    public async Task GenerateAsync_WhenNotConfigured_ReturnsNull()
    {
        var original = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        try
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", null);
            var generator = new TestInterviewPrepGenerator(new ConfigurationBuilder().Build(), "{}");

            var result = await generator.GenerateAsync(Request());

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.Null);
                Assert.That(generator.CapturedPrompt, Is.Null);
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", original);
        }
    }

    [Test]
    public void GenerateAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), "{}");

        Assert.ThrowsAsync<ArgumentNullException>(async () => await generator.GenerateAsync(null!));
    }

    [Test]
    public async Task GenerateAsync_ParsesFullJsonResponse()
    {
        var generatedAtBefore = DateTime.UtcNow;
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), """
            {
              "companyBrief": "A focused company brief.",
              "jobAnalysis": ["analysis one", "analysis two"],
              "tailoredQuestions": [
                { "question": "Tell me about a project.", "type": "behavioral", "why": "It matches the role." }
              ],
              "resumeAlignment": ["C# experience"],
              "fitAssessment": { "strengths": ["Backend work"], "gaps": ["Cloud depth"] },
              "interviewerQuestions": ["How is success measured?"],
              "elevatorPitch": "I build reliable software."
            }
            """);

        var result = await generator.GenerateAsync(Request(id: 42));

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.InterviewRequestId, Is.EqualTo(42));
            Assert.That(result.CompanyBrief, Is.EqualTo("A focused company brief."));
            Assert.That(result.JobAnalysis, Is.EqualTo(new[] { "analysis one", "analysis two" }));
            Assert.That(result.TailoredQuestions, Has.Count.EqualTo(1));
            Assert.That(result.TailoredQuestions[0].Question, Is.EqualTo("Tell me about a project."));
            Assert.That(result.TailoredQuestions[0].Type, Is.EqualTo("behavioral"));
            Assert.That(result.TailoredQuestions[0].Why, Is.EqualTo("It matches the role."));
            Assert.That(result.ResumeAlignment, Is.EqualTo(new[] { "C# experience" }));
            Assert.That(result.FitAssessment!.Strengths, Is.EqualTo(new[] { "Backend work" }));
            Assert.That(result.FitAssessment.Gaps, Is.EqualTo(new[] { "Cloud depth" }));
            Assert.That(result.InterviewerQuestions, Is.EqualTo(new[] { "How is success measured?" }));
            Assert.That(result.ElevatorPitch, Is.EqualTo("I build reliable software."));
            Assert.That(result.GeneratedAt, Is.GreaterThanOrEqualTo(generatedAtBefore));
        });
    }

    [Test]
    public async Task GenerateAsync_WithNullJsonProperties_UsesDefaults()
    {
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), """
            {
              "companyBrief": null,
              "jobAnalysis": null,
              "tailoredQuestions": [{ "question": null, "type": null, "why": null }],
              "resumeAlignment": null,
              "fitAssessment": { "strengths": null, "gaps": null },
              "interviewerQuestions": null,
              "elevatorPitch": null
            }
            """);

        var result = await generator.GenerateAsync(Request());

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.CompanyBrief, Is.Empty);
            Assert.That(result.JobAnalysis, Is.Empty);
            Assert.That(result.TailoredQuestions, Has.Count.EqualTo(1));
            Assert.That(result.TailoredQuestions[0].Question, Is.Empty);
            Assert.That(result.TailoredQuestions[0].Type, Is.Empty);
            Assert.That(result.TailoredQuestions[0].Why, Is.Empty);
            Assert.That(result.ResumeAlignment, Is.Empty);
            Assert.That(result.FitAssessment!.Strengths, Is.Empty);
            Assert.That(result.FitAssessment.Gaps, Is.Empty);
            Assert.That(result.InterviewerQuestions, Is.Empty);
            Assert.That(result.ElevatorPitch, Is.Empty);
        });
    }

    [Test]
    public async Task GenerateAsync_WithEmptyJson_UsesEmptyCollectionsAndNullFitAssessment()
    {
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), "{}");

        var result = await generator.GenerateAsync(Request());

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.CompanyBrief, Is.Empty);
            Assert.That(result.JobAnalysis, Is.Empty);
            Assert.That(result.TailoredQuestions, Is.Empty);
            Assert.That(result.ResumeAlignment, Is.Empty);
            Assert.That(result.FitAssessment, Is.Null);
            Assert.That(result.InterviewerQuestions, Is.Empty);
            Assert.That(result.ElevatorPitch, Is.Empty);
        });
    }

    [Test]
    public async Task GenerateAsync_BuildsPromptWithExtractedAndTruncatedInputs()
    {
        var longResume = new string('r', 8001);
        var longJobDescription = new string('j', 6001);
        var request = Request(
            jobDescription: longJobDescription,
            resumeText: longResume,
            coverLetterText: "cover letter body");
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), "{}");

        await generator.GenerateAsync(request);

        Assert.That(generator.CapturedPrompt, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(generator.CapturedPrompt, Does.Contain("Company name: Contoso"));
            Assert.That(generator.CapturedPrompt, Does.Contain("Job title: Software Engineer"));
            Assert.That(generator.CapturedPrompt, Does.Contain(new string('j', 6000) + "\n[truncated]"));
            Assert.That(generator.CapturedPrompt, Does.Contain(new string('r', 8000) + "\n[truncated]"));
            Assert.That(generator.CapturedPrompt, Does.Contain("Cover letter:"));
            Assert.That(generator.CapturedPrompt, Does.Contain("cover letter body"));
        });
    }

    [Test]
    public async Task GenerateAsync_WithSelectedServiceIds_OnlyKeepsSelectedSections()
    {
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), """
            {
              "companyBrief": "A focused company brief.",
              "jobAnalysis": ["analysis one"],
              "tailoredQuestions": [
                { "question": "Tell me about a project.", "type": "behavioral", "why": "It matches the role." }
              ],
              "resumeAlignment": ["C# experience"],
              "fitAssessment": { "strengths": ["Backend work"], "gaps": ["Cloud depth"] },
              "interviewerQuestions": ["How is success measured?"],
              "elevatorPitch": "I build reliable software."
            }
            """);

        var result = await generator.GenerateAsync(
            Request(),
            [InterviewPrepServiceIds.CompanyBrief, InterviewPrepServiceIds.PracticeQuestions]);

        Assert.That(generator.CapturedPrompt, Does.Contain("- 2: company brief"));
        Assert.That(generator.CapturedPrompt, Does.Contain("- 5: practice questions"));
        Assert.That(generator.CapturedPrompt, Does.Not.Contain("- 3: elevator pitch"));
        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.SelectedServiceIds, Is.EqualTo(new[]
            {
                InterviewPrepServiceIds.CompanyBrief,
                InterviewPrepServiceIds.PracticeQuestions
            }));
            Assert.That(result.CompanyBrief, Is.EqualTo("A focused company brief."));
            Assert.That(result.TailoredQuestions, Has.Count.EqualTo(1));
            Assert.That(result.ElevatorPitch, Is.Empty);
            Assert.That(result.JobAnalysis, Is.Empty);
            Assert.That(result.ResumeAlignment, Is.Empty);
            Assert.That(result.FitAssessment, Is.Null);
            Assert.That(result.InterviewerQuestions, Is.Empty);
        });
    }

    [Test]
    public async Task GenerateAsync_WithEmptySelectedServiceIds_DefaultsToAllServicesInPrompt()
    {
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), "{}");

        await generator.GenerateAsync(Request(), []);

        Assert.That(generator.CapturedPrompt, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(generator.CapturedPrompt, Does.Contain("- 1: job summary/key skills and themes"));
            Assert.That(generator.CapturedPrompt, Does.Contain("- 2: company brief"));
            Assert.That(generator.CapturedPrompt, Does.Contain("- 3: elevator pitch"));
            Assert.That(generator.CapturedPrompt, Does.Contain("- 4: fit analysis"));
            Assert.That(generator.CapturedPrompt, Does.Contain("- 5: practice questions"));
            Assert.That(generator.CapturedPrompt, Does.Contain("- 6: questions to ask the interviewer"));
            Assert.That(generator.CapturedPrompt, Does.Contain("- 7: resume talking points"));
        });
    }

    [Test]
    public async Task GenerateAsync_UsesNoResumePlaceholder_WhenExtractorReturnsEmpty()
    {
        var request = Request(resumeFileName: "resume.bin", resumeText: "unsupported binary");
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), "{}");

        await generator.GenerateAsync(request);

        Assert.That(generator.CapturedPrompt, Does.Contain("[no resume text available]"));
    }

    [Test]
    public async Task GenerateAsync_WithCoverLetterFilenameButNoData_OmitsCoverLetterSection()
    {
        var request = Request(coverLetterText: "cover letter body");
        request.CoverLetterData = null;
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), "{}");

        await generator.GenerateAsync(request);

        Assert.That(generator.CapturedPrompt, Does.Not.Contain("Cover letter:"));
    }

    [Test]
    public async Task GenerateAsync_WithWhitespaceCoverLetterText_OmitsCoverLetterSection()
    {
        var request = Request(coverLetterText: "   ");
        var generator = new TestInterviewPrepGenerator(ConfigWithKey(), "{}");

        await generator.GenerateAsync(request);

        Assert.That(generator.CapturedPrompt, Does.Not.Contain("Cover letter:"));
    }

    private static InterviewRequest Request(
        int id = 7,
        string jobDescription = "Build APIs.",
        string resumeText = "C# and SQL.",
        string resumeFileName = "resume.txt",
        string? coverLetterText = null) => new()
    {
        Id = id,
        CustomerId = 3,
        CompanyName = "Contoso",
        JobTitle = "Software Engineer",
        JobDescription = jobDescription,
        ResumeFilename = resumeFileName,
        ResumeContentType = "text/plain",
        ResumeData = Encoding.UTF8.GetBytes(resumeText),
        CoverLetterFilename = coverLetterText is null ? null : "cover-letter.txt",
        CoverLetterContentType = coverLetterText is null ? null : "text/plain",
        CoverLetterData = coverLetterText is null ? null : Encoding.UTF8.GetBytes(coverLetterText),
        CreatedAt = new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc)
    };

    private sealed class TestInterviewPrepGenerator : InterviewPrepGenerator
    {
        private readonly string _responseJson;

        public TestInterviewPrepGenerator(IConfiguration configuration, string responseJson)
            : base(configuration, new ResumeTextExtractor())
        {
            _responseJson = responseJson;
        }

        public string? CapturedPrompt { get; private set; }

        protected override Task<string> CompletePromptAsync(string prompt, CancellationToken cancellationToken)
        {
            CapturedPrompt = prompt;
            return Task.FromResult(_responseJson);
        }
    }

    // --- ServiceName switch ---

    [TestCase(InterviewPrepServiceIds.JobSummary,          "job summary/key skills and themes")]
    [TestCase(InterviewPrepServiceIds.CompanyBrief,         "company brief")]
    [TestCase(InterviewPrepServiceIds.ElevatorPitch,        "elevator pitch")]
    [TestCase(InterviewPrepServiceIds.FitAnalysis,          "fit analysis")]
    [TestCase(InterviewPrepServiceIds.PracticeQuestions,    "practice questions")]
    [TestCase(InterviewPrepServiceIds.InterviewerQuestions, "questions to ask the interviewer")]
    [TestCase(InterviewPrepServiceIds.ResumeTalkingPoints,  "resume talking points")]
    [TestCase(999,                                          "unknown interview prep output")]
    public void ServiceName_KnownAndUnknownIds_ReturnExpectedLabel(int serviceId, string expected)
    {
        var method = typeof(InterviewPrepGenerator)
            .GetMethod("ServiceName", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(method, Is.Not.Null, "Expected private static method 'ServiceName'.");

        var result = (string)method!.Invoke(null, [serviceId])!;

        Assert.That(result, Is.EqualTo(expected));
    }
}
