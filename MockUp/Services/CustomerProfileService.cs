using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Updates customer profile information in MySQL.
/// Follows the same connection pattern as CustomerTierService and CustomerSignupService.
/// </summary>
public class CustomerProfileService
{
    private readonly string _connectionString;

    public CustomerProfileService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    /// <summary>
    /// Updates a customer's first name, last name, and email.
    /// Returns true if the customer was found and updated.
    /// </summary>
    public virtual async Task<bool> UpdateProfileAsync(int customerId, string firstName, string lastName, string email, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE customers
            SET first_name = @first_name,
                last_name = @last_name,
                email = @email,
                updated_at = @updated_at
            WHERE customer_id = @customer_id
              AND is_deleted = 0;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@first_name", firstName.Trim());
        AddParameter(command, "@last_name", lastName.Trim());
        AddParameter(command, "@email", email.Trim());
        AddParameter(command, "@updated_at", DateTime.UtcNow);
        AddParameter(command, "@customer_id", customerId);

        var rowsAffected = await command.ExecuteNonQueryAsync(cancellationToken);
        return rowsAffected > 0;
    }

    /// <summary>
    /// Reads a customer's current profile data by ID.
    /// Returns null if customer not found.
    /// </summary>
    public virtual async Task<Customer?> GetByIdAsync(int customerId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT customer_id, username, password_hash, email, first_name, last_name, tier_id, created_at, updated_at
            FROM customers
            WHERE customer_id = @customer_id
              AND is_deleted = 0
            LIMIT 1;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@customer_id", customerId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new Customer
        {
            Id = reader.GetInt32(reader.GetOrdinal("customer_id")),
            Username = reader.GetString(reader.GetOrdinal("username")),
            PasswordHash = reader.GetString(reader.GetOrdinal("password_hash")),
            Email = reader.GetString(reader.GetOrdinal("email")),
            FirstName = reader.GetString(reader.GetOrdinal("first_name")),
            LastName = reader.GetString(reader.GetOrdinal("last_name")),
            TierId = reader.GetInt32(reader.GetOrdinal("tier_id")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("created_at")),
            UpdatedAt = reader.GetDateTime(reader.GetOrdinal("updated_at"))
        };
    }

    public virtual async Task<bool> DeleteAsync(int customerId, CancellationToken cancellationToken = default)
    {
        const string anonymizeCustomer = """
            UPDATE customers
            SET username = @username,
                password_hash = @password_hash,
                email = @email,
                first_name = @first_name,
                last_name = @last_name,
                is_deleted = 1,
                deleted_at = @deleted_at,
                updated_at = @updated_at
            WHERE customer_id = @customer_id
              AND is_deleted = 0;
            """;

        const string deleteExternalLogins = """
            DELETE FROM customer_external_logins
            WHERE customer_id = @customer_id;
            """;

        const string deleteInterviews = """
            DELETE FROM interview_requests
            WHERE customer_id = @customer_id;
            """;

        var deletedAt = DateTime.UtcNow;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        try
        {
            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = anonymizeCustomer;
                AddParameter(command, "@username", $"deleted_user_{customerId}");
                AddParameter(command, "@password_hash", "deleted-account");
                AddParameter(command, "@email", $"deleted+{customerId}@deleted.mockup.local");
                AddParameter(command, "@first_name", "Deleted");
                AddParameter(command, "@last_name", "User");
                AddParameter(command, "@deleted_at", deletedAt);
                AddParameter(command, "@updated_at", deletedAt);
                AddParameter(command, "@customer_id", customerId);

                var rowsAffected = await command.ExecuteNonQueryAsync(cancellationToken);
                if (rowsAffected == 0)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return false;
                }
            }

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = deleteExternalLogins;
                AddParameter(command, "@customer_id", customerId);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = deleteInterviews;
                AddParameter(command, "@customer_id", customerId);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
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
