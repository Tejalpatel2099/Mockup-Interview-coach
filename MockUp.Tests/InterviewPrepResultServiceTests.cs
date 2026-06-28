using System.Data.Common;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class InterviewPrepResultServiceTests
{
    private static readonly DateTime GeneratedAt = new(2026, 5, 2, 9, 15, 0, DateTimeKind.Utc);

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    [Test]
    public void Constructor_WithValidConfiguration_DoesNotThrow()
    {
        Assert.DoesNotThrow(() => new InterviewPrepResultService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new InterviewPrepResultService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedInterviewPrepResultService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public async Task EnsureSchemaAsync_CreatesPrepResultsTable()
    {
        var connection = new FakeDbConnection();
        var service = new TestInterviewPrepResultService(StubConfig(), connection);

        await service.EnsureSchemaAsync();

        Assert.That(connection.Commands, Has.Count.EqualTo(1));
        Assert.That(connection.Commands[0].CommandText, Does.Contain("CREATE TABLE IF NOT EXISTS interview_prep_results"));
    }

    [Test]
    public void SaveAsync_WithNullResult_ThrowsArgumentNullException()
    {
        var service = new InterviewPrepResultService(StubConfig());

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.SaveAsync(null!));
    }

    [Test]
    public async Task SaveAsync_SerializesPayloadAndWritesParameters()
    {
        var connection = new FakeDbConnection();
        var service = new TestInterviewPrepResultService(StubConfig(), connection);

        await service.SaveAsync(Result());

        Assert.That(connection.Commands, Has.Count.EqualTo(1));
        var payload = (string)connection.Commands[0].Parameters["@payload"]!;
        using var json = JsonDocument.Parse(payload);
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].CommandText, Does.Contain("ON DUPLICATE KEY UPDATE"));
            Assert.That(connection.Commands[0].Parameters["@request_id"], Is.EqualTo(44));
            Assert.That(connection.Commands[0].Parameters["@generated_at"], Is.EqualTo(GeneratedAt));
            Assert.That(json.RootElement.GetProperty("companyBrief").GetString(), Is.EqualTo("Company brief"));
            Assert.That(json.RootElement.GetProperty("jobAnalysis")[0].GetString(), Is.EqualTo("analysis"));
            Assert.That(json.RootElement.GetProperty("tailoredQuestions")[0].GetProperty("question").GetString(), Is.EqualTo("Question?"));
            Assert.That(json.RootElement.GetProperty("resumeAlignment")[0].GetString(), Is.EqualTo("alignment"));
            Assert.That(json.RootElement.GetProperty("fitAssessment").GetProperty("strengths")[0].GetString(), Is.EqualTo("strength"));
            Assert.That(json.RootElement.GetProperty("interviewerQuestions")[0].GetString(), Is.EqualTo("Ask this?"));
            Assert.That(json.RootElement.GetProperty("elevatorPitch").GetString(), Is.EqualTo("Pitch"));
        });
    }

    [Test]
    public async Task GetByRequestIdAsync_WhenNoRow_ReturnsNull()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([]);
        var service = new TestInterviewPrepResultService(StubConfig(), connection);

        var result = await service.GetByRequestIdAsync(44);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Null);
            Assert.That(connection.Commands[0].Parameters["@request_id"], Is.EqualTo(44));
        });
    }

    [Test]
    public async Task GetByRequestIdAsync_MapsStoredPayload()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            new Dictionary<string, object?>
            {
                ["prep_result_id"] = 12,
                ["interview_request_id"] = 44,
                ["payload_json"] = """
                    {
                      "companyBrief": "Company brief",
                      "jobAnalysis": ["analysis"],
                      "tailoredQuestions": [{ "question": "Question?", "type": "technical", "why": "Because." }],
                      "resumeAlignment": ["alignment"],
                      "fitAssessment": { "strengths": ["strength"], "gaps": ["gap"] },
                      "interviewerQuestions": ["Ask this?"],
                      "elevatorPitch": "Pitch"
                    }
                    """,
                ["generated_at"] = GeneratedAt
            }
        ]);
        var service = new TestInterviewPrepResultService(StubConfig(), connection);

        var result = await service.GetByRequestIdAsync(44);

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.Id, Is.EqualTo(12));
            Assert.That(result.InterviewRequestId, Is.EqualTo(44));
            Assert.That(result.CompanyBrief, Is.EqualTo("Company brief"));
            Assert.That(result.JobAnalysis, Is.EqualTo(new[] { "analysis" }));
            Assert.That(result.TailoredQuestions[0].Question, Is.EqualTo("Question?"));
            Assert.That(result.TailoredQuestions[0].Type, Is.EqualTo("technical"));
            Assert.That(result.TailoredQuestions[0].Why, Is.EqualTo("Because."));
            Assert.That(result.ResumeAlignment, Is.EqualTo(new[] { "alignment" }));
            Assert.That(result.FitAssessment!.Strengths, Is.EqualTo(new[] { "strength" }));
            Assert.That(result.FitAssessment.Gaps, Is.EqualTo(new[] { "gap" }));
            Assert.That(result.InterviewerQuestions, Is.EqualTo(new[] { "Ask this?" }));
            Assert.That(result.ElevatorPitch, Is.EqualTo("Pitch"));
            Assert.That(result.GeneratedAt, Is.EqualTo(GeneratedAt));
        });
    }

    [Test]
    public async Task GetByRequestIdAsync_WithEmptyPayload_UsesDefaults()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            new Dictionary<string, object?>
            {
                ["prep_result_id"] = 12,
                ["interview_request_id"] = 44,
                ["payload_json"] = "{}",
                ["generated_at"] = GeneratedAt
            }
        ]);
        var service = new TestInterviewPrepResultService(StubConfig(), connection);

        var result = await service.GetByRequestIdAsync(44);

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

    private static InterviewPrepResult Result() => new()
    {
        InterviewRequestId = 44,
        CompanyBrief = "Company brief",
        JobAnalysis = ["analysis"],
        TailoredQuestions =
        [
            new TailoredQuestion
            {
                Question = "Question?",
                Type = "technical",
                Why = "Because."
            }
        ],
        ResumeAlignment = ["alignment"],
        FitAssessment = new FitAssessment
        {
            Strengths = ["strength"],
            Gaps = ["gap"]
        },
        InterviewerQuestions = ["Ask this?"],
        ElevatorPitch = "Pitch",
        GeneratedAt = GeneratedAt
    };

    private sealed class TestInterviewPrepResultService : InterviewPrepResultService
    {
        private readonly DbConnection _connection;

        public TestInterviewPrepResultService(IConfiguration configuration, DbConnection connection)
            : base(configuration)
        {
            _connection = connection;
        }

        protected override DbConnection CreateConnection() => _connection;
    }

    private sealed class ExposedInterviewPrepResultService : InterviewPrepResultService
    {
        public ExposedInterviewPrepResultService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
    }
}
