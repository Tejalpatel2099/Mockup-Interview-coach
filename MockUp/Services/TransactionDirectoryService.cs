using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// MySQL-backed transaction listing and usage aggregation service
/// </summary>
public class TransactionDirectoryService
{
    private readonly string _connectionString;

    public TransactionDirectoryService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    // Returns all transactions in the system
    public virtual async Task<IReadOnlyList<Transaction>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT transaction_id, customer_id, service_id, interview_request_id,
                   transaction_date, quantity_used, value_at_time, tier_at_time
            FROM transactions
            ORDER BY transaction_date DESC, transaction_id DESC;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadTransactionsAsync(reader, cancellationToken);
    }

    // Returns total number of transactions in the system
    public virtual async Task<int> GetCountAsync(CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT COUNT(*) FROM transactions;";

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }

    // Inserts a batch of transactions into the database within a single transaction scope
    public virtual async Task CreateBatchAsync(
        IEnumerable<Transaction> transactions,
        CancellationToken cancellationToken = default)
    {
        var transactionList = transactions.ToList();
        if (transactionList.Count == 0)
        {
            return;
        }

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var dbTransaction = await connection.BeginTransactionAsync(cancellationToken);

        await InsertRowsAsync(connection, dbTransaction, transactionList, cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);
    }

    // Returns all transactions associated with a specific interview request
    public virtual async Task<IReadOnlyList<Transaction>> GetByInterviewRequestIdAsync(
        int interviewRequestId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT transaction_id, customer_id, service_id, interview_request_id,
                   transaction_date, quantity_used, value_at_time, tier_at_time
            FROM transactions
            WHERE interview_request_id = @interview_request_id
            ORDER BY transaction_id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@interview_request_id", interviewRequestId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await ReadTransactionsAsync(reader, cancellationToken);
    }

    /// <summary>
    /// Returns how many times the customer used each service in the current UTC month
    /// </summary>
    public virtual async Task<IReadOnlyDictionary<int, int>> GetMonthlyUsageCountsAsync(
        int customerId,
        CancellationToken cancellationToken = default)
    {
        var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var nextMonth = monthStart.AddMonths(1);

        const string sql = """
            SELECT service_id, COUNT(*) AS usage_count
            FROM transactions
            WHERE customer_id = @customer_id
              AND transaction_date >= @month_start
              AND transaction_date < @next_month
            GROUP BY service_id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@customer_id", customerId);
        AddParameter(command, "@month_start", monthStart);
        AddParameter(command, "@next_month", nextMonth);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var serviceIdOrdinal = reader.GetOrdinal("service_id");
        var countOrdinal = reader.GetOrdinal("usage_count");

        var usageCounts = new Dictionary<int, int>();
        while (await reader.ReadAsync(cancellationToken))
        {
            usageCounts[reader.GetInt32(serviceIdOrdinal)] = Convert.ToInt32(reader.GetInt64(countOrdinal));
        }

        return usageCounts;
    }

    /// <summary>
    /// Groups in-memory transactions by service for a given customer and month window
    /// </summary>
    public static IReadOnlyDictionary<int, int> GroupMonthlyUsageByService(
        IEnumerable<Transaction> transactions,
        int customerId,
        DateTime monthStart,
        DateTime monthEnd)
    {
        return transactions
            .Where(transaction =>
                transaction.CustomerId == customerId &&
                transaction.TransactionDate >= monthStart &&
                transaction.TransactionDate < monthEnd)
            .GroupBy(transaction => transaction.ServiceOrProductId)
            .ToDictionary(group => group.Key, group => group.Count());
    }

    // Helper method to insert transactions within an existing transaction 
    internal static async Task InsertRowsAsync(
        DbConnection connection,
        DbTransaction dbTransaction,
        IReadOnlyList<Transaction> transactions,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO transactions
                (customer_id, service_id, interview_request_id, transaction_date,
                 quantity_used, value_at_time, tier_at_time)
            VALUES
                (@customer_id, @service_id, @interview_request_id, @transaction_date,
                 @quantity_used, @value_at_time, @tier_at_time);
            """;

        foreach (var transaction in transactions)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = dbTransaction;
            command.CommandText = sql;
            AddParameter(command, "@customer_id", transaction.CustomerId);
            AddParameter(command, "@service_id", transaction.ServiceOrProductId);
            AddParameter(command, "@interview_request_id", transaction.InterviewRequestId);
            AddParameter(command, "@transaction_date", transaction.TransactionDate);
            AddParameter(command, "@quantity_used", transaction.QuantityUsed);
            AddParameter(command, "@value_at_time", transaction.ValueAtTime);
            AddParameter(command, "@tier_at_time", transaction.TierAtTime);

            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task<IReadOnlyList<Transaction>> ReadTransactionsAsync(
        DbDataReader reader,
        CancellationToken cancellationToken)
    {
        var idOrdinal = reader.GetOrdinal("transaction_id");
        var customerIdOrdinal = reader.GetOrdinal("customer_id");
        var serviceIdOrdinal = reader.GetOrdinal("service_id");
        var interviewRequestIdOrdinal = reader.GetOrdinal("interview_request_id");
        var transactionDateOrdinal = reader.GetOrdinal("transaction_date");
        var quantityUsedOrdinal = reader.GetOrdinal("quantity_used");
        var valueAtTimeOrdinal = reader.GetOrdinal("value_at_time");
        var tierAtTimeOrdinal = reader.GetOrdinal("tier_at_time");

        var results = new List<Transaction>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new Transaction
            {
                Id = reader.GetInt32(idOrdinal),
                CustomerId = reader.GetInt32(customerIdOrdinal),
                ServiceOrProductId = reader.GetInt32(serviceIdOrdinal),
                InterviewRequestId = reader.IsDBNull(interviewRequestIdOrdinal) ? null : reader.GetInt32(interviewRequestIdOrdinal),
                TransactionDate = reader.GetDateTime(transactionDateOrdinal),
                QuantityUsed = reader.GetInt32(quantityUsedOrdinal),
                ValueAtTime = reader.GetDecimal(valueAtTimeOrdinal),
                TierAtTime = reader.GetString(tierAtTimeOrdinal)
            });
        }

        return results;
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
