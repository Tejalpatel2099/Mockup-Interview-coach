using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MongoDB.Driver;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class MongoInterviewPrepResultServiceTests
{
    private static IConfiguration ConfigWithMongo(
        string connectionKey = "MongoDb:ConnectionString",
        string databaseKey = "MongoDb:DatabaseName",
        string collectionKey = "MongoDb:InterviewPrepResultsCollection",
        string? databaseName = "mockup_tests") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            [connectionKey] = "mongodb://localhost:27017",
            [databaseKey] = databaseName,
            [collectionKey] = "interview_prep_results_tests"
        })
        .Build();

    [Test]
    public void Constructor_WithoutConnectionString_DisablesStore()
    {
        var service = new MongoInterviewPrepResultService(new ConfigurationBuilder().Build());

        Assert.That(service.IsConfigured, Is.False);
    }

    [Test]
    public void Constructor_WithMongoDbConnectionString_EnablesStore()
    {
        var service = new MongoInterviewPrepResultService(ConfigWithMongo());

        Assert.That(service.IsConfigured, Is.True);
    }

    [Test]
    public void Constructor_WithUppercaseMongoDbKeys_EnablesStore()
    {
        var service = new MongoInterviewPrepResultService(ConfigWithMongo(
            "MongoDB:ConnectionString",
            "MongoDB:DatabaseName",
            "MongoDB:InterviewPrepResultsCollection"));

        Assert.That(service.IsConfigured, Is.True);
    }

    [Test]
    public void Constructor_WithMongoDbUriEnvironmentVariable_EnablesStore()
    {
        var original = Environment.GetEnvironmentVariable("MONGODB_URI");
        try
        {
            Environment.SetEnvironmentVariable("MONGODB_URI", "mongodb://localhost:27017");

            var service = new MongoInterviewPrepResultService(new ConfigurationBuilder().Build());

            Assert.That(service.IsConfigured, Is.True);
        }
        finally
        {
            Environment.SetEnvironmentVariable("MONGODB_URI", original);
        }
    }

    [Test]
    public void Constructor_WithBlankDatabaseName_UsesDefaultDatabaseAndEnablesStore()
    {
        var service = new MongoInterviewPrepResultService(ConfigWithMongo(databaseName: ""));

        Assert.That(service.IsConfigured, Is.True);
    }

    [Test]
    public void SaveAsync_WithNullResult_ThrowsArgumentNullException()
    {
        var service = new MongoInterviewPrepResultService(new ConfigurationBuilder().Build());

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.SaveAsync(null!));
    }

    [Test]
    public async Task SaveAsync_WhenUnconfigured_DoesNotReplaceDocument()
    {
        var service = new InMemoryMongoInterviewPrepResultService(new ConfigurationBuilder().Build());

        await service.SaveAsync(Result("Ignored brief"));

        Assert.That(service.ReplaceCount, Is.Zero);
    }

    [Test]
    public async Task GetByRequestIdAsync_WhenUnconfigured_ReturnsNull()
    {
        var service = new MongoInterviewPrepResultService(new ConfigurationBuilder().Build());

        var result = await service.GetByRequestIdAsync(42);

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task GetByRequestIdAsync_WhenConfiguredButNoDocument_ReturnsNull()
    {
        var service = new InMemoryMongoInterviewPrepResultService(ConfigWithMongo());

        var result = await service.GetByRequestIdAsync(404);

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task SaveAndGetByRequestId_WithConfiguredStore_ReplacesAndRetrievesDocument()
    {
        var service = new InMemoryMongoInterviewPrepResultService(ConfigWithMongo());
        var first = Result("Initial brief");
        var replacement = Result("Updated brief");

        await service.SaveAsync(first);
        await service.SaveAsync(replacement);
        var result = await service.GetByRequestIdAsync(first.InterviewRequestId);

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(service.ReplaceCount, Is.EqualTo(2));
            Assert.That(result!.InterviewRequestId, Is.EqualTo(first.InterviewRequestId));
            Assert.That(result.CompanyBrief, Is.EqualTo("Updated brief"));
            Assert.That(result.SelectedServiceIds, Is.EqualTo(new[]
            {
                InterviewPrepServiceIds.CompanyBrief,
                InterviewPrepServiceIds.PracticeQuestions
            }));
            Assert.That(result.JobAnalysis, Is.EqualTo(new[] { "Backend APIs", "Cloud deployment" }));
            Assert.That(result.TailoredQuestions, Has.Count.EqualTo(1));
            Assert.That(result.ResumeAlignment, Is.EqualTo(new[] { "C# experience" }));
            Assert.That(result.FitAssessment, Is.Not.Null);
            Assert.That(result.FitAssessment!.Strengths, Is.EqualTo(new[] { "Backend work" }));
            Assert.That(result.FitAssessment.Gaps, Is.EqualTo(new[] { "Cloud depth" }));
            Assert.That(result.InterviewerQuestions, Is.EqualTo(new[] { "How is success measured?" }));
            Assert.That(result.ElevatorPitch, Is.EqualTo("I build reliable software."));
            Assert.That(result.GeneratedAt, Is.EqualTo(replacement.GeneratedAt));
        });
    }

    [Test]
    public async Task GetByRequestIdAsync_WithNullDocumentFields_ReturnsDefaultCollectionsAndStrings()
    {
        var service = new InMemoryMongoInterviewPrepResultService(ConfigWithMongo());
        service.SeedNullFieldDocument(51);

        var result = await service.GetByRequestIdAsync(51);

        Assert.That(result, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(result!.InterviewRequestId, Is.EqualTo(51));
            Assert.That(result.SelectedServiceIds, Is.Empty);
            Assert.That(result.CompanyBrief, Is.Empty);
            Assert.That(result.JobAnalysis, Is.Empty);
            Assert.That(result.TailoredQuestions, Is.Empty);
            Assert.That(result.ResumeAlignment, Is.Empty);
            Assert.That(result.FitAssessment, Is.Null);
            Assert.That(result.InterviewerQuestions, Is.Empty);
            Assert.That(result.ElevatorPitch, Is.Empty);
        });
    }

    [Test]
    public async Task SaveAsync_WithMongoCollection_UpsertsDocumentByInterviewRequestId()
    {
        var collectionMock = new Mock<IMongoCollection<MongoInterviewPrepResultService.PrepResultDocument>>();
        collectionMock
            .Setup(collection => collection.ReplaceOneAsync(
                It.IsAny<FilterDefinition<MongoInterviewPrepResultService.PrepResultDocument>>(),
                It.IsAny<MongoInterviewPrepResultService.PrepResultDocument>(),
                It.IsAny<ReplaceOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((ReplaceOneResult)null!);
        var service = new TestableMongoInterviewPrepResultService(collectionMock.Object);

        await service.SaveAsync(Result("Saved brief"));

        collectionMock.Verify(collection => collection.ReplaceOneAsync(
            It.IsAny<FilterDefinition<MongoInterviewPrepResultService.PrepResultDocument>>(),
            It.Is<MongoInterviewPrepResultService.PrepResultDocument>(document =>
                document.InterviewRequestId == 42 &&
                document.CompanyBrief == "Saved brief" &&
                document.SelectedServiceIds.SequenceEqual(new[]
                {
                    InterviewPrepServiceIds.CompanyBrief,
                    InterviewPrepServiceIds.PracticeQuestions
                })),
            It.Is<ReplaceOptions>(options => options.IsUpsert),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetByRequestIdAsync_WithMongoCollection_LoadsFirstDocumentFromCursor()
    {
        var document = TestableMongoInterviewPrepResultService.CreateDocument(Result("Loaded brief"));
        var cursor = new FakeAsyncCursor<MongoInterviewPrepResultService.PrepResultDocument>([document]);
        var collectionMock = new Mock<IMongoCollection<MongoInterviewPrepResultService.PrepResultDocument>>();
        collectionMock
            .Setup(collection => collection.FindAsync(
                It.IsAny<FilterDefinition<MongoInterviewPrepResultService.PrepResultDocument>>(),
                It.IsAny<FindOptions<MongoInterviewPrepResultService.PrepResultDocument, MongoInterviewPrepResultService.PrepResultDocument>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(cursor);
        var service = new TestableMongoInterviewPrepResultService(collectionMock.Object);

        var result = await service.GetByRequestIdAsync(42);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.CompanyBrief, Is.EqualTo("Loaded brief"));
        collectionMock.Verify(collection => collection.FindAsync(
            It.IsAny<FilterDefinition<MongoInterviewPrepResultService.PrepResultDocument>>(),
            It.IsAny<FindOptions<MongoInterviewPrepResultService.PrepResultDocument, MongoInterviewPrepResultService.PrepResultDocument>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    private static InterviewPrepResult Result(string companyBrief) => new()
    {
        InterviewRequestId = 42,
        SelectedServiceIds =
        [
            InterviewPrepServiceIds.PracticeQuestions,
            InterviewPrepServiceIds.CompanyBrief,
            InterviewPrepServiceIds.CompanyBrief
        ],
        CompanyBrief = companyBrief,
        JobAnalysis = ["Backend APIs", "Cloud deployment"],
        TailoredQuestions =
        [
            new TailoredQuestion
            {
                Question = "Tell me about a project.",
                Type = "behavioral",
                Why = "It maps to the role."
            }
        ],
        ResumeAlignment = ["C# experience"],
        FitAssessment = new FitAssessment
        {
            Strengths = ["Backend work"],
            Gaps = ["Cloud depth"]
        },
        InterviewerQuestions = ["How is success measured?"],
        ElevatorPitch = "I build reliable software.",
        GeneratedAt = new DateTime(2026, 5, 20, 12, 0, 0, DateTimeKind.Utc)
    };

    private sealed class InMemoryMongoInterviewPrepResultService : MongoInterviewPrepResultService
    {
        private readonly Dictionary<int, PrepResultDocument> _documents = new();

        public InMemoryMongoInterviewPrepResultService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public int ReplaceCount { get; private set; }

        public void SeedNullFieldDocument(int requestId)
        {
            _documents[requestId] = new PrepResultDocument
            {
                InterviewRequestId = requestId,
                SelectedServiceIds = null!,
                CompanyBrief = null,
                JobAnalysis = null,
                TailoredQuestions = null,
                ResumeAlignment = null,
                FitAssessment = null,
                InterviewerQuestions = null,
                ElevatorPitch = null
            };
        }

        protected override Task ReplaceDocumentAsync(
            PrepResultDocument document,
            CancellationToken cancellationToken)
        {
            ReplaceCount++;
            _documents[document.InterviewRequestId] = document;
            return Task.CompletedTask;
        }

        protected override Task<PrepResultDocument?> FindDocumentAsync(
            int requestId,
            CancellationToken cancellationToken)
            => Task.FromResult(_documents.GetValueOrDefault(requestId));
    }

    private sealed class TestableMongoInterviewPrepResultService
        : MongoInterviewPrepResultService
    {
        public TestableMongoInterviewPrepResultService(IMongoCollection<PrepResultDocument> collection)
            : base(collection)
        {
        }

        public static PrepResultDocument CreateDocument(InterviewPrepResult result) => new()
        {
            InterviewRequestId = result.InterviewRequestId,
            SelectedServiceIds = result.SelectedServiceIds.Distinct().OrderBy(id => id).ToList(),
            CompanyBrief = result.CompanyBrief,
            JobAnalysis = result.JobAnalysis,
            TailoredQuestions = result.TailoredQuestions,
            ResumeAlignment = result.ResumeAlignment,
            FitAssessment = result.FitAssessment,
            InterviewerQuestions = result.InterviewerQuestions,
            ElevatorPitch = result.ElevatorPitch,
            GeneratedAt = result.GeneratedAt
        };
    }

    private sealed class FakeAsyncCursor<T> : IAsyncCursor<T>
    {
        private readonly IReadOnlyList<T> _items;
        private bool _hasMoved;

        public FakeAsyncCursor(IReadOnlyList<T> items)
        {
            _items = items;
        }

        public IEnumerable<T> Current { get; private set; } = Array.Empty<T>();

        public bool MoveNext(CancellationToken cancellationToken = default)
        {
            if (_hasMoved)
            {
                Current = Array.Empty<T>();
                return false;
            }

            _hasMoved = true;
            Current = _items;
            return true;
        }

        public Task<bool> MoveNextAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(MoveNext(cancellationToken));

        public void Dispose()
        {
        }
    }
}
