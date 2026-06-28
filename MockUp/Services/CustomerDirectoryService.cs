using System.Data.Common;
using MockUp.Models;
using MySqlConnector;

namespace MockUp.Services;

/// <summary>
/// Read-only listing of customer accounts for admin views.
/// </summary>
public class CustomerDirectoryService
{
    private readonly string _connectionString;

    public CustomerDirectoryService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");
    }

    public virtual async Task<IReadOnlyList<Customer>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT customer_id, username, email, tier_id, created_at
            FROM customers
            WHERE is_deleted = 0
            ORDER BY created_at DESC;
            """;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var idOrdinal = reader.GetOrdinal("customer_id");
        var usernameOrdinal = reader.GetOrdinal("username");
        var emailOrdinal = reader.GetOrdinal("email");
        var tierIdOrdinal = reader.GetOrdinal("tier_id");
        var createdAtOrdinal = reader.GetOrdinal("created_at");

        var customers = new List<Customer>();
        while (await reader.ReadAsync(cancellationToken))
        {
            customers.Add(new Customer
            {
                Id = reader.GetInt32(idOrdinal),
                Username = reader.GetString(usernameOrdinal),
                Email = reader.GetString(emailOrdinal),
                TierId = reader.GetInt32(tierIdOrdinal),
                CreatedAt = reader.GetDateTime(createdAtOrdinal)
            });
        }

        return customers;
    }

    public virtual async Task<int> GetCountAsync(CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT COUNT(*) FROM customers WHERE is_deleted = 0;";

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }

    protected virtual DbConnection CreateConnection() => new MySqlConnection(_connectionString);
}
