using System.Data.Common;
using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MockUp.Tests.Support;
using Moq;
using MySqlConnector;

namespace MockUp.Tests;

[TestFixture]
public class InterviewSubmissionServiceTests
{
    private static readonly DateTime CreatedAt = new(2026, 5, 3, 10, 0, 0, DateTimeKind.Utc);

    private static IConfiguration StubConfig() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Server=localhost;Database=test;"
        })
        .Build();

    [Test]
    public void Constructor_WithValidConfiguration_DoesNotThrow()
    {
        var usage = new Mock<CustomerServiceUsageService>(
            StubConfig(),
            new Mock<ServiceOrProductRepository>(StubConfig()).Object,
            new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
            new Mock<TransactionDirectoryService>(StubConfig()).Object);

        Assert.DoesNotThrow(() => new InterviewSubmissionService(StubConfig(), usage.Object));
    }

    [Test]
    public void Constructor_WithMissingConnectionString_ThrowsInvalidOperationException()
    {
        var usage = new Mock<CustomerServiceUsageService>(
            StubConfig(),
            new Mock<ServiceOrProductRepository>(StubConfig()).Object,
            new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
            new Mock<TransactionDirectoryService>(StubConfig()).Object);

        Assert.Throws<InvalidOperationException>(() =>
            new InterviewSubmissionService(new ConfigurationBuilder().Build(), usage.Object));
    }

    [Test]
    public void CreateConnection_ReturnsMySqlConnection()
    {
        var service = new ExposedInterviewSubmissionService(StubConfig(), CreateUsageMock([]).Object);

        using var connection = service.CreateConnectionForTest();

        Assert.That(connection, Is.TypeOf<MySqlConnection>());
    }

    [Test]
    public void GetLastInsertedId_WithMySqlCommand_ReturnsCommandValue()
    {
        var service = new ExposedInterviewSubmissionService(StubConfig(), CreateUsageMock([]).Object);

        var id = service.GetLastInsertedIdForTest(new MySqlCommand());

        Assert.That(id, Is.EqualTo(0));
    }

    [Test]
    public void SubmitAsync_WithNullRequest_ThrowsArgumentNullException()
    {
        var service = new InterviewSubmissionService(StubConfig(), CreateUsageMock([]).Object);

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.SubmitAsync(null!, [1]));
    }

    [Test]
    public void SubmitAsync_WithNoSelectedServices_ThrowsBeforeUsageLookup()
    {
        var usage = CreateUsageMock([]);
        var service = new InterviewSubmissionService(StubConfig(), usage.Object);

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await service.SubmitAsync(Request(), []));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Message, Does.Contain("Select at least one service"));
            usage.Verify(u => u.GetInterviewServiceOptionsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        });
    }

    [Test]
    public void SubmitAsync_WithUnavailableSelection_ThrowsBeforeOpeningConnection()
    {
        var connection = new FakeDbConnection();
        var usage = CreateUsageMock([
            Option(1, canRequestNow: true),
            Option(2, canRequestNow: false)
        ]);
        var service = new TestInterviewSubmissionService(StubConfig(), usage.Object, connection, insertedId: 55);

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await service.SubmitAsync(Request(), [1, 2]));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Message, Does.Contain("no longer available"));
            Assert.That(connection.Commands, Is.Empty);
        });
    }

    [Test]
    public void SubmitAsync_WithUnknownSelection_ThrowsBeforeOpeningConnection()
    {
        var connection = new FakeDbConnection();
        var usage = CreateUsageMock([Option(1)]);
        var service = new TestInterviewSubmissionService(StubConfig(), usage.Object, connection, insertedId: 55);

        var ex = Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await service.SubmitAsync(Request(), [1, 99]));

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Message, Does.Contain("no longer available"));
            Assert.That(connection.Commands, Is.Empty);
        });
    }

    [Test]
    public async Task SubmitAsync_DeduplicatesAndSortsSelectedServices_InsertsRequestAndTransactions()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        var usage = CreateUsageMock([
            Option(1, value: 2.50m),
            Option(3, value: 4.75m)
        ], tierName: "Premium");
        var service = new TestInterviewSubmissionService(StubConfig(), usage.Object, connection, insertedId: 55);

        var result = await service.SubmitAsync(Request(companyName: " Contoso ", jobTitle: " Engineer "), [3, 1, 3]);

        Assert.Multiple(() =>
        {
            Assert.That(result.InterviewRequestId, Is.EqualTo(55));
            Assert.That(result.SelectedServiceIds, Is.EqualTo(new[] { 1, 3 }));
            Assert.That(connection.Transaction, Is.Not.Null);
            Assert.That(connection.Transaction!.Committed, Is.True);
            Assert.That(connection.Commands, Has.Count.EqualTo(3));
            Assert.That(connection.Commands[0].CommandText, Does.Contain("INSERT INTO interview_requests"));
            Assert.That(connection.Commands[0].Parameters["@company_name"], Is.EqualTo("Contoso"));
            Assert.That(connection.Commands[0].Parameters["@job_title"], Is.EqualTo("Engineer"));
            Assert.That(connection.Commands[0].Parameters["@job_listing_url"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[1].CommandText, Does.Contain("INSERT INTO transactions"));
            Assert.That(connection.Commands[1].Parameters["@service_id"], Is.EqualTo(1));
            Assert.That(connection.Commands[1].Parameters["@interview_request_id"], Is.EqualTo(55));
            Assert.That(connection.Commands[1].Parameters["@value_at_time"], Is.EqualTo(2.50m));
            Assert.That(connection.Commands[1].Parameters["@tier_at_time"], Is.EqualTo("Premium"));
            Assert.That(connection.Commands[2].Parameters["@service_id"], Is.EqualTo(3));
            Assert.That(connection.Commands[2].Parameters["@value_at_time"], Is.EqualTo(4.75m));
        });
    }

    [Test]
    public async Task SubmitAsync_WithCoverLetterAndUrl_WritesOptionalValues()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        var usage = CreateUsageMock([Option(3)]);
        var service = new TestInterviewSubmissionService(StubConfig(), usage.Object, connection, insertedId: 55);
        var request = Request(
            jobListingUrl: " https://example.com/job ",
            includeCoverLetter: true);
        request.CoverLetterFilename = " cover.txt ";
        request.CoverLetterContentType = " text/plain ";

        await service.SubmitAsync(request, [3]);

        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].Parameters["@job_listing_url"], Is.EqualTo("https://example.com/job"));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_filename"], Is.EqualTo("cover.txt"));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_content_type"], Is.EqualTo("text/plain"));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_data"], Is.EqualTo(new byte[] { 4, 5 }));
        });
    }

    [Test]
    public async Task SubmitAsync_WithNoCoverLetter_WritesDbNullForOptionalCoverLetterFields()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        var usage = CreateUsageMock([Option(3)]);
        var service = new TestInterviewSubmissionService(StubConfig(), usage.Object, connection, insertedId: 55);

        await service.SubmitAsync(Request(includeCoverLetter: false), [3]);

        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].Parameters["@cover_letter_filename"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_content_type"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_data"], Is.EqualTo(DBNull.Value));
        });
    }

    [Test]
    public async Task SubmitAsync_WithWhitespaceCoverLetterMetadata_WritesDbNullButPreservesData()
    {
        var connection = new FakeDbConnection();
        connection.NonQueryResults.Enqueue(1);
        connection.NonQueryResults.Enqueue(1);
        var usage = CreateUsageMock([Option(3)]);
        var service = new TestInterviewSubmissionService(StubConfig(), usage.Object, connection, insertedId: 55);
        var request = Request(includeCoverLetter: true);
        request.CoverLetterFilename = "   ";
        request.CoverLetterContentType = "";

        await service.SubmitAsync(request, [3]);

        Assert.Multiple(() =>
        {
            Assert.That(connection.Commands[0].Parameters["@cover_letter_filename"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_content_type"], Is.EqualTo(DBNull.Value));
            Assert.That(connection.Commands[0].Parameters["@cover_letter_data"], Is.EqualTo(new byte[] { 4, 5 }));
        });
    }

    private static Mock<CustomerServiceUsageService> CreateUsageMock(
        IReadOnlyList<ServiceAvailability> options,
        string tierName = "Limited")
    {
        var mock = new Mock<CustomerServiceUsageService>(
            StubConfig(),
            new Mock<ServiceOrProductRepository>(StubConfig()).Object,
            new Mock<MySqlSubscriptionTierService>(StubConfig()).Object,
            new Mock<TransactionDirectoryService>(StubConfig()).Object);

        mock.Setup(u => u.GetInterviewServiceOptionsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((options, tierName));

        return mock;
    }

    private static ServiceAvailability Option(int serviceId, bool canRequestNow = true, decimal value = 1.25m) => new()
    {
        ServiceId = serviceId,
        Name = $"Service {serviceId}",
        Value = value,
        CanRequestNow = canRequestNow
    };

    private static InterviewRequest Request(
        string companyName = "Contoso",
        string jobTitle = "Engineer",
        string? jobListingUrl = " ",
        bool includeCoverLetter = false) => new()
    {
        CustomerId = 9,
        CompanyName = companyName,
        JobTitle = jobTitle,
        JobDescription = "Build APIs",
        JobListingUrl = jobListingUrl,
        ResumeFilename = "resume.txt",
        ResumeContentType = "text/plain",
        ResumeData = [1, 2, 3],
        CoverLetterFilename = includeCoverLetter ? "cover.txt" : null,
        CoverLetterContentType = includeCoverLetter ? "text/plain" : null,
        CoverLetterData = includeCoverLetter ? [4, 5] : null,
        CreatedAt = CreatedAt
    };

    private class TestInterviewSubmissionService : InterviewSubmissionService
    {
        private readonly DbConnection _connection;
        private readonly long _insertedId;

        public TestInterviewSubmissionService(
            IConfiguration configuration,
            CustomerServiceUsageService usage,
            DbConnection connection,
            long insertedId)
            : base(configuration, usage)
        {
            _connection = connection;
            _insertedId = insertedId;
        }

        protected override DbConnection CreateConnection() => _connection;
        protected override long GetLastInsertedId(DbCommand command) => _insertedId;
    }

    private sealed class ExposedInterviewSubmissionService : InterviewSubmissionService
    {
        public ExposedInterviewSubmissionService(IConfiguration configuration, CustomerServiceUsageService usage)
            : base(configuration, usage)
        {
        }

        public DbConnection CreateConnectionForTest() => base.CreateConnection();
        public long GetLastInsertedIdForTest(DbCommand command) => base.GetLastInsertedId(command);
    }
}
