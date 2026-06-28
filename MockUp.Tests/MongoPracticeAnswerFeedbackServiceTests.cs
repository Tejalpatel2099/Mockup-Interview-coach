using Microsoft.Extensions.Configuration;
using MockUp.Models;
using MockUp.Services;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;

namespace MockUp.Tests;

[TestFixture]
public class MongoPracticeAnswerFeedbackServiceTests
{
    private static IConfiguration ConfigWithMongo(
        string connectionKey = "MongoDb:ConnectionString",
        string databaseKey = "MongoDb:DatabaseName",
        string collectionKey = "MongoDb:PracticeAnswerFeedbackCollection",
        string? databaseName = "mockup_tests") => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            [connectionKey] = "mongodb://localhost:27017",
            [databaseKey] = databaseName,
            [collectionKey] = "practice_answer_feedback_attempts_tests"
        })
        .Build();

    [Test]
    public void Constructor_WithoutConnectionString_DisablesStore()
    {
        var service = new MongoPracticeAnswerFeedbackService(new ConfigurationBuilder().Build());

        Assert.That(service.IsConfigured, Is.False);
    }

    [Test]
    public void Constructor_WithMongoDbConnectionString_EnablesStore()
    {
        var service = new MongoPracticeAnswerFeedbackService(ConfigWithMongo());

        Assert.That(service.IsConfigured, Is.True);
    }

    [Test]
    public void Constructor_WithUppercaseMongoDbKeys_EnablesStore()
    {
        var service = new MongoPracticeAnswerFeedbackService(ConfigWithMongo(
            "MongoDB:ConnectionString",
            "MongoDB:DatabaseName",
            "MongoDB:PracticeAnswerFeedbackCollection"));

        Assert.That(service.IsConfigured, Is.True);
    }

    [Test]
    public void Constructor_WithMongoDbUriEnvironmentVariable_EnablesStore()
    {
        var original = Environment.GetEnvironmentVariable("MONGODB_URI");
        try
        {
            Environment.SetEnvironmentVariable("MONGODB_URI", "mongodb://localhost:27017");

            var service = new MongoPracticeAnswerFeedbackService(new ConfigurationBuilder().Build());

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
        var service = new MongoPracticeAnswerFeedbackService(ConfigWithMongo(databaseName: ""));

        Assert.That(service.IsConfigured, Is.True);
    }

    [Test]
    public void SaveAsync_WithNullAttempt_ThrowsArgumentNullException()
    {
        var service = new MongoPracticeAnswerFeedbackService(new ConfigurationBuilder().Build());

        Assert.ThrowsAsync<ArgumentNullException>(async () => await service.SaveAsync(null!));
    }

    [Test]
    public void SaveAsync_WhenUnconfigured_ThrowsInvalidOperationException()
    {
        var service = new MongoPracticeAnswerFeedbackService(new ConfigurationBuilder().Build());

        Assert.ThrowsAsync<InvalidOperationException>(async () => await service.SaveAsync(Attempt()));
    }

    [Test]
    public async Task GetByInterviewRequestAsync_WhenUnconfigured_ReturnsEmpty()
    {
        var service = new MongoPracticeAnswerFeedbackService(new ConfigurationBuilder().Build());

        var attempts = await service.GetByInterviewRequestAsync(42, 123);

        Assert.That(attempts, Is.Empty);
    }

    [Test]
    public async Task GetByQuestionAsync_WhenUnconfigured_ReturnsEmpty()
    {
        var service = new MongoPracticeAnswerFeedbackService(new ConfigurationBuilder().Build());

        var attempts = await service.GetByQuestionAsync(42, 123, 2);

        Assert.That(attempts, Is.Empty);
    }

    [Test]
    public async Task DeleteAsync_WhenUnconfiguredOrBlankAttemptId_ReturnsFalse()
    {
        var unconfigured = new MongoPracticeAnswerFeedbackService(new ConfigurationBuilder().Build());
        var configured = new InMemoryMongoPracticeAnswerFeedbackService(ConfigWithMongo());

        var unconfiguredDeleted = await unconfigured.DeleteAsync(ObjectId.GenerateNewId().ToString(), 42);
        var blankIdDeleted = await configured.DeleteAsync(" ", 42);

        Assert.Multiple(() =>
        {
            Assert.That(unconfiguredDeleted, Is.False);
            Assert.That(blankIdDeleted, Is.False);
        });
    }

    [Test]
    public async Task SaveAsync_WithConfiguredStore_InsertsFlatDocumentAndAssignsId()
    {
        var service = new InMemoryMongoPracticeAnswerFeedbackService(ConfigWithMongo());
        var attempt = Attempt(id: "");

        await service.SaveAsync(attempt);

        var document = service.Documents.Single();
        Assert.Multiple(() =>
        {
            Assert.That(attempt.Id, Is.Not.Empty);
            Assert.That(ObjectId.TryParse(attempt.Id, out _), Is.True);
            Assert.That(document.Id, Is.EqualTo(attempt.Id));
            Assert.That(document.CustomerId, Is.EqualTo(42));
            Assert.That(document.InterviewRequestId, Is.EqualTo(123));
            Assert.That(document.QuestionIndex, Is.EqualTo(2));
            Assert.That(document.QuestionText, Is.EqualTo("Tell me about a launch."));
            Assert.That(document.AnswerText, Is.EqualTo("I led a launch."));
            Assert.That(document.OverallBand, Is.EqualTo("Strong"));
            Assert.That(document.Strengths, Is.EqualTo(new[] { "Clear story arc" }));
            Assert.That(document.Improvements, Is.EqualTo(new[] { "Add metrics", "Tighten STAR" }));
            Assert.That(document.ModelPhrasing, Is.EqualTo("Specifically, we shipped X in Y weeks."));
            Assert.That(document.ServiceId, Is.EqualTo(InterviewPrepServiceIds.PracticeAnswerFeedback));
            Assert.That(document.CreatedAt, Is.EqualTo(attempt.CreatedAt));
        });
    }

    [Test]
    public async Task SaveAsync_WithDefaultCreatedAt_AssignsUtcTimestamp()
    {
        var service = new InMemoryMongoPracticeAnswerFeedbackService(ConfigWithMongo());
        var attempt = Attempt(id: "");
        attempt.CreatedAt = default;

        await service.SaveAsync(attempt);

        Assert.Multiple(() =>
        {
            Assert.That(attempt.CreatedAt, Is.Not.EqualTo(default(DateTime)));
            Assert.That(attempt.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(service.Documents.Single().CreatedAt, Is.EqualTo(attempt.CreatedAt));
        });
    }

    [Test]
    public async Task SaveAsync_WithMongoCollection_InsertsFlatDocument()
    {
        var collectionMock = new Mock<IMongoCollection<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>();
        collectionMock
            .Setup(collection => collection.InsertOneAsync(
                It.IsAny<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>(),
                It.IsAny<InsertOneOptions>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = new TestableMongoPracticeAnswerFeedbackService(collectionMock.Object);

        await service.SaveAsync(Attempt());

        collectionMock.Verify(collection => collection.InsertOneAsync(
            It.Is<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>(document =>
                document.CustomerId == 42 &&
                document.InterviewRequestId == 123 &&
                document.QuestionIndex == 2 &&
                document.QuestionText == "Tell me about a launch." &&
                document.AnswerText == "I led a launch." &&
                document.OverallBand == "Strong" &&
                document.Strengths!.SequenceEqual(new[] { "Clear story arc" }) &&
                document.Improvements!.SequenceEqual(new[] { "Add metrics", "Tighten STAR" }) &&
                document.ModelPhrasing == "Specifically, we shipped X in Y weeks." &&
                document.ServiceId == InterviewPrepServiceIds.PracticeAnswerFeedback),
            It.IsAny<InsertOneOptions>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetByInterviewRequestAsync_FiltersByCustomerAndInterviewAndReturnsNewestFirst()
    {
        var service = new InMemoryMongoPracticeAnswerFeedbackService(ConfigWithMongo());
        service.Seed(Attempt(id: ObjectId.GenerateNewId().ToString(), customerId: 42, interviewRequestId: 123, createdAt: new DateTime(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc)));
        service.Seed(Attempt(id: ObjectId.GenerateNewId().ToString(), customerId: 42, interviewRequestId: 123, questionIndex: 1, createdAt: new DateTime(2026, 5, 2, 12, 0, 0, DateTimeKind.Utc)));
        service.Seed(Attempt(id: ObjectId.GenerateNewId().ToString(), customerId: 99, interviewRequestId: 123, createdAt: new DateTime(2026, 5, 3, 12, 0, 0, DateTimeKind.Utc)));
        service.Seed(Attempt(id: ObjectId.GenerateNewId().ToString(), customerId: 42, interviewRequestId: 999, createdAt: new DateTime(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc)));

        var attempts = await service.GetByInterviewRequestAsync(42, 123);

        Assert.Multiple(() =>
        {
            Assert.That(attempts, Has.Count.EqualTo(2));
            Assert.That(attempts.Select(a => a.QuestionIndex), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(attempts.All(a => a.CustomerId == 42), Is.True);
            Assert.That(attempts.All(a => a.InterviewRequestId == 123), Is.True);
        });
    }

    [Test]
    public async Task GetByInterviewRequestAsync_WithMongoCollection_LoadsDocumentsFromCursor()
    {
        var document = TestableMongoPracticeAnswerFeedbackService.CreateDocument(
            Attempt(id: ObjectId.GenerateNewId().ToString(), modelPhrasing: "Loaded phrasing"));
        var cursor = new FakeAsyncCursor<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>([document]);
        var collectionMock = new Mock<IMongoCollection<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>();
        collectionMock
            .Setup(collection => collection.FindAsync(
                It.IsAny<FilterDefinition<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(),
                It.IsAny<FindOptions<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument, MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(cursor);
        var service = new TestableMongoPracticeAnswerFeedbackService(collectionMock.Object);

        var attempts = await service.GetByInterviewRequestAsync(42, 123);

        Assert.Multiple(() =>
        {
            Assert.That(attempts, Has.Count.EqualTo(1));
            Assert.That(attempts[0].ModelPhrasing, Is.EqualTo("Loaded phrasing"));
        });
        collectionMock.Verify(collection => collection.FindAsync(
            It.IsAny<FilterDefinition<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(),
            It.Is<FindOptions<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument, MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(options => options.Sort != null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetByQuestionAsync_FiltersByCustomerInterviewAndQuestion()
    {
        var service = new InMemoryMongoPracticeAnswerFeedbackService(ConfigWithMongo());
        service.Seed(Attempt(id: ObjectId.GenerateNewId().ToString(), questionIndex: 0, modelPhrasing: "Question zero"));
        service.Seed(Attempt(id: ObjectId.GenerateNewId().ToString(), questionIndex: 2, modelPhrasing: "Question two"));
        service.Seed(Attempt(id: ObjectId.GenerateNewId().ToString(), customerId: 77, questionIndex: 2, modelPhrasing: "Other customer"));

        var attempts = await service.GetByQuestionAsync(42, 123, 2);

        Assert.Multiple(() =>
        {
            Assert.That(attempts, Has.Count.EqualTo(1));
            Assert.That(attempts[0].ModelPhrasing, Is.EqualTo("Question two"));
            Assert.That(attempts[0].QuestionIndex, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task GetByQuestionAsync_WithMongoCollection_LoadsDocumentsFromCursor()
    {
        var document = TestableMongoPracticeAnswerFeedbackService.CreateDocument(
            Attempt(id: ObjectId.GenerateNewId().ToString(), questionIndex: 3, modelPhrasing: "Question phrasing"));
        var cursor = new FakeAsyncCursor<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>([document]);
        var collectionMock = new Mock<IMongoCollection<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>();
        collectionMock
            .Setup(collection => collection.FindAsync(
                It.IsAny<FilterDefinition<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(),
                It.IsAny<FindOptions<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument, MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(cursor);
        var service = new TestableMongoPracticeAnswerFeedbackService(collectionMock.Object);

        var attempts = await service.GetByQuestionAsync(42, 123, 3);

        Assert.Multiple(() =>
        {
            Assert.That(attempts, Has.Count.EqualTo(1));
            Assert.That(attempts[0].QuestionIndex, Is.EqualTo(3));
            Assert.That(attempts[0].ModelPhrasing, Is.EqualTo("Question phrasing"));
        });
        collectionMock.Verify(collection => collection.FindAsync(
            It.IsAny<FilterDefinition<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(),
            It.Is<FindOptions<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument, MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(options => options.Sort != null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task DeleteAsync_RequiresAttemptIdAndCustomerId()
    {
        var service = new InMemoryMongoPracticeAnswerFeedbackService(ConfigWithMongo());
        var id = ObjectId.GenerateNewId().ToString();
        service.Seed(Attempt(id: id, customerId: 42));

        var wrongCustomerDeleted = await service.DeleteAsync(id, 99);
        var deleted = await service.DeleteAsync(id, 42);

        Assert.Multiple(() =>
        {
            Assert.That(wrongCustomerDeleted, Is.False);
            Assert.That(deleted, Is.True);
            Assert.That(service.Documents, Is.Empty);
        });
    }

    [Test]
    public async Task DeleteAsync_WithMongoCollection_DeletesMatchingDocument()
    {
        var collectionMock = new Mock<IMongoCollection<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>();
        collectionMock
            .Setup(collection => collection.DeleteOneAsync(
                It.IsAny<FilterDefinition<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new FakeDeleteResult(1));
        var service = new TestableMongoPracticeAnswerFeedbackService(collectionMock.Object);

        var deleted = await service.DeleteAsync(ObjectId.GenerateNewId().ToString(), 42);

        Assert.That(deleted, Is.True);
        collectionMock.Verify(collection => collection.DeleteOneAsync(
            It.IsAny<FilterDefinition<MongoPracticeAnswerFeedbackService.PracticeAnswerFeedbackDocument>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task GetByInterviewRequestAsync_WithNullDocumentFields_ReturnsDefaultCollectionsAndStrings()
    {
        var service = new InMemoryMongoPracticeAnswerFeedbackService(ConfigWithMongo());
        service.SeedNullFieldDocument(42, 123);

        var attempts = await service.GetByInterviewRequestAsync(42, 123);

        Assert.That(attempts, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(attempts[0].QuestionText, Is.Empty);
            Assert.That(attempts[0].AnswerText, Is.Empty);
            Assert.That(attempts[0].OverallBand, Is.Empty);
            Assert.That(attempts[0].Strengths, Is.Empty);
            Assert.That(attempts[0].Improvements, Is.Empty);
            Assert.That(attempts[0].ModelPhrasing, Is.Empty);
            Assert.That(attempts[0].ServiceId, Is.EqualTo(InterviewPrepServiceIds.PracticeAnswerFeedback));
        });
    }

    private static PracticeAnswerFeedbackAttempt Attempt(
        string? id = null,
        int customerId = 42,
        int interviewRequestId = 123,
        int questionIndex = 2,
        string modelPhrasing = "Specifically, we shipped X in Y weeks.",
        DateTime? createdAt = null) => new()
    {
        Id = id ?? ObjectId.GenerateNewId().ToString(),
        CustomerId = customerId,
        InterviewRequestId = interviewRequestId,
        QuestionIndex = questionIndex,
        QuestionText = "Tell me about a launch.",
        AnswerText = "I led a launch.",
        OverallBand = "Strong",
        Strengths = ["Clear story arc"],
        Improvements = ["Add metrics", "Tighten STAR"],
        ModelPhrasing = modelPhrasing,
        ServiceId = InterviewPrepServiceIds.PracticeAnswerFeedback,
        CreatedAt = createdAt ?? new DateTime(2026, 5, 22, 12, 0, 0, DateTimeKind.Utc)
    };

    private sealed class InMemoryMongoPracticeAnswerFeedbackService : MongoPracticeAnswerFeedbackService
    {
        private readonly List<PracticeAnswerFeedbackDocument> _documents = new();

        public InMemoryMongoPracticeAnswerFeedbackService(IConfiguration configuration)
            : base(configuration)
        {
        }

        public IReadOnlyList<PracticeAnswerFeedbackDocument> Documents => _documents;

        public void Seed(PracticeAnswerFeedbackAttempt attempt)
            => _documents.Add(CreateDocument(attempt));

        public void SeedNullFieldDocument(int customerId, int interviewRequestId)
        {
            _documents.Add(new PracticeAnswerFeedbackDocument
            {
                Id = null,
                CustomerId = customerId,
                InterviewRequestId = interviewRequestId,
                QuestionIndex = 0,
                QuestionText = null,
                AnswerText = null,
                OverallBand = null,
                Strengths = null,
                Improvements = null,
                ModelPhrasing = null,
                ServiceId = 0,
                CreatedAt = new DateTime(2026, 5, 22, 12, 0, 0, DateTimeKind.Utc)
            });
        }

        protected override Task InsertDocumentAsync(
            PracticeAnswerFeedbackDocument document,
            CancellationToken cancellationToken)
        {
            _documents.Add(document);
            return Task.CompletedTask;
        }

        protected override Task<IReadOnlyList<PracticeAnswerFeedbackDocument>> FindByInterviewRequestDocumentsAsync(
            int customerId,
            int interviewRequestId,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<PracticeAnswerFeedbackDocument>>(_documents
                .Where(document => document.CustomerId == customerId
                    && document.InterviewRequestId == interviewRequestId)
                .OrderByDescending(document => document.CreatedAt)
                .ToList());

        protected override Task<IReadOnlyList<PracticeAnswerFeedbackDocument>> FindByQuestionDocumentsAsync(
            int customerId,
            int interviewRequestId,
            int questionIndex,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<PracticeAnswerFeedbackDocument>>(_documents
                .Where(document => document.CustomerId == customerId
                    && document.InterviewRequestId == interviewRequestId
                    && document.QuestionIndex == questionIndex)
                .OrderByDescending(document => document.CreatedAt)
                .ToList());

        protected override Task<bool> DeleteDocumentAsync(
            string attemptId,
            int customerId,
            CancellationToken cancellationToken)
        {
            var removed = _documents.RemoveAll(document =>
                document.Id == attemptId && document.CustomerId == customerId);
            return Task.FromResult(removed > 0);
        }

        private static PracticeAnswerFeedbackDocument CreateDocument(PracticeAnswerFeedbackAttempt attempt) => new()
        {
            Id = attempt.Id,
            CustomerId = attempt.CustomerId,
            InterviewRequestId = attempt.InterviewRequestId,
            QuestionIndex = attempt.QuestionIndex,
            QuestionText = attempt.QuestionText,
            AnswerText = attempt.AnswerText,
            OverallBand = attempt.OverallBand,
            Strengths = attempt.Strengths,
            Improvements = attempt.Improvements,
            ModelPhrasing = attempt.ModelPhrasing,
            ServiceId = attempt.ServiceId,
            CreatedAt = attempt.CreatedAt
        };
    }

    private sealed class TestableMongoPracticeAnswerFeedbackService : MongoPracticeAnswerFeedbackService
    {
        public TestableMongoPracticeAnswerFeedbackService(IMongoCollection<PracticeAnswerFeedbackDocument> collection)
            : base(collection)
        {
        }

        public static PracticeAnswerFeedbackDocument CreateDocument(PracticeAnswerFeedbackAttempt attempt) => new()
        {
            Id = attempt.Id,
            CustomerId = attempt.CustomerId,
            InterviewRequestId = attempt.InterviewRequestId,
            QuestionIndex = attempt.QuestionIndex,
            QuestionText = attempt.QuestionText,
            AnswerText = attempt.AnswerText,
            OverallBand = attempt.OverallBand,
            Strengths = attempt.Strengths,
            Improvements = attempt.Improvements,
            ModelPhrasing = attempt.ModelPhrasing,
            ServiceId = attempt.ServiceId,
            CreatedAt = attempt.CreatedAt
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

    private sealed class FakeDeleteResult : DeleteResult
    {
        public FakeDeleteResult(long deletedCount)
        {
            DeletedCount = deletedCount;
        }

        public override bool IsAcknowledged => true;
        public override long DeletedCount { get; }
    }
}
