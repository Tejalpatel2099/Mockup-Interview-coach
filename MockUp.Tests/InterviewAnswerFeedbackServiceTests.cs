using Microsoft.Extensions.Configuration;
using MockUp.Services;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MockUp.Tests;

[TestFixture]
public class InterviewAnswerFeedbackServiceTests
{
    private static IConfiguration StubConfig(string? apiKey = null) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OPENAI_API_KEY"] = apiKey
        })
        .Build();

    [Test]
    public void Constructor_DoesNotRequireConnectionString()
    {
        Assert.DoesNotThrow(() => new InterviewAnswerFeedbackService(new ConfigurationBuilder().Build()));
    }

    [Test]
    public void Constructor_UsesEnvironmentVariable_WhenConfigKeyMissing()
    {
        var previousApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        Environment.SetEnvironmentVariable("OPENAI_API_KEY", "env-test-key");

        try
        {
            var service = new InterviewAnswerFeedbackService(new ConfigurationBuilder().Build());
            var apiKey = GetPrivateField<string?>(service, "_apiKey");

            Assert.That(apiKey, Is.EqualTo("env-test-key"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", previousApiKey);
        }
    }

    [Test]
    public void StaticJsonOptions_AreConfiguredForCaseInsensitiveAndIgnoreNulls()
    {
        var jsonOptions = GetStaticField<JsonSerializerOptions>(typeof(InterviewAnswerFeedbackService), "JsonOptions");

        Assert.Multiple(() =>
        {
            Assert.That(jsonOptions.PropertyNameCaseInsensitive, Is.True);
            Assert.That(jsonOptions.DefaultIgnoreCondition, Is.EqualTo(JsonIgnoreCondition.WhenWritingNull));
        });
    }

    [Test]
    public async Task GenerateFeedbackAsync_WithoutApiKey_ReturnsLocalFallback()
    {
        var previousApiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        Environment.SetEnvironmentVariable("OPENAI_API_KEY", null);

        try
        {
            var service = new InterviewAnswerFeedbackService(StubConfig());

            var result = await service.GenerateFeedbackAsync(42, "Question?", "Answer.");

            Assert.Multiple(() =>
            {
                Assert.That(result.IsLimitReached, Is.False);
                Assert.That(result.OverallBand, Is.EqualTo("OK"));
                Assert.That(result.ModelPhrasing, Does.Contain("AI feedback is not available"));
                Assert.That(result.Improvements, Has.Count.EqualTo(3));
                Assert.That(result.Strengths, Is.Not.Empty);
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", previousApiKey);
        }
    }

    [Test]
    public async Task GenerateFeedbackAsync_WithApiKey_ReturnsOpenAiFeedback()
    {
        var service = new FakeAnswerFeedbackService(StubConfig("sk-test"));

        var result = await service.GenerateFeedbackAsync(42, "Question?", "Answer.");

        Assert.Multiple(() =>
        {
            Assert.That(result.OverallBand, Is.EqualTo("Strong"));
            Assert.That(result.Strengths, Is.EqualTo(new[] { "Clear structure" }));
            Assert.That(result.Improvements, Is.EqualTo(new[] { "Add metrics", "Tighten the story" }));
            Assert.That(result.ModelPhrasing, Is.EqualTo("Specifically, I shipped X in Y weeks."));
            Assert.That(service.CapturedQuestion, Is.EqualTo("Question?"));
            Assert.That(service.CapturedAnswer, Is.EqualTo("Answer."));
        });
    }

    [Test]
    public async Task GenerateFeedbackAsync_WithContextParams_PassesAllToCallOpenAiAsync()
    {
        var service = new CapturingFeedbackService(StubConfig("sk-test"));

        await service.GenerateFeedbackAsync(
            customerId: 1,
            question: "Tell me about yourself.",
            answer: "I am a developer.",
            companyName: "Acme Corp",
            jobTitle: "Software Engineer",
            jobDescription: "Build APIs.",
            resumeText: "5 years C#.",
            questionType: "behavioral",
            questionReason: "Tests communication skills.");

        Assert.Multiple(() =>
        {
            Assert.That(service.CapturedCompanyName, Is.EqualTo("Acme Corp"));
            Assert.That(service.CapturedJobTitle, Is.EqualTo("Software Engineer"));
            Assert.That(service.CapturedJobDescription, Is.EqualTo("Build APIs."));
            Assert.That(service.CapturedResumeText, Is.EqualTo("5 years C#."));
            Assert.That(service.CapturedQuestionType, Is.EqualTo("behavioral"));
            Assert.That(service.CapturedQuestionReason, Is.EqualTo("Tests communication skills."));
        });
    }

    [Test]
    public void BuildPrompt_WithAllOptionalInputs_IncludesContextAndTruncatedSections()
    {
        var jobDescription = new string('J', 6001);
        var resumeText = new string('R', 8001);

        var prompt = InvokeStatic<string>(
            typeof(InterviewAnswerFeedbackService),
            "BuildPrompt",
            "Tell me about a project.",
            "I built one.",
            "Acme Corp",
            "Software Engineer",
            jobDescription,
            resumeText,
            "behavioral",
            "Tests communication.");

        Assert.Multiple(() =>
        {
            Assert.That(prompt, Does.Contain("Evaluate this interview answer for the role and candidate below."));
            Assert.That(prompt, Does.Contain("Company: Acme Corp"));
            Assert.That(prompt, Does.Contain("Job title: Software Engineer"));
            Assert.That(prompt, Does.Contain("Job description:"));
            Assert.That(prompt, Does.Contain("[truncated]"));
            Assert.That(prompt, Does.Contain("Candidate resume:"));
            Assert.That(prompt, Does.Contain("Question type: behavioral"));
            Assert.That(prompt, Does.Contain("Why this question was asked: Tests communication."));
            Assert.That(prompt, Does.Contain("Question: Tell me about a project."));
            Assert.That(prompt, Does.Contain("Answer: I built one."));
        });
    }

    [Test]
    public void BuildPrompt_WithMissingOptionalInputs_UsesUnspecifiedLabels_AndOmitsSections()
    {
        var prompt = InvokeStatic<string>(
            typeof(InterviewAnswerFeedbackService),
            "BuildPrompt",
            "Question?",
            "Answer.",
            " ",
            null,
            null,
            null,
            null,
            null);

        Assert.Multiple(() =>
        {
            Assert.That(prompt, Does.Not.Contain("Company:"));
            Assert.That(prompt, Does.Not.Contain("Job title:"));
            Assert.That(prompt, Does.Not.Contain("Job description:"));
            Assert.That(prompt, Does.Not.Contain("Candidate resume:"));
            Assert.That(prompt, Does.Not.Contain("Question type:"));
            Assert.That(prompt, Does.Not.Contain("Why this question was asked:"));
            Assert.That(prompt, Does.Contain("Question: Question?"));
            Assert.That(prompt, Does.Contain("Answer: Answer."));
        });
    }

    [Test]
    public void BuildPrompt_WithOnlyJobTitle_UsesUnspecifiedCompany()
    {
        var prompt = InvokeStatic<string>(
            typeof(InterviewAnswerFeedbackService),
            "BuildPrompt",
            "Question?",
            "Answer.",
            null,
            "Software Engineer",
            null,
            null,
            null,
            null);

        Assert.Multiple(() =>
        {
            Assert.That(prompt, Does.Contain("Company: (unspecified)"));
            Assert.That(prompt, Does.Contain("Job title: Software Engineer"));
        });
    }

    [Test]
    public void BuildPrompt_WithOnlyCompany_UsesUnspecifiedJobTitle()
    {
        var prompt = InvokeStatic<string>(
            typeof(InterviewAnswerFeedbackService),
            "BuildPrompt",
            "Question?",
            "Answer.",
            "Acme Corp",
            " ",
            null,
            null,
            null,
            null);

        Assert.Multiple(() =>
        {
            Assert.That(prompt, Does.Contain("Company: Acme Corp"));
            Assert.That(prompt, Does.Contain("Job title: (unspecified)"));
        });
    }

    [Test]
    public void Truncate_ReturnsOriginal_WhenWithinLimit()
    {
        var result = InvokeStatic<string>(typeof(InterviewAnswerFeedbackService), "Truncate", "hello", 5);

        Assert.That(result, Is.EqualTo("hello"));
    }

    [Test]
    public void Truncate_AppendsSuffix_WhenOverLimit()
    {
        var result = InvokeStatic<string>(typeof(InterviewAnswerFeedbackService), "Truncate", "abcdef", 3);

        Assert.That(result, Is.EqualTo("abc [truncated]"));
    }

    [Test]
    public void ParseAiResponse_ParsesJson_CaseInsensitively()
    {
        var result = InvokeStatic<(string OverallBand, List<string> Strengths, List<string> Improvements, string ModelPhrasing)>(
            typeof(InterviewAnswerFeedbackService),
            "ParseAiResponse",
            "{\"overallband\":\"Excellent\",\"strengths\":[\"Specific result\"],\"improvements\":[\"Trim intro\"],\"modelphrasing\":\"I improved retention by 20%.\"}");

        Assert.Multiple(() =>
        {
            Assert.That(result.OverallBand, Is.EqualTo("Excellent"));
            Assert.That(result.Strengths, Is.EqualTo(new[] { "Specific result" }));
            Assert.That(result.Improvements, Is.EqualTo(new[] { "Trim intro" }));
            Assert.That(result.ModelPhrasing, Is.EqualTo("I improved retention by 20%."));
        });
    }

    [Test]
    public void ParseAiResponse_WhenFieldsAreNull_ReturnsEmptyFallbacks()
    {
        var result = InvokeStatic<(string OverallBand, List<string> Strengths, List<string> Improvements, string ModelPhrasing)>(
            typeof(InterviewAnswerFeedbackService),
            "ParseAiResponse",
            "{\"overallBand\":null,\"strengths\":null,\"improvements\":null,\"modelPhrasing\":null}");

        Assert.Multiple(() =>
        {
            Assert.That(result.OverallBand, Is.EqualTo(string.Empty));
            Assert.That(result.Strengths, Is.Empty);
            Assert.That(result.Improvements, Is.Empty);
            Assert.That(result.ModelPhrasing, Is.EqualTo(string.Empty));
        });
    }

    [Test]
    public void ParseAiResponse_WithEmptyObject_ReturnsEmptyFallbacks()
    {
        var result = InvokeStatic<(string OverallBand, List<string> Strengths, List<string> Improvements, string ModelPhrasing)>(
            typeof(InterviewAnswerFeedbackService),
            "ParseAiResponse",
            "{}");

        Assert.Multiple(() =>
        {
            Assert.That(result.OverallBand, Is.EqualTo(string.Empty));
            Assert.That(result.Strengths, Is.Empty);
            Assert.That(result.Improvements, Is.Empty);
            Assert.That(result.ModelPhrasing, Is.EqualTo(string.Empty));
        });
    }

    [Test]
    public void CallOpenAiAsync_BaseImplementation_WithCanceledToken_Throws()
    {
        var service = new BaseCallingFeedbackService(StubConfig("sk-test"));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.That(async () => await service.InvokeBaseCallOpenAiAsync(
            question: "Question?",
            answer: "Answer.",
            companyName: "Acme",
            jobTitle: "Engineer",
            jobDescription: "Build APIs.",
            resumeText: "Resume text.",
            questionType: "behavioral",
            questionReason: "Tests structure.",
            cancellation.Token), Throws.Exception);
    }

    private sealed class FakeAnswerFeedbackService : InterviewAnswerFeedbackService
    {
        public FakeAnswerFeedbackService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public string CapturedQuestion { get; private set; } = string.Empty;
        public string CapturedAnswer { get; private set; } = string.Empty;

        protected override Task<(string OverallBand, List<string> Strengths, List<string> Improvements, string ModelPhrasing)> CallOpenAiAsync(
            string question,
            string answer,
            string? companyName,
            string? jobTitle,
            string? jobDescription,
            string? resumeText,
            string? questionType,
            string? questionReason,
            CancellationToken cancellationToken)
        {
            CapturedQuestion = question;
            CapturedAnswer = answer;
            return Task.FromResult((
                "Strong",
                new List<string> { "Clear structure" },
                new List<string> { "Add metrics", "Tighten the story" },
                "Specifically, I shipped X in Y weeks."));
        }
    }

    private sealed class CapturingFeedbackService : InterviewAnswerFeedbackService
    {
        public CapturingFeedbackService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public string? CapturedCompanyName { get; private set; }
        public string? CapturedJobTitle { get; private set; }
        public string? CapturedJobDescription { get; private set; }
        public string? CapturedResumeText { get; private set; }
        public string? CapturedQuestionType { get; private set; }
        public string? CapturedQuestionReason { get; private set; }

        protected override Task<(string OverallBand, List<string> Strengths, List<string> Improvements, string ModelPhrasing)> CallOpenAiAsync(
            string question,
            string answer,
            string? companyName,
            string? jobTitle,
            string? jobDescription,
            string? resumeText,
            string? questionType,
            string? questionReason,
            CancellationToken cancellationToken)
        {
            CapturedCompanyName = companyName;
            CapturedJobTitle = jobTitle;
            CapturedJobDescription = jobDescription;
            CapturedResumeText = resumeText;
            CapturedQuestionType = questionType;
            CapturedQuestionReason = questionReason;
            return Task.FromResult((
                "OK",
                new List<string> { "Good effort" },
                new List<string> { "Be more specific" },
                "For example, I delivered X by doing Y."));
        }
    }

    private sealed class BaseCallingFeedbackService : InterviewAnswerFeedbackService
    {
        public BaseCallingFeedbackService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public Task<(string OverallBand, List<string> Strengths, List<string> Improvements, string ModelPhrasing)> InvokeBaseCallOpenAiAsync(
            string question,
            string answer,
            string? companyName,
            string? jobTitle,
            string? jobDescription,
            string? resumeText,
            string? questionType,
            string? questionReason,
            CancellationToken cancellationToken)
            => base.CallOpenAiAsync(
                question,
                answer,
                companyName,
                jobTitle,
                jobDescription,
                resumeText,
                questionType,
                questionReason,
                cancellationToken);
    }

    private static T InvokeStatic<T>(Type type, string methodName, params object?[] args)
    {
        var method = type.GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(method, Is.Not.Null, $"Expected private static method {methodName}.");
        return (T)method!.Invoke(null, args)!;
    }

    private static T GetStaticField<T>(Type type, string fieldName)
    {
        var field = type.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(field, Is.Not.Null, $"Expected private static field {fieldName}.");
        return (T)field!.GetValue(null)!;
    }

    private static T GetPrivateField<T>(object instance, string fieldName)
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(field, Is.Not.Null, $"Expected private field {fieldName}.");
        return (T)field!.GetValue(instance)!;
    }
}
