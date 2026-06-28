using MockUp.Models;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

namespace MockUp.Services;

/// <summary>
/// MongoDB-backed store for generated interview-prep AI output.
/// Supports either local MongoDB or MongoDB Atlas via configuration.
/// </summary>
public class MongoInterviewPrepResultService : IInterviewPrepResultStore
{
    private const string DefaultDatabaseName = "mockup";
    private const string DefaultCollectionName = "interview_prep_results";

    private readonly IMongoCollection<PrepResultDocument>? _collection;

    public MongoInterviewPrepResultService(IConfiguration configuration)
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
            ?? "mockup";

        var collectionName = configuration["MongoDb:InterviewPrepResultsCollection"]
            ?? configuration["MongoDB:InterviewPrepResultsCollection"]
            ?? DefaultCollectionName;

        var settings = MongoClientSettings.FromConnectionString(connectionString);
        settings.ServerSelectionTimeout = TimeSpan.FromSeconds(5);

        var client = new MongoClient(settings);
        _collection = client
            .GetDatabase(string.IsNullOrWhiteSpace(databaseName) ? DefaultDatabaseName : databaseName)
            .GetCollection<PrepResultDocument>(collectionName);
    }

    protected MongoInterviewPrepResultService(IMongoCollection<PrepResultDocument>? collection)
    {
        _collection = collection;
    }

    public bool IsConfigured => _collection is not null;

    public virtual async Task SaveAsync(InterviewPrepResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (!IsConfigured)
        {
            return;
        }

        await ReplaceDocumentAsync(ToDocument(result), cancellationToken);
    }

    public virtual async Task<InterviewPrepResult?> GetByRequestIdAsync(
        int requestId,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            return null;
        }

        var document = await FindDocumentAsync(requestId, cancellationToken);
        return document is null ? null : ToResult(document);
    }

    protected virtual Task ReplaceDocumentAsync(PrepResultDocument document, CancellationToken cancellationToken)
    {
        var filter = Builders<PrepResultDocument>.Filter.Eq(d => d.InterviewRequestId, document.InterviewRequestId);
        var options = new ReplaceOptions { IsUpsert = true };
        return _collection!.ReplaceOneAsync(filter, document, options, cancellationToken);
    }

    protected virtual async Task<PrepResultDocument?> FindDocumentAsync(int requestId, CancellationToken cancellationToken)
    {
        var filter = Builders<PrepResultDocument>.Filter.Eq(d => d.InterviewRequestId, requestId);
        using var cursor = await _collection!.FindAsync(filter, cancellationToken: cancellationToken);
        return await cursor.FirstOrDefaultAsync(cancellationToken);
    }

    private static PrepResultDocument ToDocument(InterviewPrepResult result) => new()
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

    private static InterviewPrepResult ToResult(PrepResultDocument document) => new()
    {
        InterviewRequestId = document.InterviewRequestId,
        SelectedServiceIds = document.SelectedServiceIds ?? new List<int>(),
        CompanyBrief = document.CompanyBrief ?? string.Empty,
        JobAnalysis = document.JobAnalysis ?? new List<string>(),
        TailoredQuestions = document.TailoredQuestions ?? new List<TailoredQuestion>(),
        ResumeAlignment = document.ResumeAlignment ?? new List<string>(),
        FitAssessment = document.FitAssessment,
        InterviewerQuestions = document.InterviewerQuestions ?? new List<string>(),
        ElevatorPitch = document.ElevatorPitch ?? string.Empty,
        GeneratedAt = document.GeneratedAt
    };

    public sealed class PrepResultDocument
    {
        [BsonId]
        public int InterviewRequestId { get; set; }

        [BsonElement("selectedServiceIds")]
        public List<int> SelectedServiceIds { get; set; } = new();

        [BsonElement("companyBrief")]
        public string? CompanyBrief { get; set; }

        [BsonElement("jobAnalysis")]
        public List<string>? JobAnalysis { get; set; }

        [BsonElement("tailoredQuestions")]
        public List<TailoredQuestion>? TailoredQuestions { get; set; }

        [BsonElement("resumeAlignment")]
        public List<string>? ResumeAlignment { get; set; }

        [BsonElement("fitAssessment")]
        public FitAssessment? FitAssessment { get; set; }

        [BsonElement("interviewerQuestions")]
        public List<string>? InterviewerQuestions { get; set; }

        [BsonElement("elevatorPitch")]
        public string? ElevatorPitch { get; set; }

        [BsonElement("generatedAt")]
        public DateTime GeneratedAt { get; set; }
    }
}
