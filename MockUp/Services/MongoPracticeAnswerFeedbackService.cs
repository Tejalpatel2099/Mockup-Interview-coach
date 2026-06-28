using MockUp.Models;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace MockUp.Services;

/// <summary>
/// MongoDB-backed store for saved practice-answer feedback attempts.
/// </summary>
public class MongoPracticeAnswerFeedbackService : IPracticeAnswerFeedbackStore
{
    private const string DefaultDatabaseName = "mockup";
    private const string DefaultCollectionName = "practice_answer_feedback_attempts";

    private readonly IMongoCollection<PracticeAnswerFeedbackDocument>? _collection;

    public MongoPracticeAnswerFeedbackService(IConfiguration configuration)
    {
        var connectionString = configuration["MongoDb:ConnectionString"]
            ?? configuration["MongoDB:ConnectionString"]
            ?? configuration["MONGODB_URI"]
            ?? Environment.GetEnvironmentVariable("MONGODB_URI");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        var databaseName = configuration["MongoDb:DatabaseName"]
            ?? configuration["MongoDB:DatabaseName"]
            ?? DefaultDatabaseName;

        var collectionName = configuration["MongoDb:PracticeAnswerFeedbackCollection"]
            ?? configuration["MongoDB:PracticeAnswerFeedbackCollection"]
            ?? DefaultCollectionName;

        var settings = MongoClientSettings.FromConnectionString(connectionString);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);

        var client = new MongoClient(settings);
        _collection = client
            .GetDatabase(string.IsNullOrWhiteSpace(databaseName) ? DefaultDatabaseName : databaseName)
            .GetCollection<PracticeAnswerFeedbackDocument>(collectionName);
    }

    protected MongoPracticeAnswerFeedbackService(IMongoCollection<PracticeAnswerFeedbackDocument>? collection)
    {
        _collection = collection;
    }

    public bool IsConfigured => _collection is not null;

    public virtual async Task SaveAsync(
        PracticeAnswerFeedbackAttempt attempt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        if (!IsConfigured)
        {
            throw new InvalidOperationException("MongoDB practice answer feedback store is not configured.");
        }

        if (string.IsNullOrWhiteSpace(attempt.Id))
        {
            attempt.Id = ObjectId.GenerateNewId().ToString();
        }

        if (attempt.CreatedAt == default)
        {
            attempt.CreatedAt = DateTime.UtcNow;
        }

        await InsertDocumentAsync(ToDocument(attempt), cancellationToken);
    }

    public virtual async Task<IReadOnlyList<PracticeAnswerFeedbackAttempt>> GetByInterviewRequestAsync(
        int customerId,
        int interviewRequestId,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return Array.Empty<PracticeAnswerFeedbackAttempt>();
        }

        var documents = await FindByInterviewRequestDocumentsAsync(
            customerId,
            interviewRequestId,
            cancellationToken);
        return documents.Select(ToAttempt).ToList();
    }

    public virtual async Task<IReadOnlyList<PracticeAnswerFeedbackAttempt>> GetByQuestionAsync(
        int customerId,
        int interviewRequestId,
        int questionIndex,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return Array.Empty<PracticeAnswerFeedbackAttempt>();
        }

        var documents = await FindByQuestionDocumentsAsync(
            customerId,
            interviewRequestId,
            questionIndex,
            cancellationToken);
        return documents.Select(ToAttempt).ToList();
    }

    public virtual async Task<bool> DeleteAsync(
        string attemptId,
        int customerId,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || string.IsNullOrWhiteSpace(attemptId))
        {
            return false;
        }

        return await DeleteDocumentAsync(attemptId, customerId, cancellationToken);
    }

    protected virtual Task InsertDocumentAsync(
        PracticeAnswerFeedbackDocument document,
        CancellationToken cancellationToken)
        => _collection!.InsertOneAsync(document, cancellationToken: cancellationToken);

    protected virtual async Task<IReadOnlyList<PracticeAnswerFeedbackDocument>> FindByInterviewRequestDocumentsAsync(
        int customerId,
        int interviewRequestId,
        CancellationToken cancellationToken)
    {
        var filter = Builders<PracticeAnswerFeedbackDocument>.Filter.Eq(d => d.CustomerId, customerId)
            & Builders<PracticeAnswerFeedbackDocument>.Filter.Eq(d => d.InterviewRequestId, interviewRequestId);
        var options = new FindOptions<PracticeAnswerFeedbackDocument, PracticeAnswerFeedbackDocument>
        {
            Sort = Builders<PracticeAnswerFeedbackDocument>.Sort.Descending(d => d.CreatedAt)
        };

        using var cursor = await _collection!.FindAsync(filter, options, cancellationToken);
        return await cursor.ToListAsync(cancellationToken);
    }

    protected virtual async Task<IReadOnlyList<PracticeAnswerFeedbackDocument>> FindByQuestionDocumentsAsync(
        int customerId,
        int interviewRequestId,
        int questionIndex,
        CancellationToken cancellationToken)
    {
        var filter = Builders<PracticeAnswerFeedbackDocument>.Filter.Eq(d => d.CustomerId, customerId)
            & Builders<PracticeAnswerFeedbackDocument>.Filter.Eq(d => d.InterviewRequestId, interviewRequestId)
            & Builders<PracticeAnswerFeedbackDocument>.Filter.Eq(d => d.QuestionIndex, questionIndex);
        var options = new FindOptions<PracticeAnswerFeedbackDocument, PracticeAnswerFeedbackDocument>
        {
            Sort = Builders<PracticeAnswerFeedbackDocument>.Sort.Descending(d => d.CreatedAt)
        };

        using var cursor = await _collection!.FindAsync(filter, options, cancellationToken);
        return await cursor.ToListAsync(cancellationToken);
    }

    protected virtual async Task<bool> DeleteDocumentAsync(
        string attemptId,
        int customerId,
        CancellationToken cancellationToken)
    {
        var filter = Builders<PracticeAnswerFeedbackDocument>.Filter.Eq(d => d.Id, attemptId)
            & Builders<PracticeAnswerFeedbackDocument>.Filter.Eq(d => d.CustomerId, customerId);
        var result = await _collection!.DeleteOneAsync(filter, cancellationToken);
        return result.DeletedCount > 0;
    }

    private static PracticeAnswerFeedbackDocument ToDocument(PracticeAnswerFeedbackAttempt attempt) => new()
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

    private static PracticeAnswerFeedbackAttempt ToAttempt(PracticeAnswerFeedbackDocument document) => new()
    {
        Id = document.Id ?? string.Empty,
        CustomerId = document.CustomerId,
        InterviewRequestId = document.InterviewRequestId,
        QuestionIndex = document.QuestionIndex,
        QuestionText = document.QuestionText ?? string.Empty,
        AnswerText = document.AnswerText ?? string.Empty,
        OverallBand = document.OverallBand ?? string.Empty,
        Strengths = document.Strengths ?? new List<string>(),
        Improvements = document.Improvements ?? new List<string>(),
        ModelPhrasing = document.ModelPhrasing ?? string.Empty,
        ServiceId = document.ServiceId == 0 ? InterviewPrepServiceIds.PracticeAnswerFeedback : document.ServiceId,
        CreatedAt = document.CreatedAt
    };

    public sealed class PracticeAnswerFeedbackDocument
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public string? Id { get; set; }

        [BsonElement("customerId")]
        public int CustomerId { get; set; }

        [BsonElement("interviewRequestId")]
        public int InterviewRequestId { get; set; }

        [BsonElement("questionIndex")]
        public int QuestionIndex { get; set; }

        [BsonElement("questionText")]
        public string? QuestionText { get; set; }

        [BsonElement("answerText")]
        public string? AnswerText { get; set; }

        [BsonElement("overallBand")]
        public string? OverallBand { get; set; }

        [BsonElement("strengths")]
        public List<string>? Strengths { get; set; }

        [BsonElement("improvements")]
        public List<string>? Improvements { get; set; }

        [BsonElement("modelPhrasing")]
        public string? ModelPhrasing { get; set; }

        [BsonElement("serviceId")]
        public int ServiceId { get; set; }

        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; }
    }
}
