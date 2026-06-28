using System.Data.Common;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Looks up customer account and verifies hashed password
/// </summary>
public class CustomerAuthenticationService
{
    // Connection string to MySQL database
    private readonly string _connectionString;

    // Password hasher
    private readonly PasswordHasher<Customer> _passwordHasher = new();

    // Read connection string
    public CustomerAuthenticationService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    public string HashPassword(Customer customer, string rawPassword)
    {
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentException.ThrowIfNullOrWhiteSpace(rawPassword);

        return _passwordHasher.HashPassword(customer, rawPassword);
    }

    public virtual async Task<Customer?> AuthenticateAsync(string username, string password, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);

        var customer = await FindByUsernameAsync(username, cancellationToken);
        if (customer is null)
        {
            return null;
        }

        var verification = _passwordHasher.VerifyHashedPassword(customer, customer.PasswordHash, password);
        return verification is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded
            ? customer
            : null;
    }

    // Helper method to find customer by username
    public virtual async Task<Customer?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);

        const string sql = """
            SELECT customer_id, username, password_hash, email, first_name, last_name, tier_id, created_at, updated_at
            FROM customers
            WHERE username = @username
              AND is_deleted = 0
            LIMIT 1;
            """;

        // Open connection 
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        // Execute query
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@username", username.Trim());

        // Read result
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return MapCustomer(reader);
    }

    public virtual async Task<Customer?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        const string sql = """
            SELECT customer_id, username, password_hash, email, first_name, last_name, tier_id, created_at, updated_at
            FROM customers
            WHERE LOWER(email) = @email
              AND is_deleted = 0
            LIMIT 1;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameter(command, "@email", email.Trim().ToLowerInvariant());

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? MapCustomer(reader)
            : null;
    }

    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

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

    public const string CustomerRole = "Customer";

    // Creates principal for customer (used in authentication)
    public ClaimsPrincipal CreatePrincipal(Customer customer)
    {
        ArgumentNullException.ThrowIfNull(customer);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, customer.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, customer.Username),
            new(ClaimTypes.Email, customer.Email),
            new(ClaimTypes.Role, CustomerRole)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }
}
