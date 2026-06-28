using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Saves new customer signups to the database and turns duplicate-key errors into exceptions for the UI to handle
/// </summary>
public class CustomerSignupService
{
    // Connection string to MySQL database
    private readonly string _connectionString;

    public CustomerSignupService(IConfiguration configuration)
    {
        // Read database connection string when the service is created
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    // Returns ID of newly created customer
    public virtual async Task<int> CreateAsync(Customer customer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(customer);

        const string sql = """
            INSERT INTO customers
                (username, password_hash, email, first_name, last_name, tier_id, created_at, updated_at)
            VALUES
                (@username, @password_hash, @email, @first_name, @last_name, @tier_id, @created_at, @updated_at);
            """;

        // Normalize user input before persisting it.
        var username = customer.Username.Trim();
        var email = NormalizeEmail(customer.Email);
        var firstName = customer.FirstName.Trim();
        var lastName = customer.LastName.Trim();

        // Open connection and execute command
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@username", username);
        AddParameter(command, "@password_hash", customer.PasswordHash);
        AddParameter(command, "@email", email);
        AddParameter(command, "@first_name", firstName);
        AddParameter(command, "@last_name", lastName);
        AddParameter(command, "@tier_id", customer.TierId);
        AddParameter(command, "@created_at", customer.CreatedAt);
        AddParameter(command, "@updated_at", customer.UpdatedAt);

        try
        {
            // MySQL enforces uniqueness 
            await command.ExecuteNonQueryAsync(cancellationToken);
            return checked((int)GetLastInsertedId(command));
        }
        catch (Exception ex) when (IsDuplicateUsernameException(ex))
        {
            // Error 1062 means the unique username already exists
            throw new DuplicateUsernameException(username, ex);
        }
        catch (Exception ex) when (IsDuplicateCustomerEmailException(ex))
        {
            throw new DuplicateCustomerEmailException(email, ex);
        }
    }

    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);

    protected virtual long GetLastInsertedId(DbCommand command) => ((MySqlCommand)command).LastInsertedId;

    // Checks if the exception is a MySQL duplicate key error for the username unique constraint
    protected virtual bool IsDuplicateUsernameException(Exception ex)
        => ex is MySqlException mysqlException &&
            mysqlException.Number == 1062 &&
            IsDuplicateKey(mysqlException, "uq_customers_username");

    // Checks if the exception is a MySQL duplicate key error for the email unique constraint
    protected virtual bool IsDuplicateCustomerEmailException(Exception ex)
        => ex is MySqlException mysqlException &&
            mysqlException.Number == 1062 &&
            IsDuplicateKey(mysqlException, "uq_customers_email");

    private static bool IsDuplicateKey(MySqlException exception, string keyName)
        => exception.Message.Contains(keyName, StringComparison.OrdinalIgnoreCase);

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
