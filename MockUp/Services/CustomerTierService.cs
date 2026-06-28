using System.Data.Common;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Provides methods to manage customer subscription tiers
/// </summary>
public class CustomerTierService
{
    // Connection string to MySQL database
    private readonly string _connectionString;

    // Constructor to read database connection string 
    public CustomerTierService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    // Updates subscription tier for customer. Returns true if update was successful, false if customer was not found
    public virtual async Task<bool> UpdateTierAsync(int customerId, int tierId, CancellationToken cancellationToken = default)
    {
        // SQL query to update subscription tier
        const string sql = """
            UPDATE customers
            SET tier_id = @tier_id,
                updated_at = @updated_at
            WHERE customer_id = @customer_id;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@tier_id", tierId);
        AddParameter(command, "@updated_at", DateTime.UtcNow);
        AddParameter(command, "@customer_id", customerId);

        // Execute the command and check how many rows were affected. If 0, then customer was not found
        var rowsAffected = await command.ExecuteNonQueryAsync(cancellationToken);
        return rowsAffected > 0;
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
