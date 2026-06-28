using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class InterviewRequestServiceTests
{
    private static readonly DateTime CreatedAt = new(2026, 5, 1, 12, 30, 0, DateTimeKind.Utc);

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    [Test]
    public void Constructor_WithValidConfiguration_DoesNotThrow()
    {
        Assert.DoesNotThrow(() => new InterviewRequestService(StubConfig()));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => new InterviewRequestService(config));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedInterviewRequestService(StubConfig());

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public void GetLastInsertedId_WithMySqlCommand_ReturnsCommandValue()
    {
        var service = new ExposedInterviewRequestService(StubConfig());

        var id = service.GetLastInsertedIdForTest(new MySqlCommand());

        Assert.That(id, Is.EqualTo(0));
    }

    [Test]
    public async Task EnsureSchemaAsync_CreatesInterviewRequestsTable()
    {
        var connection = new FakeDbConnection();
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 0);

        await service.EnsureSchemaAsync();

        Assert.That(connection.Commands, Has.Count.EqualTo(1));
        Assert.That(connection.Commands[0].CommandText, Does.Contain("CREATE TABLE IF NOT EXISTS interview_requests"));
    }

    [Test]
    public void CreateAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        var service = new InterviewRequestService(StubConfig());

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.CreateAsync(null!));
    }

    [Test]
    public async Task CreateAsync_TrimsInputsAndReturnsInsertedId()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 321);
        var request = Request(
            companyName: " Contoso ",
            jobTitle: " Developer ",
            jobDescription: " Build APIs ",
            jobListingUrl: " https://example.com/job ");

        var id = await service.CreateAsync(request);

        Assert.That(id, Is.EqualTo(321));
        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].CommandText, Does.Contain("INSERT INTO interview_requests"));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(9));
            Assert.That(connection.Commands[0].Parameters["@company_name"], Is.EqualTo("Contoso"));
            Assert.That(connection.Commands[0].Parameters["@job_title"], Is.EqualTo("Developer"));
            Assert.That(connection.Commands[0].Parameters["@job_description"], Is.EqualTo("Build APIs"));
            Assert.That(connection.Commands[0].Parameters["@job_listing_url"], Is.EqualTo("https://example.com/job"));
            Assert.That(connection.Commands[0].Parameters["@resume_filename"], Is.EqualTo("resume.txt"));
            Assert.That(connection.Commands[0].Parameters["@resume_content_type"], Is.EqualTo("text/plain"));
            Assert.That(connection.Commands[0].Parameters["@resume_data"], Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_filename"], Is.EqualTo("cover.txt"));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_content_type"], Is.EqualTo("text/plain"));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_data"], Is.EqualTo(new byte[] { 4, 5 }));
            Assert.That(connection.Commands[0].Parameters["@created_at"], Is.EqualTo(CreatedAt));
        });
    }

    [Test]
    public async Task CreateAsync_WithOptionalFieldsMissing_StoresDbNull()
    {
        var connection = new FakeDbConnection();
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 12);
        var request = Request(jobListingUrl: " ", includeCoverLetter: false);

        await service.CreateAsync(request);

        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].Parameters["@job_listing_url"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_filename"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_content_type"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_data"], Is.EqualTo(DBNull.Value));
        });
    }

    [Test]
    public async Task GetCountForCustomerAsync_ReturnsScalarCount()
    {
        var connection = new FakeDbConnection();
        connection.ScalarResults.Enqueue(5L);
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 0);

        var count = await service.GetCountForCustomerAsync(9);

        Assert.Multiple(() =>
        {
            Assert.That(count, Is.EqualTo(5));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("COUNT(*)"));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(9));
        });
    }

    [TestCase(0)]
    [TestCase(-1)]
    public async Task GetRecentForCustomerAsync_WithNonPositiveLimit_ReturnsEmptyWithoutQuery(int limit)
    {
        var connection = new FakeDbConnection();
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 0);

        var result = await service.GetRecentForCustomerAsync(9, limit);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Empty);
            Assert.That(connection.Commands, Is.Empty);
        });
    }

    [Test]
    public async Task GetRecentForCustomerAsync_MapsRowsNewestFirst()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([
            RequestRow(2, jobListingUrl: null, coverLetterFilename: null, coverLetterContentType: null),
            RequestRow(1, jobListingUrl: "https://example.com/old", coverLetterFilename: "cover.txt", coverLetterContentType: "text/plain")
        ]);
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 0);

        var result = await service.GetRecentForCustomerAsync(9, 2);

        Assert.That(result, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(result[0].Id, Is.EqualTo(2));
            Assert.That(result[0].JobListingUrl, Is.Null);
            Assert.That(result[0].CoverLetterFilename, Is.Null);
            Assert.That(result[0].CoverLetterContentType, Is.Null);
            Assert.That(result[1].JobListingUrl, Is.EqualTo("https://example.com/old"));
            Assert.That(result[1].CoverLetterFilename, Is.EqualTo("cover.txt"));
            Assert.That(result[1].CoverLetterContentType, Is.EqualTo("text/plain"));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(9));
            Assert.That(connection.Commands[0].Parameters["@limit"], Is.EqualTo(2));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("ORDER BY created_at DESC"));
        });
    }

    [Test]
    public async Task GetByIdAsync_WhenNoRow_ReturnsNull()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([]);
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 0);

        var result = await service.GetByIdAsync(15, 9);

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Null);
            Assert.That(connection.Commands[0].Parameters["@id"], Is.EqualTo(15));
            Assert.That(connection.Commands[0].Parameters["@customer_id"], Is.EqualTo(9));
        });
    }

    [Test]
    public async Task GetByIdAsync_MapsSingleRow()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([RequestRow(15, "https://example.com/job", "cover.txt", "text/plain")]);
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 0);

        var result = await service.GetByIdAsync(15, 9);

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.Id, Is.EqualTo(15));
            Assert.That(result.CustomerId, Is.EqualTo(9));
            Assert.That(result.CompanyName, Is.EqualTo("Contoso"));
            Assert.That(result.JobTitle, Is.EqualTo("Software Engineer"));
            Assert.That(result.JobDescription, Is.EqualTo("Build APIs"));
            Assert.That(result.JobListingUrl, Is.EqualTo("https://example.com/job"));
            Assert.That(result.ResumeFilename, Is.EqualTo("resume.txt"));
            Assert.That(result.ResumeContentType, Is.EqualTo("text/plain"));
            Assert.That(result.CoverLetterFilename, Is.EqualTo("cover.txt"));
            Assert.That(result.CoverLetterContentType, Is.EqualTo("text/plain"));
            Assert.That(result.CreatedAt, Is.EqualTo(CreatedAt));
        });
    }

    [Test]
    public async Task GetByIdAsync_MapsNullOptionalFields()
    {
        var connection = new FakeDbConnection();
        connection.ReaderResults.Enqueue([RequestRow(16, null, null, null)]);
        var service = new TestInterviewRequestService(StubConfig(), connection, insertedId: 0);

        var result = await service.GetByIdAsync(16, 9);

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.JobListingUrl, Is.Null);
            Assert.That(result.CoverLetterFilename, Is.Null);
            Assert.That(result.CoverLetterContentType, Is.Null);
        });
    }

    private static InterviewRequest Request(
        string companyName = "Contoso",
        string jobTitle = "Developer",
        string jobDescription = "Build APIs",
        string? jobListingUrl = "https://example.com/job",
        bool includeCoverLetter = true) => new()
    {
        CustomerId = 9,
        CompanyName = companyName,
        JobTitle = jobTitle,
        JobDescription = jobDescription,
        JobListingUrl = jobListingUrl,
        ResumeFilename = "resume.txt",
        ResumeContentType = "text/plain",
        ResumeData = [1, 2, 3],
        CoverLetterFilename = includeCoverLetter ? "cover.txt" : null,
        CoverLetterContentType = includeCoverLetter ? "text/plain" : null,
        CoverLetterData = includeCoverLetter ? [4, 5] : null,
        CreatedAt = CreatedAt
    };

    private static Dictionary<string, object?> RequestRow(
        int id,
        string? jobListingUrl,
        string? coverLetterFilename,
        string? coverLetterContentType) => new()
    {
        ["interview_request_id"] = id,
        ["customer_id"] = 9,
        ["company_name"] = "Contoso",
        ["job_title"] = "Software Engineer",
        ["job_description"] = "Build APIs",
        ["job_listing_url"] = jobListingUrl,
        ["resume_filename"] = "resume.txt",
        ["resume_content_type"] = "text/plain",
        ["cover_letter_filename"] = coverLetterFilename,
        ["cover_letter_content_type"] = coverLetterContentType,
        ["created_at"] = CreatedAt
    };

    private class TestInterviewRequestService : InterviewRequestService
    {
        private readonly DbConnection _connection;
        private readonly long _insertedId;

        public TestInterviewRequestService(IConfiguration configuration, DbConnection connection, long insertedId)
            : base(configuration)
        {
            _connection = connection;
            _insertedId = insertedId;
        }

        protected override DbConnection CreateConnection() => _connection;
        protected override long GetLastInsertedId(DbCommand command) => _insertedId;
    }

    private sealed class ExposedInterviewRequestService : InterviewRequestService
    {
        public ExposedInterviewRequestService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
        public long GetLastInsertedIdForTest(DbCommand command) => base.GetLastInsertedId(command);
    }
}
