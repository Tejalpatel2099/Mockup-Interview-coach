using MockUp.Models;
using System.Data.Common;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Persists a new interview request and the selected service transactions as one unit.
/// </summary>
public class InterviewSubmissionService
{
    private readonly string _connectionString;
    private readonly CustomerServiceUsageService _serviceUsage;

    public InterviewSubmissionService(
        IConfiguration configuration,
        CustomerServiceUsageService serviceUsage)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
        _serviceUsage = serviceUsage;
    }

    public virtual async Task<InterviewSubmissionResult> SubmitAsync(
        InterviewRequest request,
        IEnumerable<int> selectedServiceIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var requestedServiceIds = selectedServiceIds
            .Distinct()
            .OrderBy(serviceId => serviceId)
            .ToList();

        if (requestedServiceIds.Count == 0)
        {
            throw new InvalidOperationException("Select at least one service before submitting.");
        }

        var (options, tierName) = await _serviceUsage.GetInterviewServiceOptionsAsync(
            request.CustomerId,
            cancellationToken);

        var optionsById = options.ToDictionary(option => option.ServiceId);
        var unavailable = requestedServiceIds
            .Select(serviceId => optionsById.TryGetValue(serviceId, out var option) ? option : null)
            .Where(option => option is null || !option.CanRequestNow)
            .ToList();

        if (unavailable.Count > 0)
        {
            throw new InvalidOperationException("One or more selected services are no longer available. Please review your selections.");
        }

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var dbTransaction = await connection.BeginTransactionAsync(cancellationToken);

        var interviewRequestId = await InsertInterviewRequestAsync(
            connection,
            dbTransaction,
            request,
            cancellationToken);

        var now = DateTime.UtcNow;
        var transactions = requestedServiceIds
            .Select(serviceId => optionsById[serviceId])
            .Select(option => new Transaction
            {
                CustomerId = request.CustomerId,
                ServiceOrProductId = option.ServiceId,
                InterviewRequestId = interviewRequestId,
                TransactionDate = now,
                QuantityUsed = 1,
                ValueAtTime = option.Value,
                TierAtTime = tierName
            })
            .ToList();

        await TransactionDirectoryService.InsertRowsAsync(
            connection,
            dbTransaction,
            transactions,
            cancellationToken);

        await dbTransaction.CommitAsync(cancellationToken);

        return new InterviewSubmissionResult
        {
            InterviewRequestId = interviewRequestId,
            SelectedServiceIds = requestedServiceIds
        };
    }

    protected virtual async Task<int> InsertInterviewRequestAsync(
        DbConnection connection,
        DbTransaction dbTransaction,
        InterviewRequest request,
        CancellationToken cancellationToken)
    {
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

        await using var command = connection.CreateCommand();
        command.Transaction = dbTransaction;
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
        AddParameter(command, "@cover_letter_filename",
            string.IsNullOrWhiteSpace(request.CoverLetterFilename) ? null : request.CoverLetterFilename.Trim());
        AddParameter(command, "@cover_letter_content_type",
            string.IsNullOrWhiteSpace(request.CoverLetterContentType) ? null : request.CoverLetterContentType.Trim());
        AddParameter(command, "@cover_letter_data", request.CoverLetterData);
        AddParameter(command, "@created_at", request.CreatedAt);

        await command.ExecuteNonQueryAsync(cancellationToken);
        return checked((int)GetLastInsertedId(command));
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
