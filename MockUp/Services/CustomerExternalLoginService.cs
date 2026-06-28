using System.Data.Common;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Identity;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Stores and resolves external identity-provider logins for customer accounts.
/// </summary>
public class CustomerExternalLoginService
{
    // The name of the external provider for Google sign-in
    public const string GoogleProvider = "Google";
    public const string LinkedInProvider = "LinkedIn";
    private const int MaxUsernameLength = 50;

    private readonly string _connectionString;
    private readonly PasswordHasher<Customer> _passwordHasher = new();

    // Read connection string
    public CustomerExternalLoginService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    // Finds a customer by their external login provider and key. Returns null if no matching customer is found.
    public virtual async Task<Customer?> FindByLoginAsync(
        string provider,
        string providerKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerKey);

        const string sql = """
            SELECT c.customer_id, c.username, c.password_hash, c.email, c.first_name, c.last_name, c.tier_id, c.created_at, c.updated_at
            FROM customer_external_logins cel
            INNER JOIN customers c ON c.customer_id = cel.customer_id
            WHERE cel.provider = @provider AND cel.provider_key = @provider_key
              AND c.is_deleted = 0
            LIMIT 1;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@provider", provider.Trim());
        AddParameter(command, "@provider_key", providerKey.Trim());

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? MapCustomer(reader)
            : null;
    }

    public virtual async Task CreateLoginAsync(
        int customerId,
        string provider,
        string providerKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(customerId);
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerKey);

        const string sql = """
            INSERT INTO customer_external_logins
                (customer_id, provider, provider_key, created_at, updated_at)
            VALUES
                (@customer_id, @provider, @provider_key, @created_at, @updated_at);
            """;

        var timestamp = DateTime.UtcNow;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@customer_id", customerId);
        AddParameter(command, "@provider", provider.Trim());
        AddParameter(command, "@provider_key", providerKey.Trim());
        AddParameter(command, "@created_at", timestamp);
        AddParameter(command, "@updated_at", timestamp);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // Creates a new customer account based on the provided Google sign-in profile
    // Throws an exception if the email is already in use
    public virtual async Task<Customer> CreateGoogleCustomerAsync(
        GoogleSignInProfile account,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentException.ThrowIfNullOrWhiteSpace(account.ProviderKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(account.Email);

        // Normalize email and prepare timestamps
        var email = NormalizeEmail(account.Email);
        var createdAt = DateTime.UtcNow;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (await EmailExistsAsync(connection, transaction, email, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new DuplicateCustomerEmailException(email);
        }

        var username = await GenerateUniqueUsernameAsync(connection, transaction, email, cancellationToken);
        var customer = new Customer
        {
            Username = username,
            Email = email,
            FirstName = NormalizeName(account.FirstName, username),
            LastName = NormalizeName(account.LastName, string.Empty),
            TierId = 1,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };
        customer.PasswordHash = _passwordHasher.HashPassword(customer, Guid.NewGuid().ToString("N"));

        // SQL to insert a new customer record
        const string insertCustomerSql = """
            INSERT INTO customers
                (username, password_hash, email, first_name, last_name, tier_id, created_at, updated_at)
            VALUES
                (@username, @password_hash, @email, @first_name, @last_name, @tier_id, @created_at, @updated_at);
            """;

        // Insert customer record and retrieve the generated ID
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = insertCustomerSql;
            AddParameter(command, "@username", customer.Username);
            AddParameter(command, "@password_hash", customer.PasswordHash);
            AddParameter(command, "@email", customer.Email);
            AddParameter(command, "@first_name", customer.FirstName);
            AddParameter(command, "@last_name", customer.LastName);
            AddParameter(command, "@tier_id", customer.TierId);
            AddParameter(command, "@created_at", customer.CreatedAt);
            AddParameter(command, "@updated_at", customer.UpdatedAt);

            try
            {
                await command.ExecuteNonQueryAsync(cancellationToken);
                customer.Id = checked((int)GetLastInsertedId(command));
            }
            catch (Exception ex) when (IsDuplicateCustomerEmailException(ex))
            {
                await transaction.RollbackAsync(cancellationToken);
                throw new DuplicateCustomerEmailException(email, ex);
            }
            catch (Exception ex) when (IsDuplicateUsernameException(ex))
            {
                await transaction.RollbackAsync(cancellationToken);
                throw new DuplicateUsernameException(username, ex);
            }
        }

        // Insert external login record
        const string insertLoginSql = """
            INSERT INTO customer_external_logins
                (customer_id, provider, provider_key, created_at, updated_at)
            VALUES
                (@customer_id, @provider, @provider_key, @created_at, @updated_at);
            """;

        // Trim provider key to avoid issues with leading/trailing whitespace
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = insertLoginSql;
            AddParameter(command, "@customer_id", customer.Id);
            AddParameter(command, "@provider", GoogleProvider);
            AddParameter(command, "@provider_key", account.ProviderKey.Trim());
            AddParameter(command, "@created_at", createdAt);
            AddParameter(command, "@updated_at", createdAt);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        // Commit transaction and return the created customer
        await transaction.CommitAsync(cancellationToken);
        return customer;
    }

    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);

    protected virtual long GetLastInsertedId(DbCommand command) => ((MySqlCommand)command).LastInsertedId;

    // Checks if the exception is a MySQL duplicate entry error for the username unique constraint
    protected virtual bool IsDuplicateUsernameException(Exception ex)
        => ex is MySqlException mysqlException &&
            mysqlException.Number == 1062 &&
            mysqlException.Message.Contains("uq_customers_username", StringComparison.OrdinalIgnoreCase);

    // Checks if the exception is a MySQL duplicate entry error for the email unique constraint
    protected virtual bool IsDuplicateCustomerEmailException(Exception ex)
        => ex is MySqlException mysqlException &&
            mysqlException.Number == 1062 &&
            mysqlException.Message.Contains("uq_customers_email", StringComparison.OrdinalIgnoreCase);

    // Checks if an email already exists in the database (case-insensitive)
    private async Task<bool> EmailExistsAsync(
        DbConnection connection,
        DbTransaction transaction,
        string email,
        CancellationToken cancellationToken)
    {
        // SQL to count customers with the same email (case-insensitive)
        const string sql = """
            SELECT COUNT(*)
            FROM customers
            WHERE LOWER(email) = @email
              AND is_deleted = 0;
            """;

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        AddParameter(command, "@email", email);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
    }

    // Generates a unique username based on the email's local part
    // If the base username is taken, appends a numeric suffix until a unique username is found or a limit is reached
    private async Task<string> GenerateUniqueUsernameAsync(
        DbConnection connection,
        DbTransaction transaction,
        string email,
        CancellationToken cancellationToken)
    {
        var baseUsername = BuildUsernameBase(email);

        for (var suffix = 0; suffix < 10000; suffix++)
        {
            var candidate = suffix == 0
                ? baseUsername
                : AppendSuffix(baseUsername, suffix + 1);

            if (!await UsernameExistsAsync(connection, transaction, candidate, cancellationToken))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Unable to generate a unique username for Google sign-in.");
    }

    // Checks if a username already exists in the database (case-sensitive)
    private async Task<bool> UsernameExistsAsync(
        DbConnection connection,
        DbTransaction transaction,
        string username,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM customers
            WHERE username = @username
              AND is_deleted = 0;
            """;

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        AddParameter(command, "@username", username);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture) > 0;
    }

    // Builds a base username from the email's local part by removing invalid characters and normalizing it
    private static string BuildUsernameBase(string email)
    {
        var localPart = email.Split('@', 2)[0];
        var builder = new StringBuilder(localPart.Length);
        var lastWasSeparator = false;

        foreach (var character in localPart.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
                lastWasSeparator = false;
            }
            else if ((character is '.' or '_' or '-') && builder.Length > 0 && !lastWasSeparator)
            {
                builder.Append('_');
                lastWasSeparator = true;
            }
        }

        var username = builder.ToString().Trim('_');
        if (username.Length < 3)
        {
            username = "google_user";
        }

        return username.Length <= MaxUsernameLength
            ? username
            : username[..MaxUsernameLength];
    }

    private static string AppendSuffix(string baseUsername, int suffix)
    {
        var suffixText = suffix.ToString(CultureInfo.InvariantCulture);
        var maxBaseLength = MaxUsernameLength - suffixText.Length;
        var trimmedBase = baseUsername.Length <= maxBaseLength
            ? baseUsername
            : baseUsername[..maxBaseLength];

        return trimmedBase + suffixText;
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static string NormalizeName(string? name, string fallback)
    {
        var value = name?.Trim();
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    // Maps a data reader row to a Customer object
    private static Customer MapCustomer(DbDataReader reader)
    {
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

    // Adds a parameter to a database command with the specified name and value, handling null values appropriately
    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
