using MockUp.Models;
using System.Data.Common;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Persists customer interview prep requests, including resume and optional cover letter binaries.
/// </summary>
public class InterviewRequestService
{
    private readonly string _connectionString;

    public InterviewRequestService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    /// <summary>
    /// Creates the interview_requests table if it does not already exist.
    /// Called once at application startup so deployments don't need a manual migration step.
    /// </summary>
    public virtual async Task EnsureSchemaAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS interview_requests (
                interview_request_id INT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                customer_id INT NOT NULL,
                company_name VARCHAR(100) NOT NULL,
                job_title VARCHAR(150) NOT NULL,
                job_description TEXT NOT NULL,
                job_listing_url VARCHAR(500) NULL,
                resume_filename VARCHAR(255) NOT NULL,
                resume_content_type VARCHAR(100) NOT NULL,
                resume_data LONGBLOB NOT NULL,
                cover_letter_filename VARCHAR(255) NULL,
                cover_letter_content_type VARCHAR(100) NULL,
                cover_letter_data LONGBLOB NULL,
                created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                INDEX idx_interview_requests_customer (customer_id),
                CONSTRAINT fk_interview_requests_customer
                    FOREIGN KEY (customer_id) REFERENCES customers(customer_id)
            );
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Inserts a single interview request and returns the generated id.
    /// </summary>
    public virtual async Task<int> CreateAsync(InterviewRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        const string sql = """
            INSERT INTO interview_requests
                (customer_id, company_name, job_title, job_description, job_listing_url,
                 resume_filename, resume_content_type, resume_data,
                 cover_letter_filename, cover_letter_content_type, cover_letter_data,
                 created_at)
            VALUES
                (@customer_id, @company_name, @job_title, @job_description, @job_listing_url,
                 @resume_filename, @resume_content_type, @resume_data,
                 @cover_letter_filename, @cover_letter_content_type, @cover_letter_data,
                 @created_at);
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@customer_id", request.CustomerId);
        AddParameter(command, "@company_name", request.CompanyName.Trim());
        AddParameter(command, "@job_title", request.JobTitle.Trim());
        AddParameter(command, "@job_description", request.JobDescription.Trim());
        AddParameter(command, "@job_listing_url",
            string.IsNullOrWhiteSpace(request.JobListingUrl) ? null : request.JobListingUrl.Trim());
        AddParameter(command, "@resume_filename", request.ResumeFilename);
        AddParameter(command, "@resume_content_type", request.ResumeContentType);
        AddParameter(command, "@resume_data", request.ResumeData);
        AddParameter(command, "@cover_letter_filename", request.CoverLetterFilename);
        AddParameter(command, "@cover_letter_content_type", request.CoverLetterContentType);
        AddParameter(command, "@cover_letter_data", request.CoverLetterData);
        AddParameter(command, "@created_at", request.CreatedAt);

        await command.ExecuteNonQueryAsync(cancellationToken);
        return checked((int)GetLastInsertedId(command));
    }

    /// <summary>
    /// Counts how many interview requests a customer has submitted. Used by the dashboard.
    /// </summary>
    public virtual async Task<int> GetCountForCustomerAsync(int customerId, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT COUNT(*) FROM interview_requests WHERE customer_id = @customer_id;";

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@customer_id", customerId);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }

    /// <summary>
    /// Returns a customer's interview requests, newest first, capped at <paramref name="limit"/>.
    /// File blobs are intentionally not loaded.
    /// </summary>
    public virtual async Task<IReadOnlyList<InterviewRequest>> GetRecentForCustomerAsync(int customerId, int limit, CancellationToken cancellationToken = default)
    {
        if (limit <= 0)
        {
            return Array.Empty<InterviewRequest>();
        }

        const string sql = """
            SELECT interview_request_id, customer_id, company_name, job_title, job_description,
                   job_listing_url, resume_filename, resume_content_type,
                   cover_letter_filename, cover_letter_content_type,
                   created_at
            FROM interview_requests
            WHERE customer_id = @customer_id
            ORDER BY created_at DESC, interview_request_id DESC
            LIMIT @limit;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@customer_id", customerId);
        AddParameter(command, "@limit", limit);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var idOrdinal = reader.GetOrdinal("interview_request_id");
        var customerIdOrdinal = reader.GetOrdinal("customer_id");
        var companyNameOrdinal = reader.GetOrdinal("company_name");
        var jobTitleOrdinal = reader.GetOrdinal("job_title");
        var jobDescriptionOrdinal = reader.GetOrdinal("job_description");
        var jobListingUrlOrdinal = reader.GetOrdinal("job_listing_url");
        var resumeFilenameOrdinal = reader.GetOrdinal("resume_filename");
        var resumeContentTypeOrdinal = reader.GetOrdinal("resume_content_type");
        var coverLetterFilenameOrdinal = reader.GetOrdinal("cover_letter_filename");
        var coverLetterContentTypeOrdinal = reader.GetOrdinal("cover_letter_content_type");
        var createdAtOrdinal = reader.GetOrdinal("created_at");

        var requests = new List<InterviewRequest>();
        while (await reader.ReadAsync(cancellationToken))
        {
            requests.Add(new InterviewRequest
            {
                Id = reader.GetInt32(idOrdinal),
                CustomerId = reader.GetInt32(customerIdOrdinal),
                CompanyName = reader.GetString(companyNameOrdinal),
                JobTitle = reader.GetString(jobTitleOrdinal),
                JobDescription = reader.GetString(jobDescriptionOrdinal),
                JobListingUrl = reader.IsDBNull(jobListingUrlOrdinal) ? null : reader.GetString(jobListingUrlOrdinal),
                ResumeFilename = reader.GetString(resumeFilenameOrdinal),
                ResumeContentType = reader.GetString(resumeContentTypeOrdinal),
                CoverLetterFilename = reader.IsDBNull(coverLetterFilenameOrdinal) ? null : reader.GetString(coverLetterFilenameOrdinal),
                CoverLetterContentType = reader.IsDBNull(coverLetterContentTypeOrdinal) ? null : reader.GetString(coverLetterContentTypeOrdinal),
                CreatedAt = reader.GetDateTime(createdAtOrdinal)
            });
        }

        return requests;
    }

    /// <summary>
    /// Returns a single interview request by id, but only if it belongs to the given customer.
    /// Returns null otherwise so a customer cannot view another's request by guessing the id.
    /// File blobs are intentionally not loaded; they're not needed by the prep page.
    /// </summary>
    public virtual async Task<InterviewRequest?> GetByIdAsync(int requestId, int customerId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT interview_request_id, customer_id, company_name, job_title, job_description,
                   job_listing_url, resume_filename, resume_content_type,
                   cover_letter_filename, cover_letter_content_type,
                   created_at
            FROM interview_requests
            WHERE interview_request_id = @id AND customer_id = @customer_id
            LIMIT 1;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@id", requestId);
        AddParameter(command, "@customer_id", customerId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var idOrdinal = reader.GetOrdinal("interview_request_id");
        var customerIdOrdinal = reader.GetOrdinal("customer_id");
        var companyNameOrdinal = reader.GetOrdinal("company_name");
        var jobTitleOrdinal = reader.GetOrdinal("job_title");
        var jobDescriptionOrdinal = reader.GetOrdinal("job_description");
        var jobListingUrlOrdinal = reader.GetOrdinal("job_listing_url");
        var resumeFilenameOrdinal = reader.GetOrdinal("resume_filename");
        var resumeContentTypeOrdinal = reader.GetOrdinal("resume_content_type");
        var coverLetterFilenameOrdinal = reader.GetOrdinal("cover_letter_filename");
        var coverLetterContentTypeOrdinal = reader.GetOrdinal("cover_letter_content_type");
        var createdAtOrdinal = reader.GetOrdinal("created_at");

        return new InterviewRequest
        {
            Id = reader.GetInt32(idOrdinal),
            CustomerId = reader.GetInt32(customerIdOrdinal),
            CompanyName = reader.GetString(companyNameOrdinal),
            JobTitle = reader.GetString(jobTitleOrdinal),
            JobDescription = reader.GetString(jobDescriptionOrdinal),
            JobListingUrl = reader.IsDBNull(jobListingUrlOrdinal) ? null : reader.GetString(jobListingUrlOrdinal),
            ResumeFilename = reader.GetString(resumeFilenameOrdinal),
            ResumeContentType = reader.GetString(resumeContentTypeOrdinal),
            CoverLetterFilename = reader.IsDBNull(coverLetterFilenameOrdinal) ? null : reader.GetString(coverLetterFilenameOrdinal),
            CoverLetterContentType = reader.IsDBNull(coverLetterContentTypeOrdinal) ? null : reader.GetString(coverLetterContentTypeOrdinal),
            CreatedAt = reader.GetDateTime(createdAtOrdinal)
        };
    }

    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);

    protected virtual long GetLastInsertedId(DbCommand command) => ((MySqlCommand)command).LastInsertedId;

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
