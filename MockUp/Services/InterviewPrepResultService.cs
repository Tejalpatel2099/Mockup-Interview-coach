using System.Text.Json;
using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Persists generated interview-prep payloads as a single JSON blob keyed by request id.
/// Storing the AI output lets us avoid re-calling OpenAI every time the prep page is viewed.
/// </summary>
public class InterviewPrepResultService
{
    private readonly string _connectionString;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public InterviewPrepResultService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    public virtual async Task EnsureSchemaAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS interview_prep_results (
                prep_result_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                interview_request_id INT NOT NULL UNIQUE,
                payload_json LONGTEXT NOT NULL,
                generated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                CONSTRAINT fk_prep_results_request
                    FOREIGN KEY (interview_request_id) REFERENCES interview_requests(interview_request_id)
                    ON DELETE CASCADE
            );
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Inserts (or replaces) the prep result for a single request. The unique constraint on
    /// interview_request_id means each request has at most one stored result.
    /// </summary>
    public virtual async Task SaveAsync(InterviewPrepResult result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        var payload = JsonSerializer.Serialize(new
        {
            companyBrief = result.CompanyBrief,
            jobAnalysis = result.JobAnalysis,
            tailoredQuestions = result.TailoredQuestions,
            resumeAlignment = result.ResumeAlignment,
            fitAssessment = result.FitAssessment,
            interviewerQuestions = result.InterviewerQuestions,
            elevatorPitch = result.ElevatorPitch
        }, JsonOptions);

        const string sql = """
            INSERT INTO interview_prep_results (interview_request_id, payload_json, generated_at)
            VALUES (@request_id, @payload, @generated_at)
            ON DUPLICATE KEY UPDATE
                payload_json = VALUES(payload_json),
                generated_at = VALUES(generated_at);
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@request_id", result.InterviewRequestId);
        AddParameter(command, "@payload", payload);
        AddParameter(command, "@generated_at", result.GeneratedAt);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Returns the cached prep result for a request, or null if none has been generated.
    /// Caller is responsible for verifying the request belongs to the current customer
    /// (use InterviewRequestService.GetByIdAsync first).
    /// </summary>
    public virtual async Task<InterviewPrepResult?> GetByRequestIdAsync(int requestId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT prep_result_id, interview_request_id, payload_json, generated_at
            FROM interview_prep_results
            WHERE interview_request_id = @request_id
            LIMIT 1;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@request_id", requestId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var idOrdinal = reader.GetOrdinal("prep_result_id");
        var requestIdOrdinal = reader.GetOrdinal("interview_request_id");
        var payloadOrdinal = reader.GetOrdinal("payload_json");
        var generatedAtOrdinal = reader.GetOrdinal("generated_at");

        var payload = reader.GetString(payloadOrdinal);
        var dto = JsonSerializer.Deserialize<StoredPayload>(payload, JsonOptions) ?? new StoredPayload();

        return new InterviewPrepResult
        {
            Id = reader.GetInt32(idOrdinal),
            InterviewRequestId = reader.GetInt32(requestIdOrdinal),
            CompanyBrief = dto.CompanyBrief ?? string.Empty,
            JobAnalysis = dto.JobAnalysis ?? new List<string>(),
            TailoredQuestions = dto.TailoredQuestions ?? new List<TailoredQuestion>(),
            ResumeAlignment = dto.ResumeAlignment ?? new List<string>(),
            FitAssessment = dto.FitAssessment,
            InterviewerQuestions = dto.InterviewerQuestions ?? new List<string>(),
            ElevatorPitch = dto.ElevatorPitch ?? string.Empty,
            GeneratedAt = reader.GetDateTime(generatedAtOrdinal)
        };
    }

    private sealed class StoredPayload
    {
        public string? CompanyBrief { get; set; }
        public List<string>? JobAnalysis { get; set; }
        public List<TailoredQuestion>? TailoredQuestions { get; set; }
        public List<string>? ResumeAlignment { get; set; }
        public FitAssessment? FitAssessment { get; set; }
        public List<string>? InterviewerQuestions { get; set; }
        public string? ElevatorPitch { get; set; }
    }

    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
